using System.Diagnostics;
using SetupHub.Nucleo;

namespace SetupHub.Servico;

sealed partial class Motor
{
    PerfilJogo? jogoAtual;
    int processoDoJogo;
    long? jogoDesde;
    readonly Dictionary<string, long> alertaDesde = new();
    readonly HashSet<string> alertasAvisados = new();
    public double SegundosOcioso;
    // Uma troca por vez: a seguinte é decidida com o resultado da anterior.
    readonly SemaphoreSlim travaTroca = new(1, 1);

    void Automacao()
    {
        if (!hardwareLido.Task.IsCompleted) return;
        Dictionary<string, int> abertos;
        try
        {
            abertos = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses()) { try { abertos.TryAdd(p.ProcessName + ".exe", p.Id); } catch { } finally { p.Dispose(); } }
        }
        catch { return; }
        bool Aberto(string exe) => abertos.ContainsKey(Path.GetFileName(exe));

        if (!travaTroca.Wait(0)) return;
        bool soltar = true;
        try
        {
            Config c; lock (trava) c = config;
            var jogo = c.Jogos.Lista.FirstOrDefault(j => Aberto(j.Executavel));
            LerInicioDoJogo(jogo is null ? 0 : abertos[Path.GetFileName(jogo.Executavel)]);
            var presentes = TrocaAutomatica.Presentes(c, jogo, Aberto, SegundosOcioso, DateTime.Now);
            DecisaoDeTroca? decisao;
            bool guardar;
            lock (travaMaquina)
            {
                var antes = Json.Texto(maquina.Troca);
                decisao = TrocaAutomatica.Decidir(c, maquina.Troca, presentes);
                guardar = Json.Texto(maquina.Troca) != antes;
            }
            if (guardar) SalvarMaquina();
            var anterior = jogoAtual;
            bool outroJogo = jogo?.Executavel != anterior?.Executavel;
            if (!outroJogo && decisao is null) return;
            soltar = false;
            _ = Task.Run(async () => { try { await Executar(decisao, outroJogo, anterior, jogo); } finally { travaTroca.Release(); } });
        }
        finally { if (soltar) travaTroca.Release(); }
    }

    void LerInicioDoJogo(int processo)
    {
        if (processo == processoDoJogo) return;
        processoDoJogo = processo;
        jogoDesde = null;
        if (processo == 0) return;
        try { using var p = Process.GetProcessById(processo); jogoDesde = new DateTimeOffset(p.StartTime).ToUnixTimeMilliseconds(); }
        catch (Exception e) { Registro.Info($"Horário de abertura do jogo não lido: {e.Message}"); }
    }

    async Task Executar(DecisaoDeTroca? decisao, bool outroJogo, PerfilJogo? anterior, PerfilJogo? jogo)
    {
        if (outroJogo)
        {
            if (anterior is not null) Registro.Info($"Jogo fechado: {anterior.Nome}.");
            if (jogo is not null) Registro.Info($"Jogo aberto: {jogo.Nome}.");
            Config c; lock (trava) c = config;
            graficosAntesDoJogo = jogo is null ? null : decisao is not null ? Json.Copia(c.Jogos.Global) : GraficosDaBase(c);
            jogoAtual = jogo;
        }
        try { if (decisao is not null) await AplicarPerfil(decisao.Perfil, decisao.Motivo, decisao.AreasDeAntes); }
        catch (Exception e) { Avisar($"Perfil {decisao!.Perfil} não aplicado ({decisao.Motivo}): {e.Message}"); }
        if (!outroJogo) return;
        try { await AjustesDoJogo(anterior, jogo); }
        catch (Exception e) { Registro.Erro("Troca de jogo", e); }
        await Evento("jogo", Json.Elemento(new EventoTexto { Tipo = jogo is null ? "fechado" : "aberto", Texto = jogo?.Nome ?? anterior?.Nome ?? "" }));
    }

    // Serviço reiniciado com o jogo aberto: o perfil do jogo já está em uso, e o ajuste dos demais programas é o do perfil que volta.
    Ajustes3D? GraficosDaBase(Config c)
    {
        string? nome; lock (travaMaquina) nome = maquina.Troca.Base;
        return nome is not null && nome != c.PerfilAtivo && c.Perfis.FirstOrDefault(p => p.Nome == nome) is { Graficos: { } g } b && b.Areas.Contains("graficos") ? Json.Copia(g) : null;
    }

    async Task AjustesDoJogo(PerfilJogo? antes, PerfilJogo? agora)
    {
        Config c; lock (trava) c = config;
        bool Algum(Func<PerfilJogo, object?> campo) => new[] { antes, agora }.Any(j => j is not null && campo(j) is not null);
        if (agora?.Processador is { } proprio) await GravarProcessador(proprio);
        else if (antes?.Processador is not null) await GravarProcessador(c.Processador);
        if (Algum(c.Jogos.LuzDe) && luz.Disponivel) luz.Aplicar(LuzEfetiva(c));
        bool ventoinha = Algum(c.Jogos.VentoinhasDe);
        if (agente is not null && (antes is not null || ventoinha || agora is { Graficos: not null } or { LimiteQuadros: not null }))
            await PedirAgente(new PedidoAgente { Graficos = GraficosEfetivos(c), LimiteQuadros = LimiteEfetivo(c), Ventoinha = ventoinha ? VentoinhasEfetivas(c).Gpu : null });
    }

    // A entrada pode ter sido editada com o jogo aberto.
    PerfilJogo? JogoNaConfig(Config c) => jogoAtual is { } j ? c.Jogos.Lista.FirstOrDefault(x => x.Executavel == j.Executavel) ?? j : null;

    (Config? de, string? nivel, ConfigVentoinhas? v) ventoinhasJogo;

    ConfigVentoinhas VentoinhasEfetivas(Config c)
    {
        var nivel = JogoNaConfig(c) is { } j ? c.Jogos.VentoinhasDe(j) : null;
        if (nivel is null) return c.Ventoinhas;
        var cache = ventoinhasJogo;
        if (ReferenceEquals(cache.de, c) && cache.nivel == nivel) return cache.v!;
        var v = Json.Copia(c.Ventoinhas);
        Padroes.AplicarNivel(c, v, nivel, v.Saidas.Where(s => s.Modo != "bios" || ConectadaOuCalibrada(s.Id)).Select(s => s.Id).Append("gpu"));
        ventoinhasJogo = (c, nivel, v);
        return v;
    }

    string? LuzDoJogo(Config c) => JogoNaConfig(c) is { } j ? c.Jogos.LuzDe(j) : null;

    ConfigLuz LuzEfetiva(Config c)
    {
        var plano = LuzDoJogo(c);
        if (plano is null || !c.Luz.Planos.Any(p => p.Nome == plano)) return c.Luz;
        var l = Json.Copia(c.Luz);
        l.Plano = plano;
        foreach (var s in l.Saidas) s.Plano = null;
        return l;
    }

    // Campo vazio no envio devolve o valor do driver.
    Ajustes3D GraficosEfetivos(Config c) => JogosPeloDriver ? graficosAntesDoJogo ?? c.Jogos.Global : AjustesGraficos.Efetivos(c.Jogos.Global, JogoNaConfig(c));

    // O RivaTuner limita o jogo aberto; o limite do driver já está no perfil do jogo.
    int LimiteEfetivo(Config c) => (JogosPeloDriver && !faixas.RivaTuner ? GraficosEfetivos(c) : AjustesGraficos.Efetivos(c.Jogos.Global, JogoNaConfig(c))).LimiteQuadros ?? 0;

    // O driver lê os ajustes ao abrir o programa: ficam gravados antes, no perfil de cada jogo, e o global não muda com o jogo aberto.
    bool JogosPeloDriver => faixas.Campos.GetValueOrDefault("graficos.jogosNoDriver") is { Disponivel: true };
    Ajustes3D? graficosAntesDoJogo;

    // Temperatura só alerta depois de 5 s acima do valor.
    void Alertas(Config c, Estado e, Dictionary<string, double> l)
    {
        long agora = Environment.TickCount64;
        foreach (var a in c.Alertas.Where(x => x.Ligado))
        {
            string chave = a.Tipo + ":" + a.Sensor;
            string? texto = null;
            switch (a.Tipo)
            {
                case "temperatura":
                    if (l.TryGetValue(a.Sensor, out var t))
                    {
                        bool ativo = alertasAvisados.Contains(chave) ? t > a.Acima - 3 : t > a.Acima;
                        if (ativo) texto = $"{NomeSensor(a.Sensor)} em {t:0} °C, acima de {a.Acima:0} °C";
                    }
                    break;
                case "ventoinha-parada":
                    var paradas = e.Ventoinhas.Where(v => v.Defeito).Select(v => v.Nome).ToList();
                    if (paradas.Count > 0) texto = $"{string.Join(", ", paradas)} sem girar com o comando ligado";
                    break;
                case "queda-clock":
                    if (e.Cpu.TempMaisQuente >= a.Acima && e.Cpu.Uso > 50) texto = $"Processador em {e.Cpu.TempMaisQuente:0} °C sob carga: o clock cai por temperatura";
                    break;
            }
            if (texto is null) { alertaDesde.Remove(chave); alertasAvisados.Remove(chave); continue; }
            if (!alertaDesde.TryGetValue(chave, out var desde)) { alertaDesde[chave] = desde = agora; }
            if (agora - desde < 5000 && a.Tipo == "temperatura") continue;
            e.Alertas.Add(new AlertaAtivo { Tipo = a.Tipo, Texto = texto, Desde = Formato.Agora - (agora - desde) });
            if (alertasAvisados.Add(chave))
            {
                Registro.Aviso("Alerta: " + texto);
                _ = Evento("alerta", Json.Elemento(new EventoTexto { Tipo = a.Tipo, Texto = texto }));
            }
        }
    }

    static string NomeSensor(string s) => s switch
    {
        "cpu.temp" => "Processador",
        "gpu.temp" => "Placa de vídeo",
        "gpu.quente" => "Ponto mais quente da placa de vídeo",
        "gpu.memoria" => "Memória da placa de vídeo",
        "placa.sistema" => "Sistema",
        "placa.vrm" => "Reguladores",
        "placa.chipset" => "Chipset",
        "ssd.temp" => "SSD",
        _ => s,
    };
}
