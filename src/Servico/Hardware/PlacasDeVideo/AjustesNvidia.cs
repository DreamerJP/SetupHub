using System.Globalization;
using System.Runtime.InteropServices;
using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.PlacasDeVideo;

// Pela NVML, que acompanha o driver NVIDIA. O driver não aceita curva de ventoinha por este caminho: ela é seguida
// aqui, gravando a porcentagem a cada mudança de temperatura.
sealed unsafe class AjustesNvidia : IAjustesPlacaDeVideo
{
    const int Sucesso = 0, PoliticaManual = 1, LimiteReducaoClock = 1, TemperaturaGpu = 0;
    // Folga até a redução de clock do driver: dali para cima a ventoinha vai ao máximo, siga a curva o que seguir.
    const int FolgaReducao = 5;
    // Diferença mínima entre duas gravações, para a ventoinha não ficar mudando de rotação a cada grau.
    const int PassoMinimo = 2;

    // nvmlClockType_t e nvmlTemperatureThresholds_t. O estado de desempenho 0 é o usado em jogo.
    const uint RelogioNucleo = 0, RelogioMemoria = 2, EstadoMaximo = 0;
    const int AlvoMinimo = 4, AlvoAtual = 5, AlvoMaximo = 6;

    [StructLayout(LayoutKind.Sequential)] struct Desvio { public uint Versao, Relogio, Estado; public int Mhz, Min, Max; }

    readonly object trava = new();
    IntPtr lib, d;
    delegate* unmanaged<int> encerrar;
    delegate* unmanaged<IntPtr, uint*, int> lerLimite;
    delegate* unmanaged<IntPtr, uint, int> gravarLimite;
    delegate* unmanaged<IntPtr, uint, uint, int> gravarVentoinha;
    delegate* unmanaged<IntPtr, uint, int> ventoinhaPadrao;
    delegate* unmanaged<IntPtr, uint, uint*, int> politicaVentoinha;
    delegate* unmanaged<IntPtr, int, uint*, int> lerTemperatura;
    uint limitePadrao, limiteMin, limiteMax, ventoinhas, ventoinhaMin, ventoinhaMax = 100;
    delegate* unmanaged<IntPtr, Desvio*, int> lerDesvio, gravarDesvio;
    delegate* unmanaged<IntPtr, int, uint*, int> lerLimiar;
    delegate* unmanaged<IntPtr, int, int*, int> gravarLimiar;
    (int Min, int Max)? faixaNucleo, faixaMemoria, faixaAlvo;
    uint? reducaoClock;
    uint? limitePedido;
    int gravada = -1;
    string? falhaVentoinha;

    public bool Pronto { get; private set; }
    public string? Motivo { get; private set; }
    bool ComLimite => gravarLimite != null && lerLimite != null && limitePadrao > 0 && limiteMax >= limiteMin && limiteMin > 0;
    bool ComVentoinha => gravarVentoinha != null && ventoinhaPadrao != null && ventoinhas > 0;

