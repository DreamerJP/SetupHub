using System.Runtime.InteropServices;
using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.PlacasDeVideo;

// Pela NVML, que acompanha o driver NVIDIA. O driver não aceita deslocamento de clock nem curva de ventoinha por
// este caminho: o limite de energia é gravado no driver e a curva da ventoinha é seguida aqui, gravando a
// porcentagem a cada mudança de temperatura.
sealed unsafe class AjustesNvidia : IAjustesPlacaDeVideo
{
    const int Sucesso = 0, PoliticaManual = 1, LimiteReducaoClock = 1, TemperaturaGpu = 0;
    // Folga até a redução de clock do driver: dali para cima a ventoinha vai ao máximo, siga a curva o que seguir.
    const int FolgaReducao = 5;
    // Diferença mínima entre duas gravações, para a ventoinha não ficar mudando de rotação a cada grau.
    const int PassoMinimo = 2;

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

            Pronto = ComLimite || ComVentoinha;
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
        foreach (var k in new[] { "placaDeVideo.modo", "placaDeVideo.clockMin", "placaDeVideo.clockMax", "placaDeVideo.tensao", "placaDeVideo.clockMemoria", "placaDeVideo.memoriaRapida", "ventoinhas.gpu.paradaEmRepouso", "ventoinhas.gpu.ruidoMinimo" })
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
            uint limite = 0, politica = 0;
            if (f.Gpu is { } info)
                info.DeFabrica = (!ComLimite || lerLimite(d, &limite) == Sucesso && limite == limitePadrao)
                    && (!ComVentoinha || politicaVentoinha == null || politicaVentoinha(d, 0, &politica) == Sucesso && politica != PoliticaManual);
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
        var falhas = new List<string>();
        if (!ComLimite) return falhas;
        lock (trava)
        {
            uint mw = Watts(alvo.LimiteEnergia);
            if (GravarLimite(mw) is string erro) falhas.Add(erro);
            limitePedido = mw;
        }
        return falhas;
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
