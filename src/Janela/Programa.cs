using System.Windows;
using System.Windows.Threading;
using SetupHub.Janela.Agente;
using SetupHub.Nucleo;

namespace SetupHub.Janela;

static class Programa
{
    [STAThread]
    static int Main(string[] args)
    {
        var nome = $@"Local\{Produto.Nome}.Painel";
        using var unica = new Mutex(true, nome, out bool primeira);
        using var mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, nome + ".Mostrar");
        bool bandeja = args.Contains("--bandeja");
        // Abertura escondida (login) com a janela já rodando não traz a janela para a frente.
        if (!primeira) { if (!bandeja) mostrar.Set(); return 0; }
        return new App(bandeja, mostrar).Run();
    }
}

sealed class App : Application
{
    public static App Atual = null!;
    public static Ligacao Lig = null!;
    public static AgenteSessao Agente = null!;
    public static Bandeja Bandeja = null!;
    public static NotificacaoRapida Notificacao = null!;
    public static Painel? Janela;
    readonly bool iniciarEscondido;
    readonly EventWaitHandle sinal;

    public App(bool bandeja, EventWaitHandle sinal)
    {
        Atual = this;
        iniciarEscondido = bandeja;
        this.sinal = sinal;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, e) => { RegistroJanela.Erro("Falha não tratada na janela", e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => RegistroJanela.Fatal(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { RegistroJanela.Erro("Falha não tratada em segundo plano", e.Exception); e.SetObserved(); };
    }

    public static void Interface(Action a) => Atual.Dispatcher.BeginInvoke(a);
    public static Task InterfaceAsync(Func<Task> f) => Atual.Dispatcher.InvokeAsync(f).Task.Unwrap();
    public static Task<T> InterfaceAsync<T>(Func<Task<T>> f) => Atual.Dispatcher.InvokeAsync(f).Task.Unwrap();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Kit.K.P = Paleta.De(new ConfigAparencia());
        Kit.TextoInteiro.Ligar();
        Lig = new Ligacao();
        Bandeja = new Bandeja();
        Notificacao = new NotificacaoRapida();
        Agente = new AgenteSessao(Lig, Bandeja.Alca);
        Agente.Avisar = t => Interface(() => Janela?.Aviso(t));
        Lig.AoConfig += c => Interface(() => Aparencia(c.Aparencia));
        Lig.AoAviso += (tipo, texto) => Interface(() => Avisos(tipo, texto));
        Lig.AoSaindo += () => Interface(FecharJanela);
        Lig.Iniciar();
        Agente.Iniciar();
        Atualizador.AoAbrir();
        ThreadPool.RegisterWaitForSingleObject(sinal, (_, _) => Interface(Mostrar), null, -1, false);
        if (!iniciarEscondido) Mostrar();
        else Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { Janela ??= new Painel(); });
    }

    string? aparenciaAtual;

    void Aparencia(ConfigAparencia a)
    {
        var chave = $"{a.Tema}|{a.CorProcessador}|{a.CorPlacaDeVideo}|{a.Densidade}|{a.TamanhoTexto}|{(a.Tema == "windows" ? Paleta.WindowsClaro() : false)}";
        if (chave == aparenciaAtual) return;
        bool primeira = aparenciaAtual is null;
        aparenciaAtual = chave;
        Kit.K.P = Paleta.De(a);
        Kit.Botao.NovoTema();
        Janela?.Refazer();
        Bandeja.Refazer();
        Notificacao.Refazer();
    }

    void Avisos(string tipo, string texto)
    {
        if (texto.Length == 0) return;
        switch (tipo)
        {
            case "alerta": Bandeja.Notificar("Alerta do SetupHub", texto); Janela?.Aviso(texto, true); break;
            case "aviso": Janela?.Aviso(texto, true); break;
            case "tarefa": Bandeja.Notificar(Produto.Nome, texto); Janela?.Aviso(texto); break;
            case "atualizacoes": break;
        }
    }

    // Só a janela: o serviço continua com ventoinhas e luz.
    public static void FecharJanela()
    {
        Notificacao.Dispose();
        Bandeja.Remover();
        Agente.Dispose();
        Lig.Parar();
        Atual.Shutdown();
    }

    public static void Mostrar()
    {
        Janela ??= new Painel();
        Janela.Mostrar();
        Atualizador.MostrarSePendente();
    }

    public static async void Sair()
    {
        Notificacao.Dispose();
        Bandeja.Remover();
        try { await Lig.Pedir("sair", Ligacao.Args(("origem", "bandeja")), 15000); } catch { }
        Agente.Dispose();
        Lig.Parar();
        Atual.Shutdown();
    }
}
