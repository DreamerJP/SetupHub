using System.Diagnostics;
using System.IO;

namespace SetupHub.Nucleo;

public static class ListaDeJogos
{
    // O jogo aberto é reconhecido pelo nome do arquivo.
    public static PerfilJogo? DoArquivo(Config c, string exe) =>
        c.Jogos.Lista.FirstOrDefault(j => string.Equals(Path.GetFileName(j.Executavel), Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase));

    public static Config ComJogo(Config c, string exe, string nome)
    {
        var n = Json.Copia(c);
        n.Jogos.Lista.Add(new PerfilJogo { Nome = nome, Executavel = exe, Perfil = n.Perfis.Any(p => p.Nome == "Desempenho") ? "Desempenho" : null });
        return n;
    }

    public static Config SemJogo(Config c, string exe)
    {
        var n = Json.Copia(c);
        n.Jogos.Lista.RemoveAll(j => j.Executavel == exe);
        return n;
    }

    public static string NomeDoArquivo(string exe)
    {
        try { if (FileVersionInfo.GetVersionInfo(exe).ProductName?.Trim() is { Length: > 0 } nome) return nome; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return Path.GetFileNameWithoutExtension(exe);
    }

    // Sem pontuação, porque muitos nomes têm símbolos que o teclado não digita. O nome inteiro vence o que só o contém.
    public static T Achar<T>(IReadOnlyCollection<T> jogos, Func<T, string> nome, string busca, string onde)
    {
        static string Simples(string s) => string.Concat(s.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        var b = Simples(busca);
        if (b.Length == 0) throw new ErroSetupHub("Faltou o nome do jogo. Veja: setuphub ajuda");
        var r = jogos.Where(j => Simples(nome(j)) == b).ToList();
        if (r.Count == 0) r = jogos.Where(j => Simples(nome(j)).Contains(b)).ToList();
        return r.Count switch
        {
            1 => r[0],
            0 => throw new ErroSetupHub($"\"{busca}\" não está {onde}."),
            _ => throw new ErroSetupHub($"\"{busca}\" serve para mais de um jogo: {string.Join(", ", r.Select(nome))}."),
        };
    }
}
