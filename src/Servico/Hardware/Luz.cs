using SetupHub.Nucleo;
using SetupHub.Servico.Hardware.ControladoresLuz;

namespace SetupHub.Servico.Hardware;

sealed class Luz
{
    readonly IControladorLuz? ctl;
    readonly object trava = new();
    Thread? laco;
    volatile bool rodando;
    readonly AutoResetEvent acordar = new(false);
    ConfigLuz cfg = new();
    readonly Dictionary<string, EfeitoLuz> efeitoAtual = new();
    Func<Dictionary<string, double>> leituras = () => new();
    public Func<double> NivelSom = () => 0;
    public Func<bool> AlertaAtivo = () => false;
    public Func<bool> JogoAberto = () => false;
    public Func<string?> CorJogo = () => null;
    bool volumeRecusado;
    public volatile bool TelaApagada;
    public string? Falha { get; private set; }
    public bool Disponivel => ctl is { Pronto: true };
    public IReadOnlyList<string> ServicosConcorrentes => ctl?.ServicosConcorrentes ?? Array.Empty<string>();
    public IReadOnlyList<string> ProgramasConcorrentes => ctl?.ProgramasConcorrentes ?? Array.Empty<string>();
    public string? ProgramaDoFabricante => ctl?.ProgramaDoFabricante;

    public Luz(Placa placa) { ctl = ControladorLuzPorFabricante.Para(placa); }

    static EfeitoLuz Apagado => new() { Tipo = "desligado", Cores = new() { "#000000" }, Brilho = 0 };

    public void Iniciar(Func<Dictionary<string, double>> fonteLeituras)
    {
        leituras = fonteLeituras;
        if (ctl is null) { Falha = "o SetupHub não controla a luz desta placa"; return; }
        if (!ctl.Abrir()) { Falha = ctl.Motivo; Registro.Aviso("Luz: " + ctl.Motivo); return; }
        rodando = true;
        laco = new Thread(() => Laco(ctl)) { IsBackground = true, Name = "luz", Priority = ThreadPriority.BelowNormal };
        laco.Start();
    }

    public static Dictionary<string, EfeitoLuz> Resolver(ConfigLuz c)
    {
        var r = new Dictionary<string, EfeitoLuz>();
        foreach (var s in c.Saidas)
        {
            EfeitoLuz f;
            var nome = s.Plano ?? c.Plano;
            var plano = c.Planos.FirstOrDefault(p => p.Nome == nome);
            if (!c.Ligada || !s.Ativa) f = Apagado;
            else if (plano is not null) f = plano.PorSaida.TryGetValue(s.Id, out var ps) ? ps : plano.Efeito;
            else f = s.Efeito;
            r[s.Id] = f;
        }
        return r;
    }

    public List<string> Aplicar(ConfigLuz c)
    {
        lock (trava)
        {
            cfg = c;
            efeitoAtual.Clear();
            foreach (var (k, v) in Resolver(c)) efeitoAtual[k] = v;
            acordar.Set();
            return Gravar(false, forcar: true);
        }
    }

    bool Alerta(EfeitoLuz f) => (cfg.AlertaPisca || f.Tipo == "alerta") && AlertaAtivo();

    EfeitoLuz Final(EfeitoLuz f, Dictionary<string, double> l)
    {
        if (TelaApagada && cfg.ApagarComTela) return Apagado;
        if (Alerta(f)) return new EfeitoLuz { Tipo = "respiracao", Cores = new() { cfg.CorAlerta }, Brilho = 100, Velocidade = 2 };
        var n = Nativo(f, l, JogoAberto(), CorJogo());
        return NoiteQuente() && n.Tipo != "desligado" ? Aquecer(n) : n;
    }

