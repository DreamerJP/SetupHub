using System.IO;
using SetupHub.Nucleo;

namespace SetupHub.Janela;

// Os erros da janela vão para o arquivo de erros do serviço; sem serviço, ficam no arquivo da conta do usuário.
static class RegistroJanela
{
    static readonly object trava = new();
    static readonly Dictionary<string, (int pendentes, long enviadoEm)> vistos = new();

    // Erro que se repete a cada volta segue no máximo uma vez por minuto, com a contagem do intervalo.
    public static void Erro(string area, Exception? e)
    {
        var mensagem = e is null ? "" : $"{e.GetType().Name}: {e.Message}";
        var chave = area + "|" + mensagem;
        int vezes;
        lock (trava)
        {
            long agora = Environment.TickCount64;
            if (vistos.TryGetValue(chave, out var v) && agora - v.enviadoEm < 60000) { vistos[chave] = (v.pendentes + 1, v.enviadoEm); return; }
            vezes = (vistos.TryGetValue(chave, out var w) ? w.pendentes : 0) + 1;
            vistos[chave] = (0, agora);
        }
        _ = Enviar(area, mensagem, e?.ToString() ?? "", vezes);
    }

    // A janela está fechando: não dá tempo de esperar o serviço.
    public static void Fatal(Exception? e) => Local("Falha que fechou a janela", e is null ? "" : $"{e.GetType().Name}: {e.Message}", e?.ToString() ?? "", 1);

    static async Task Enviar(string area, string mensagem, string detalhe, int vezes)
    {
        try
        {
            if (App.Lig is { Ligada: true } lig
                && (await lig.Pedir("registro.erro", Ligacao.Args(("area", area), ("mensagem", mensagem), ("detalhe", detalhe), ("vezes", vezes)), 5000)).Ok) return;
        }
        catch { }
        Local(area, mensagem, detalhe, vezes);
    }

    static void Local(string area, string mensagem, string detalhe, int vezes)
    {
        try
        {
            Directory.CreateDirectory(Caminhos.Usuario);
            File.AppendAllText(Path.Combine(Caminhos.Usuario, "erros.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {area} ({vezes}x): {mensagem}\n{detalhe}\n\n");
        }
        catch { }
    }
}
