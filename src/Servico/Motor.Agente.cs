using SetupHub.Nucleo;

namespace SetupHub.Servico;

// ADLX, RivaTuner, som e atalhos só funcionam na sessão do usuário: o serviço pede pela janela, registrada como agente.
sealed partial class Motor
{
    Conexao? agente;
    readonly List<Conexao> assinantes = new();
    LeituraGpu? gpuAgente;
    long gpuAgenteEm;
    double? fpsAgente;
    volatile float somAgenteF;
    double somAgente => somAgenteF;

    async Task AgenteEntrou(Conexao c)
    {
        agente = c;
        Registro.Info("Janela registrada como agente da sessão.");
        var r = await c.PedirAsync("agente.faixas", null, 30000);
        if (r.Ok && Json.Ler<Faixas>(r.Dados) is { } fg)
        {
            JuntarFaixas(fg, faixas.Campos);
            Registro.Info(faixas.AjustesDeVideo ? $"Placa de vídeo com ajustes pelo driver; {fg.Telas.Count} tela(s); RivaTuner {(fg.RivaTuner ? "instalado" : "ausente")}."
                : $"Placa de vídeo só em leitura: {faixas.Campos.GetValueOrDefault("placaDeVideo.ajustes")?.Motivo ?? "sem motivo informado"}; {fg.Telas.Count} tela(s); RivaTuner {(fg.RivaTuner ? "instalado" : "ausente")}.");
            SalvarFaixas();
            ConferirHardware();
            DescartarForaDasFaixas();
            lock (trava)
            {
                var antes = Json.Texto(config);
                Padroes.AjustarAoHardware(config, faixas);
                if (Json.Texto(config) != antes) GravarConfig(config);
            }
        }
        Config cfg;
        lock (trava) cfg = config;
        var p = new PedidoAgente
        {
            PlacaDeVideo = cfg.PlacaDeVideo, Ventoinha = VentoinhasEfetivas(cfg).Gpu, Graficos = GraficosEfetivos(cfg), Telas = cfg.Telas,
            Sobreposicao = cfg.Jogos.Sobreposicao, LimiteQuadros = LimiteEfetivo(cfg), Windows = cfg.Windows,
            Jogos = JogosPeloDriver ? JogoNoDriver.De(cfg) : null, LimiteGeral = cfg.Jogos.LimiteQuadros,
        };
        var falhas = await PedirAgente(p);
        if (falhas.Count > 0) Avisar("Placa de vídeo e telas, ao abrir a janela: " + string.Join(", ", falhas));
        _ = Evento("faixas", null);
        await RelerFaixas();
        // Logo depois do login o driver ainda responde que não aceita recursos que aceita.
        await Task.Delay(30000);
        if (agente != c) return;
        await RelerFaixas();
        await AtualizarPerfisProntos();
    }

    async Task AtualizarPerfisProntos()
    {
        Config n;
        lock (trava) n = Json.Copia(config);
        if (!Padroes.AtualizarPerfisProntos(n, faixas)) return;
        try { await Trocar(n, "perfis prontos atualizados", guardarNoPerfil: false); }
        catch (ErroSetupHub e) { Registro.Aviso("Perfis prontos não atualizados: " + e.Message); }
    }

    // Faixas em disco podem ser de outra versão; a limpeza é por grupo, não por área, porque o serviço grava na mesma área ("ventoinhas.placa").
    void JuntarFaixas(Faixas fg, Dictionary<string, Faixa> campos)
    {
        static string Grupo(string k) => k.LastIndexOf('.') is int p and > 0 ? k[..(p + 1)] : k;
        var grupos = fg.Campos.Keys.Select(Grupo).ToHashSet();
        bool telasLidas = fg.AreasLidas.Contains("telas");
        foreach (var k in campos.Keys.Where(k => grupos.Contains(Grupo(k)) || telasLidas && k.StartsWith("telas.", StringComparison.Ordinal)).ToList()) campos.Remove(k);
        foreach (var (k, v) in fg.Campos) campos[k] = v;
        foreach (var a in fg.AreasLidas) if (!faixas.AreasLidas.Contains(a)) faixas.AreasLidas.Add(a);
        faixas.Telas = fg.Telas; faixas.Gpu = fg.Gpu ?? faixas.Gpu; faixas.AjustesDeVideo = fg.AjustesDeVideo; faixas.RivaTuner = fg.RivaTuner;
        faixas.Campos = campos;
        // Os campos que o serviço ajusta valem sobre os da janela.
        ajustesVideo?.Faixas(faixas);
    }

