using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using SetupHub.Nucleo;

namespace SetupHub.Janela;

static class Atualizador
{
    // Linha 1: quando procurou pela última vez; linha 2: versão que a pessoa escolheu pular; linha 3: versão nova achada.
    static string Preferencias => Path.Combine(Caminhos.Usuario, "atualizacao.txt");
    public static string Pasta => Path.Combine(Path.GetTempPath(), Produto.Nome + "-atualizacao");
    // 20 horas e não 24: quem liga o PC todo dia um pouco mais cedo que na véspera ficaria um dia sem procura.
    static readonly TimeSpan Intervalo = TimeSpan.FromHours(20);
    static Timer? relogio;
    static VersaoNova? encontrada;

    // O instalador baixado na atualização anterior não serve mais e sai antes.
    public static void AoAbrir()
    {
        try { if (Directory.Exists(Pasta)) Directory.Delete(Pasta, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        relogio = new Timer(_ => App.Interface(() => _ = Procurar(false)));
        var (procurado, pulada, achada) = Ler();
        // As notas da versão achada não ficam gravadas: para mostrar a tela de novo, procura já na abertura.
        bool ignorada = Lancamentos.MaisNova(achada, Produto.Versao) && achada != pulada;
        Agendar(ignorada ? DateTime.UtcNow : procurado + Intervalo);
    }

    // Nunca antes de 30 s: a procura não disputa a entrada do Windows.
    static void Agendar(DateTime quando)
    {
        var espera = quando - DateTime.UtcNow;
        relogio?.Change(espera < TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : espera, Timeout.InfiniteTimeSpan);
    }

    // pedido: veio de botão ou comando, então o resultado aparece mesmo sem versão nova e a versão pulada volta a ser oferecida.
    public static async Task Procurar(bool pedido)
    {
        VersaoNova? v;
        try { v = await Lancamentos.Procurar(); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or ErroSetupHub or JsonException)
        {
            var rede = Lancamentos.FalhaDeRede(e);
            if (pedido) App.Janela?.Aviso("Não deu para procurar atualizações: " + (rede is null ? e.Message : rede + "."), true);
            else if (rede is null) RegistroJanela.Erro("Procura diária de versão nova", e);
            Agendar(DateTime.UtcNow + TimeSpan.FromHours(1));
            return;
        }
        var pulada = Ler().pulada;
        encontrada = v;
        Gravar(DateTime.UtcNow, pulada, v?.Versao ?? "");
        Agendar(DateTime.UtcNow + Intervalo);
        if (v is null)
        {
            if (pedido) App.Janela?.Aviso($"O {Produto.Nome} {Produto.Versao} já é a versão mais nova.");
            return;
        }
        if (!pedido && v.Versao == pulada) return;
        if (App.Janela is { IsVisible: true } janela) janela.MostrarNovaVersao(v);
        else App.Bandeja.Notificar($"{Produto.Nome} {v.Versao} disponível", "Clique para ver o que mudou e atualizar.", App.Mostrar);
    }

    // O aviso do Windows some sem ser visto com o "não perturbe" ligado, que o próprio SetupHub liga durante jogos.
    public static void MostrarSePendente()
    {
        if (encontrada is not { } v || v.Versao == Ler().pulada) return;
        App.Janela?.MostrarNovaVersao(v);
    }

    public static void Pular(string versao)
    {
        var (procurado, _, achada) = Ler();
        Gravar(procurado, versao, achada);
    }

    // Falso quando a pessoa recusa a permissão do Windows.
    public static bool Instalar(string arquivo)
    {
        try
        {
            // Fora da pasta do programa: processo com ela como pasta atual impede o instalador de trocá-la.
            using var p = Process.Start(new ProcessStartInfo(arquivo, "--automatico") { UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(arquivo)! });
            return true;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return false; }
    }

    static (DateTime procurado, string pulada, string achada) Ler()
    {
        try
        {
            var l = File.ReadAllLines(Preferencias);
            return (new DateTime(long.Parse(l[0]), DateTimeKind.Utc), l.Length > 1 ? l[1] : "", l.Length > 2 ? l[2] : "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or IndexOutOfRangeException or ArgumentOutOfRangeException or OverflowException)
        {
            return (DateTime.MinValue, "", "");
        }
    }

    static void Gravar(DateTime procurado, string pulada, string achada)
    {
        try
        {
            Directory.CreateDirectory(Caminhos.Usuario);
            ArquivoInteiro.Gravar(Preferencias, string.Join(Environment.NewLine, procurado.Ticks.ToString(), pulada, achada));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { RegistroJanela.Erro("Gravar a preferência de atualização", e); }
    }
}