    static readonly string[] Bibliotecas =
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvml.dll"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvml.dll"),
    };

    public required string Placa { get; init; }

    public void Abrir()
    {
        lock (trava)
        {
            foreach (var caminho in Bibliotecas) if (NativeLibrary.TryLoad(caminho, out lib)) break;
            if (lib == IntPtr.Zero) { Motivo = "a biblioteca NVML do driver NVIDIA não foi encontrada"; return; }
            IntPtr F(string nome) => NativeLibrary.TryGetExport(lib, nome, out var p) ? p : IntPtr.Zero;
            var iniciar = (delegate* unmanaged<int>)F("nvmlInit_v2");
            encerrar = (delegate* unmanaged<int>)F("nvmlShutdown");
            var pegar = (delegate* unmanaged<uint, IntPtr*, int>)F("nvmlDeviceGetHandleByIndex_v2");
            if (iniciar == null || pegar == null) { Motivo = "a NVML do driver não tem as funções de início"; return; }
            int r = iniciar();
            if (r != Sucesso) { Motivo = $"a NVML não iniciou (código {r})"; return; }
            IntPtr h;
            if ((r = pegar(0, &h)) != Sucesso) { Motivo = $"a NVML não encontrou a placa (código {r})"; return; }
            d = h;

            lerLimite = (delegate* unmanaged<IntPtr, uint*, int>)F("nvmlDeviceGetPowerManagementLimit");
            gravarLimite = (delegate* unmanaged<IntPtr, uint, int>)F("nvmlDeviceSetPowerManagementLimit");
            var faixa = (delegate* unmanaged<IntPtr, uint*, uint*, int>)F("nvmlDeviceGetPowerManagementLimitConstraints");
            var padrao = (delegate* unmanaged<IntPtr, uint*, int>)F("nvmlDeviceGetPowerManagementDefaultLimit");
            uint a, b;
            if (faixa != null && faixa(d, &a, &b) == Sucesso) { limiteMin = a; limiteMax = b; }
            if (padrao != null && padrao(d, &a) == Sucesso) limitePadrao = a;

            gravarVentoinha = (delegate* unmanaged<IntPtr, uint, uint, int>)F("nvmlDeviceSetFanSpeed_v2");
            ventoinhaPadrao = (delegate* unmanaged<IntPtr, uint, int>)F("nvmlDeviceSetDefaultFanSpeed_v2");
            politicaVentoinha = (delegate* unmanaged<IntPtr, uint, uint*, int>)F("nvmlDeviceGetFanControlPolicy_v2");
            var contar = (delegate* unmanaged<IntPtr, uint*, int>)F("nvmlDeviceGetNumFans");
            var faixaVentoinha = (delegate* unmanaged<IntPtr, uint*, uint*, int>)F("nvmlDeviceGetMinMaxFanSpeed");
            if (contar != null && contar(d, &a) == Sucesso) ventoinhas = a;
            if (faixaVentoinha != null && faixaVentoinha(d, &a, &b) == Sucesso && b > a) { ventoinhaMin = a; ventoinhaMax = b; }
            lerTemperatura = (delegate* unmanaged<IntPtr, int, uint*, int>)F("nvmlDeviceGetTemperature");
            var limiar = (delegate* unmanaged<IntPtr, int, uint*, int>)F("nvmlDeviceGetTemperatureThreshold");
            if (limiar != null && limiar(d, LimiteReducaoClock, &a) == Sucesso && a > 0) reducaoClock = a;
            if (lerTemperatura == null) ventoinhas = 0;
            lerDesvio = (delegate* unmanaged<IntPtr, Desvio*, int>)F("nvmlDeviceGetClockOffsets");
            gravarDesvio = (delegate* unmanaged<IntPtr, Desvio*, int>)F("nvmlDeviceSetClockOffsets");
            faixaNucleo = FaixaDoDesvio(RelogioNucleo);
            faixaMemoria = FaixaDoDesvio(RelogioMemoria);
            lerLimiar = limiar;
            gravarLimiar = (delegate* unmanaged<IntPtr, int, int*, int>)F("nvmlDeviceSetTemperatureThreshold");
            if (limiar != null && gravarLimiar != null && limiar(d, AlvoMinimo, &a) == Sucesso && limiar(d, AlvoMaximo, &b) == Sucesso && b > a && Alvo() is not null) faixaAlvo = ((int)a, (int)b);

            Pronto = ComLimite || ComVentoinha || faixaNucleo is not null || faixaMemoria is not null || faixaAlvo is not null;
            if (!Pronto) { Motivo = "o driver NVIDIA desta placa não aceita limite de energia nem controle da ventoinha"; return; }
            // Ventoinha em manual sem o SetupHub ter pedido nesta partida é sobra de uma queda do serviço.
            if (ComVentoinha && politicaVentoinha != null)
                for (uint i = 0; i < ventoinhas; i++)
                    if (politicaVentoinha(d, i, &a) == Sucesso && a == PoliticaManual)
                    {
                        ventoinhaPadrao(d, i);
                        Registro.Info("Ventoinha da placa de vídeo estava fixa desde a última sessão: devolvida ao automático do driver.");
                    }
        }
    }

    Desvio? LerDesvio(uint relogio)
    {
        if (lerDesvio == null) return null;
        var x = new Desvio { Versao = (uint)sizeof(Desvio) | (1u << 24), Relogio = relogio, Estado = EstadoMaximo };
        return lerDesvio(d, &x) == Sucesso ? x : null;
    }

    (int, int)? FaixaDoDesvio(uint relogio) => gravarDesvio != null && LerDesvio(relogio) is { } x && x.Max > x.Min ? (x.Min, x.Max) : null;

    int GravarDesvio(uint relogio, int mhz)
    {
        var x = new Desvio { Versao = (uint)sizeof(Desvio) | (1u << 24), Relogio = relogio, Estado = EstadoMaximo, Mhz = mhz };
        return -gravarDesvio(d, &x);
    }

    int? Alvo() { uint v = 0; return lerLimiar != null && lerLimiar(d, AlvoAtual, &v) == Sucesso && v > 0 ? (int)v : null; }

    int GravarAlvo(int graus) => -gravarLimiar(d, AlvoAtual, &graus);

    static string Texto(int v) => v.ToString(CultureInfo.InvariantCulture);

    List<string> AplicarComOriginal(ConfigPlacaDeVideo alvo)
    {
        var ajustes = new List<(string, string, string?, string?, Func<string?>, Func<string, int>)>();
        void Um(bool aceita, string campo, string nome, int? pedido, string? neutro, Func<int?> ler, Func<int, int> gravar)
        {
            if (aceita) ajustes.Add((campo, nome, pedido is int p ? Texto(p) : null, neutro, () => ler() is int v ? Texto(v) : null, v => gravar(int.Parse(v, CultureInfo.InvariantCulture))));
        }
        Um(faixaNucleo is not null, "clockMax", "desvio do clock", alvo.ClockMax, "0", () => LerDesvio(RelogioNucleo)?.Mhz, v => GravarDesvio(RelogioNucleo, v));
        Um(faixaMemoria is not null, "clockMemoria", "desvio do clock da memória", alvo.ClockMemoria, "0", () => LerDesvio(RelogioMemoria)?.Mhz, v => GravarDesvio(RelogioMemoria, v));
        Um(faixaAlvo is not null, "temperaturaAlvo", "temperatura alvo", alvo.TemperaturaAlvo, null, Alvo, GravarAlvo);
        return OriginaisDeVideo.AplicarComGarantia(Caminhos.OriginaisDeVideoDoServico, Placa, ajustes);
    }

    public bool Responde()
    {
        lock (trava)
        {
            uint v = 0;
            return Pronto && (ComLimite ? lerLimite(d, &v) : lerTemperatura(d, TemperaturaGpu, &v)) == Sucesso;
        }
    }

    double Porcentagem(uint mw) => Math.Round((mw / (double)limitePadrao - 1) * 100, 1);

    public void Faixas(Faixas f)
    {
        const string semCaminho = "o driver NVIDIA não aceita este ajuste por este caminho";
        foreach (var k in new[] { "placaDeVideo.modo", "placaDeVideo.clockMin", "placaDeVideo.clockMax", "placaDeVideo.tensao", "placaDeVideo.clockMemoria", "placaDeVideo.temperaturaAlvo", "placaDeVideo.memoriaRapida", "ventoinhas.gpu.paradaEmRepouso", "ventoinhas.gpu.ruidoMinimo" })
            f.Campos[k] = new Faixa { Disponivel = false, Motivo = semCaminho };
        if (!Pronto)
        {
            var motivo = Motivo ?? semCaminho;
            f.Campos["placaDeVideo.ajustes"] = new Faixa { Disponivel = false, Motivo = motivo };
            f.Campos["placaDeVideo.limiteEnergia"] = new Faixa { Disponivel = false, Motivo = motivo };
            f.Campos["ventoinhas.gpu.velocidade"] = new Faixa { Disponivel = false, Motivo = motivo };
            f.Campos["ventoinhas.gpu.temperatura"] = new Faixa { Disponivel = false, Motivo = motivo };
            return;
        }
        lock (trava)
        {
            f.Campos["placaDeVideo.ajustes"] = new Faixa();
            f.Campos["placaDeVideo.limiteNucleo"] = reducaoClock is uint r ? new Faixa { Max = r, Atual = r, Unidade = "°C" } : new Faixa { Disponivel = false, Motivo = "o driver não informou o limite de temperatura" };
            uint limite = 0, politica = 0;
            var originais = OriginaisDeVideo.Ler(Caminhos.OriginaisDeVideoDoServico, Placa);
            if (f.Gpu is { } info)
                info.DeFabrica = (!ComLimite || lerLimite(d, &limite) == Sucesso && limite == limitePadrao)
                    && (!ComVentoinha || politicaVentoinha == null || politicaVentoinha(d, 0, &politica) == Sucesso && politica != PoliticaManual)
                    && originais.Valores.Count == 0 && LerDesvio(RelogioNucleo) is null or { Mhz: 0 } && LerDesvio(RelogioMemoria) is null or { Mhz: 0 };
            void Campo(string nome, (int Min, int Max)? faixa, int? atual, int? padrao, string unidade)
            {
                if (faixa is { } x) f.Campos["placaDeVideo." + nome] = new Faixa { Min = x.Min, Max = x.Max, Passo = 1, Padrao = padrao, Atual = atual, Unidade = unidade };
            }
            Campo("clockMax", faixaNucleo, LerDesvio(RelogioNucleo)?.Mhz, 0, "MHz");
            Campo("clockMemoria", faixaMemoria, LerDesvio(RelogioMemoria)?.Mhz, 0, "MHz");
            Campo("temperaturaAlvo", faixaAlvo, Alvo(), originais.Valores.TryGetValue("temperaturaAlvo", out var o) ? int.Parse(o, CultureInfo.InvariantCulture) : Alvo(), "°C");
            if (ComLimite)
            {
                uint atual = 0;
                bool lido = lerLimite(d, &atual) == Sucesso;
                // A configuração guarda o limite em porcentagem sobre o padrão, como nas outras placas; a faixa vem em watts do driver.
                f.Campos["placaDeVideo.limiteEnergia"] = new Faixa
                {
                    Min = Math.Ceiling(Porcentagem(limiteMin)), Max = Math.Floor(Porcentagem(limiteMax)), Passo = 1, Padrao = 0,
                    Atual = lido ? Math.Round(Porcentagem(atual)) : null, Unidade = "%",
                };
            }
            else f.Campos["placaDeVideo.limiteEnergia"] = new Faixa { Disponivel = false, Motivo = "o driver NVIDIA desta placa não aceita mudar o limite de energia" };
            if (ComVentoinha)
            {
                f.Campos["ventoinhas.gpu.velocidade"] = new Faixa { Min = ventoinhaMin, Max = ventoinhaMax, Passo = 1, Unidade = "%" };
                f.Campos["ventoinhas.gpu.temperatura"] = new Faixa { Min = 0, Max = reducaoClock ?? 110, Passo = 1, Unidade = "°C" };
            }
            else
            {
                const string semVentoinha = "o driver NVIDIA desta placa não aceita controlar a ventoinha";
                f.Campos["ventoinhas.gpu.velocidade"] = new Faixa { Disponivel = false, Motivo = semVentoinha };
                f.Campos["ventoinhas.gpu.temperatura"] = new Faixa { Disponivel = false, Motivo = semVentoinha };
            }
        }
        if (!f.AreasLidas.Contains("placaDeVideo")) f.AreasLidas.Add("placaDeVideo");
        f.AjustesDeVideo = true;
    }

    uint Watts(int? porcentagem) => porcentagem is int p
        ? (uint)Math.Clamp(Math.Round(limitePadrao * (1 + p / 100.0)), limiteMin, limiteMax)
        : limitePadrao;

    public List<string> AplicarGpu(ConfigPlacaDeVideo alvo)
    {
        lock (trava)
        {
            var falhas = AplicarComOriginal(alvo);
            if (!ComLimite) return falhas;
            uint mw = Watts(alvo.LimiteEnergia);
            if (GravarLimite(mw) is string erro) falhas.Add(erro);
            limitePedido = mw;
            return falhas;
        }
    }

    string? GravarLimite(uint mw)
    {
        int r = gravarLimite(d, mw);
        if (r != Sucesso) return $"limite de energia: o driver recusou {mw / 1000.0:0.#} W (código {r})";
        uint lido = 0;
        if (lerLimite(d, &lido) != Sucesso || lido != mw) return $"limite de energia: pedido {mw / 1000.0:0.#} W, o driver ficou em {lido / 1000.0:0.#} W";
        return null;
    }

    public void Conferir()
    {
        if (!ComLimite) return;
        lock (trava)
        {
            if (limitePedido is not uint mw) return;
            uint lido = 0;
            if (lerLimite(d, &lido) != Sucesso || lido == mw) return;
            var erro = GravarLimite(mw);
            if (erro is null) Registro.Info($"Limite de energia da placa de vídeo estava em {lido / 1000.0:0.#} W no driver: voltou a {mw / 1000.0:0.#} W.");
            else Registro.Aviso("Limite de energia da placa de vídeo mudou no driver e não foi reaplicado: " + erro);
        }
    }

    public string? Ventoinha(VentoinhaGpu v)
    {
        if (!ComVentoinha) return null;
        lock (trava)
        {
            if (v.Modo != "curva" || v.Curva.Count == 0)
            {
                Soltar();
                return falhaVentoinha;
            }
            uint t = 0;
            if (lerTemperatura(d, TemperaturaGpu, &t) != Sucesso || t == 0)
            {
                Soltar();
                return falhaVentoinha ??= "Ventoinha da placa de vídeo no automático do driver: a temperatura da placa não foi lida.";
            }
            int pct = (int)Math.Round(Curvas.Avaliar(v.Curva, t));
            if (reducaoClock is uint rc && t + FolgaReducao >= rc) pct = 100;
            pct = Math.Clamp(pct, (int)ventoinhaMin, (int)ventoinhaMax);
            if (gravada >= 0 && (pct == gravada || (Math.Abs(pct - gravada) < PassoMinimo && pct != ventoinhaMax && pct != ventoinhaMin))) return falhaVentoinha;
            for (uint i = 0; i < ventoinhas; i++)
            {
                int r = gravarVentoinha(d, i, (uint)pct);
                if (r != Sucesso)
                {
                    Soltar();
                    return falhaVentoinha = $"Ventoinha da placa de vídeo no automático do driver: o driver recusou {pct}% (código {r}).";
                }
            }
            gravada = pct;
            falhaVentoinha = null;
            return null;
        }
    }

    void Soltar()
    {
        if (gravada < 0) return;
        for (uint i = 0; i < ventoinhas; i++) ventoinhaPadrao(d, i);
        gravada = -1;
    }

    public List<string> Devolver()
    {
        var falhas = new List<string>();
        if (!Pronto) return falhas;
        lock (trava)
        {
            falhas.AddRange(AplicarComOriginal(new ConfigPlacaDeVideo()));
            if (ComVentoinha)
            {
                for (uint i = 0; i < ventoinhas; i++)
                    if (ventoinhaPadrao(d, i) is int r && r != Sucesso) falhas.Add($"ventoinha da placa de vídeo: o driver não voltou ao automático (código {r})");
                gravada = -1;
            }
            if (ComLimite)
            {
                uint lido = 0;
                if (lerLimite(d, &lido) == Sucesso && lido != limitePadrao && GravarLimite(limitePadrao) is string erro) falhas.Add(erro);
                limitePedido = null;
            }
        }
        return falhas;
    }

    public void Dispose()
    {
        lock (trava)
        {
            if (lib == IntPtr.Zero) return;
            if (encerrar != null && d != IntPtr.Zero) encerrar();
            NativeLibrary.Free(lib);
            lib = IntPtr.Zero;
            Pronto = false;
        }
    }
}
