using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using SetupHub.Nucleo;

namespace SetupHub.Janela;

static class Atualizador
{
    // Linha 1: quando procurou pela última vez; linha 2: versão que a pessoa escolheu pular.
    static string Preferencias => Path.Combine(Caminhos.Usuario, "atualizacao.txt");
    public static string Pasta => Path.Combine(Path.GetTempPath(), Produto.Nome + "-atualizacao");

    // Uma procura por dia ao abrir. O instalador baixado na atualização anterior não serve mais e sai antes.
    public static async Task AoAbrir()
    {
        try { if (Directory.Exists(Pasta)) Directory.Delete(Pasta, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (DateTime.UtcNow - Ler().procurado < TimeSpan.FromHours(20)) return;
        await Task.Delay(TimeSpan.FromSeconds(30));
        await Procurar(false);
    }

    // pedido: veio de botão ou comando, então o resultado aparece mesmo sem versão nova e a versão pulada volta a ser oferecida.
    public static async Task Procurar(bool pedido)
    {
        VersaoNova? v;
        try { v = await Lancamentos.Procurar(); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or ErroSetupHub or JsonException)
        {
            if (pedido) App.Janela?.Aviso("Não deu para procurar atualizações: " + e.Message, true);
            return;
        }
        var pulada = Ler().pulada;
        Gravar(DateTime.UtcNow, pulada);
        if (v is null)
        {
            if (pedido) App.Janela?.Aviso($"O {Produto.Nome} {Produto.Versao} já é a versão mais nova.");
            return;
        }
        if (!pedido && v.Versao == pulada) return;
        if (App.Janela is { IsVisible: true } janela) janela.MostrarNovaVersao(v);
        else App.Bandeja.Notificar($"{Produto.Nome} {v.Versao} disponível", "Clique para ver o que mudou e atualizar.", () => { App.Mostrar(); App.Janela!.MostrarNovaVersao(v); });
    }

    public static void Pular(string versao) => Gravar(Ler().procurado, versao);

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

    static (DateTime procurado, string pulada) Ler()
    {
        try
        {
            var l = File.ReadAllLines(Preferencias);
            return (new DateTime(long.Parse(l[0]), DateTimeKind.Utc), l.Length > 1 ? l[1] : "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            return (DateTime.MinValue, "");
        }
    }

    static void Gravar(DateTime procurado, string pulada)
    {
        try
        {
            Directory.CreateDirectory(Caminhos.Usuario);
            File.WriteAllLines(Preferencias, new[] { procurado.Ticks.ToString(), pulada });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { RegistroJanela.Erro("Gravar a preferência de atualização", e); }
    }
}