    public static EfeitoLuz Nativo(EfeitoLuz f, Dictionary<string, double> l, bool jogo = false, string? corJogo = null)
    {
        if (!CoresLuz.Calculados.Contains(f.Tipo)) return f;
        var cores = f.Cores.Count == 0 ? new List<string> { "#FFFFFF" } : f.Cores;
        string cor = f.Tipo switch
        {
            "temperatura" => CoresLuz.Temperatura(f, Temperatura(f.Fonte, l)),
            "carga" => CoresLuz.Hex(CoresLuz.Gradiente(cores, (l.TryGetValue(f.Fonte == "gpu" ? "gpu.uso" : "cpu.uso", out var u) ? u : 0) / 100)),
            "jogo" => jogo ? corJogo ?? cores[Math.Min(1, cores.Count - 1)] : cores[0],
            "horario" => CoresLuz.Hex(CoresLuz.Gradiente(cores, DateTime.Now.TimeOfDay.TotalHours / 24)),
            _ => cores[0],
        };
        return new EfeitoLuz { Tipo = "fixo", Cores = new() { cor }, Brilho = f.Brilho };
    }

    static double? Temperatura(string fonte, Dictionary<string, double> l)
    {
        double? Le(string k) => l.TryGetValue(k, out var v) ? v : null;
        return fonte switch
        {
            "gpu" => Le("gpu.quente") ?? Le("gpu.temp"),
            "maior" => Math.Max(Le("cpu.temp") ?? 0, Le("gpu.quente") ?? Le("gpu.temp") ?? 0) is var m && m > 0 ? m : null,
            _ => Le("cpu.temp"),
        };
    }

    List<string> Gravar(bool guardar, Dictionary<string, EfeitoLuz>? fixos = null, bool forcar = false)
    {
        if (ctl is null) return new() { "controlador" };
        var l = leituras();
        var finais = new Dictionary<string, EfeitoLuz>();
        foreach (var s in cfg.Saidas)
            if (efeitoAtual.TryGetValue(s.Id, out var f)) finais[s.Id] = fixos?.GetValueOrDefault(s.Id) ?? Final(f, l);
        var falhas = ctl.Gravar(finais, guardar, forcar);
        Falha = ctl.Falha;
        return falhas;
    }

    bool NoiteQuente() => cfg.NoiteQuente && Horario.Dentro(cfg.NoiteInicio, cfg.NoiteFim, DateTime.Now);

    static EfeitoLuz Aquecer(EfeitoLuz f)
    {
        var c = Json.Copia(f);
        c.Cores = f.Cores.Select(x => { var (r, g, b) = CoresLuz.Rgb(x); return CoresLuz.Hex((r, g * 0.72, b * 0.38)); }).ToList();
        return c;
    }

    void Laco(IControladorLuz controlador)
    {
        int ciclo = 0;
        while (rodando)
        {
            bool musica = false;
            int volta;
            try
            {
                lock (trava)
                {
                    musica = efeitoAtual.Values.Any(f => f.Tipo == "musica") && !(TelaApagada && cfg.ApagarComTela);
                    volta = ++ciclo;
                    if (!musica || volta % 10 == 0) Gravar(false);
                }
                if (musica && volta % 2 == 0)
                {
                    int v = (int)Math.Round(Math.Clamp(NivelSom(), 0, 1) * 100);
                    if (!controlador.Volume(v, v, v) && !volumeRecusado) { volumeRecusado = true; Registro.Aviso("Luz: o controlador recusou o volume do efeito Música."); }
                }
            }
            catch (Exception e) { Registro.Erro("Efeito de luz", e); Thread.Sleep(1000); }
            acordar.WaitOne(musica ? 100 : 1000);
        }
    }

    // Sem o SetupHub nada recalcula a cor nem manda o volume: o efeito fica parado na cor de agora (Música vira Respiração).
    public bool Encerrar()
    {
        if (ctl is null) return true;
        rodando = false;
        acordar.Set();
        laco?.Join(1500);
        lock (trava)
        {
            var l = leituras();
            var fixos = efeitoAtual.ToDictionary(kv => kv.Key, kv =>
            {
                var f = kv.Value.Tipo == "musica" ? new EfeitoLuz { Tipo = "respiracao", Cores = kv.Value.Cores.ToList(), Brilho = kv.Value.Brilho, Velocidade = kv.Value.Velocidade, ArcoIris = kv.Value.ArcoIris } : kv.Value;
                return Nativo(f, l);
            });
            var falhas = Gravar(true, fixos);
            ctl.Dispose();
            if (falhas.Count == 0) Registro.Info("Luz trocada por efeitos do próprio controlador e guardada.");
            return falhas.Count == 0;
        }
    }
}