    readonly SemaphoreSlim travaFaixas = new(1, 1);

    // Devolve se alguma faixa mudou.
    async Task<bool> RelerFaixas()
    {
        var c = agente;
        if (c is null || !hardwareLido.Task.IsCompleted) return false;
        await travaFaixas.WaitAsync();
        try
        {
            var r = await c.PedirAsync("agente.faixas", null, 30000);
            if (!r.Ok || Json.Ler<Faixas>(r.Dados) is not { } fg) return false;
            var antes = Json.Texto(faixas);
            JuntarFaixas(fg, new(faixas.Campos));
            if (Json.Texto(faixas) == antes) return false;
            SalvarFaixas();
            _ = Evento("faixas", null);
            return true;
        }
        catch (Exception e) { Registro.Erro("Reler o que o driver de vídeo aceita", e); return false; }
        finally { travaFaixas.Release(); }
    }

    void AgenteSaiu()
    {
        agente = null;
        gpuAgente = null;
        fpsAgente = null;
        Registro.Info("Janela do SetupHub fechou: placa de vídeo e telas ficam como estão.");
    }

    // A leitura do driver, feita pela janela, tem prioridade; sem a janela vale a biblioteca de sensores.
    void MesclarGpu(Estado e)
    {
        var g = gpuAgente;
        if (g is null || Environment.TickCount64 - gpuAgenteEm > 3000) return;
        var d = e.Gpu;
        d.Nome = g.Nome.Length > 0 ? g.Nome : d.Nome;
        d.Temp = g.Temp ?? d.Temp; d.TempQuente = g.TempQuente ?? d.TempQuente; d.TempMemoria = g.TempMemoria ?? d.TempMemoria;
        d.Consumo = g.Consumo ?? d.Consumo; d.ConsumoTotal = g.ConsumoTotal ?? d.ConsumoTotal; d.Tensao = g.Tensao ?? d.Tensao;
        d.Clock = g.Clock ?? d.Clock; d.ClockMemoria = g.ClockMemoria ?? d.ClockMemoria; d.Uso = g.Uso ?? d.Uso;
        d.VramUsada = g.VramUsada ?? d.VramUsada; d.VramTotal = g.VramTotal ?? d.VramTotal;
        d.FanRpm = g.FanRpm ?? d.FanRpm; d.FanPorcentagem = g.FanPorcentagem ?? d.FanPorcentagem; d.TempEntrada = g.TempEntrada ?? d.TempEntrada;
    }

    void Transmitir(Estado e)
    {
        List<Conexao> lista;
        lock (assinantes) { if (assinantes.Count == 0) return; lista = assinantes.ToList(); }
        var dados = Json.Elemento(e);
        foreach (var c in lista) _ = EnviarSeguro(c, new Mensagem { Tipo = "evento", Comando = "estado", Dados = dados });
    }

    Task Evento(string tipo, System.Text.Json.JsonElement? dados)
    {
        List<Conexao> lista;
        lock (assinantes) lista = assinantes.ToList();
        return Task.WhenAll(lista.Select(c => EnviarSeguro(c, new Mensagem { Tipo = "evento", Comando = tipo, Dados = dados })));
    }

    static async Task EnviarSeguro(Conexao c, Mensagem m)
    {
        try { await c.EnviarAsync(m).ConfigureAwait(false); } catch { }
    }
}
