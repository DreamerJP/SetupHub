using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SetupHub.Nucleo;

public sealed record JogoNoDisco(string Nome, string Executavel);

// Reconhece um jogo pelos arquivos do motor ou pelas bibliotecas que o programa usa, sem depender de loja nem de driver.
public static partial class BuscaDeJogos
{
    // Um jogo Unreal numa biblioteca dentro de Arquivos de Programas fica na oitava.
    const int NiveisNoDisco = 11, NiveisNoUsuario = 4;
    // Abrir um arquivo que só existe na nuvem faz o Windows baixar.
    const FileAttributes SoNaNuvem = FileAttributes.Offline | (FileAttributes)0x00040000 | (FileAttributes)0x00400000;

    static readonly HashSet<string> PastasFora = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows", "Windows.old", "System Volume Information", "ProgramData", "AppData", "WindowsApps", "Common Files", "Recovery", "PerfLogs", "node_modules",
    };
    // Nomes de pasta que não dizem qual é o jogo.
    static readonly HashSet<string> PastasSemNome = new(StringComparer.OrdinalIgnoreCase)
    {
        "live", "game", "games", "client", "content", "bin", "binaries", "build", "release", "x64", "x86", "win64", "win32", "windows", "windowsclient", "windowsnoeditor", "retail",
    };

    [GeneratedRegex(@"crash|report|unins|setup|install|launcher|bootstrap|helper|redist|repair|updat|patcher|service|subprocess|handler|uploader|anti-?cheat|protected_game|_be$|_eac|webview|server|editor|vconsole|compiler|benchmark|config", RegexOptions.IgnoreCase)]
    private static partial Regex Auxiliar();
    [GeneratedRegex(@"-(win64|win32|wingdk)-shipping$", RegexOptions.IgnoreCase)]
    private static partial Regex Unreal();
    [GeneratedRegex(@"^(d3d(8|9|10|10_1|11|12)|dxgi|vulkan-1|opengl32)\.dll$")]
    private static partial Regex Grafico();
    [GeneratedRegex(@"^(xinput.*|gameinput.*|dinput8|sdl[23]|steam_api(64)?|eossdk.*|galaxy(64)?)\.dll$")]
    private static partial Regex ControleOuLoja();
    [GeneratedRegex(@"[®™©]|\((tm|r|c)\)", RegexOptions.IgnoreCase)]
    private static partial Regex Marca();

    sealed record Achado(string Executavel, string Raiz, string? Nome);

    public static List<JogoNoDisco> Procurar(CancellationToken ct = default)
    {
        var achados = new List<Achado>();
        foreach (var d in DriveInfo.GetDrives())
        {
            // Unidades de nuvem se apresentam como disco fixo em FAT32.
            try { if (d.DriveType != DriveType.Fixed || !d.IsReady || d.DriveFormat == "FAT32") continue; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            Varrer(d.RootDirectory.FullName, NiveisNoDisco, achados, ct);
        }
        Varrer(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), NiveisNoUsuario, achados, ct);
        return Nomear(achados, Instalados());
    }

    public static List<JogoNoDisco> ProcurarEm(string pasta, IReadOnlyList<(string Pasta, string Nome)> instalados)
    {
        var achados = new List<Achado>();
        Varrer(pasta, NiveisNoDisco, achados, default);
        return Nomear(achados, instalados);
    }

    static void Varrer(string inicio, int niveis, List<Achado> achados, CancellationToken ct)
    {
        var fila = new Stack<(DirectoryInfo Pasta, int Nivel)>();
        fila.Push((new DirectoryInfo(inicio), 0));
        while (fila.TryPop(out var atual))
        {
            ct.ThrowIfCancellationRequested();
            var pastas = new List<DirectoryInfo>();
            var arquivos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var programas = new List<FileInfo>();
            try
            {
                foreach (var item in atual.Pasta.EnumerateFileSystemInfos())
                {
                    if (item is DirectoryInfo p) { if ((p.Attributes & FileAttributes.ReparsePoint) == 0) pastas.Add(p); continue; }
                    arquivos.Add(item.Name);
                    if (item.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) && (item.Attributes & SoNaNuvem) == 0) programas.Add((FileInfo)item);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }

            programas.RemoveAll(p => Auxiliar().IsMatch(Path.GetFileNameWithoutExtension(p.Name)));
            if (programas.Count > 0) Reconhecer(atual.Pasta, pastas, arquivos, programas, achados);
            if (atual.Nivel < niveis)
                foreach (var p in pastas)
                    if (!PastasFora.Contains(p.Name) && p.Name[0] is not ('$' or '.')) fila.Push((p, atual.Nivel + 1));
        }
    }

    static void Reconhecer(DirectoryInfo pasta, List<DirectoryInfo> pastas, HashSet<string> arquivos, List<FileInfo> programas, List<Achado> achados)
    {
        if (RaizUnreal(pasta) is { } raiz)
        {
            var finais = programas.Where(p => Unreal().IsMatch(Path.GetFileNameWithoutExtension(p.Name))).ToList();
            foreach (var p in finais.Count > 0 ? finais : programas) achados.Add(new(p.FullName, raiz, null));
            return;
        }
        bool source = arquivos.Contains("engine2.dll") || File.Exists(Path.Combine(pasta.FullName, "bin", "engine.dll"));
        foreach (var p in programas)
        {
            var nome = Path.GetFileNameWithoutExtension(p.Name);
            var dados = pastas.FirstOrDefault(d => d.Name.Equals(nome + "_Data", StringComparison.OrdinalIgnoreCase));
            if (dados is not null && (arquivos.Contains("UnityPlayer.dll") || File.Exists(Path.Combine(dados.FullName, "globalgamemanagers"))))
                achados.Add(new(p.FullName, pasta.FullName, NomeUnity(dados.FullName)));
            else if (source || Unreal().IsMatch(nome) || arquivos.Contains("data.win") || arquivos.Contains(nome + ".pck") || UsaGraficoComControle(p.FullName))
                achados.Add(new(p.FullName, pasta.FullName, NomeDoArquivo(p.FullName)));
        }
    }

    // Projeto\Binaries\Win64, com a pasta Engine ao lado do projeto ou, no Unreal 3, dentro dele.
    static string? RaizUnreal(DirectoryInfo pasta)
    {
        if (pasta.Name.ToLowerInvariant() is not ("win64" or "win32" or "wingdk") || pasta.Parent is not { } binarios || !binarios.Name.Equals("Binaries", StringComparison.OrdinalIgnoreCase)) return null;
        if (binarios.Parent is not { Parent: { } raiz } projeto || projeto.Name.Equals("Engine", StringComparison.OrdinalIgnoreCase)) return null;
        if (Directory.Exists(Path.Combine(projeto.FullName, "Engine"))) return projeto.FullName;
        return Directory.Exists(Path.Combine(raiz.FullName, "Engine")) ? raiz.FullName : null;
    }

    static bool UsaGraficoComControle(string arquivo)
    {
        var usadas = Bibliotecas(arquivo);
        return usadas.Any(b => Grafico().IsMatch(b)) && usadas.Any(b => ControleOuLoja().IsMatch(b));
    }

    static string? NomeUnity(string dados)
    {
        try { return File.ReadLines(Path.Combine(dados, "app.info")).Skip(1).FirstOrDefault(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    static string? NomeDoArquivo(string arquivo)
    {
        try { return FileVersionInfo.GetVersionInfo(arquivo).ProductName; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    static List<JogoNoDisco> Nomear(List<Achado> achados, IReadOnlyList<(string Pasta, string Nome)> instalados)
    {
        static bool Dentro(string arquivo, string pasta) => arquivo.StartsWith(pasta + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        string Nome(Achado a)
        {
            // Uma pasta com jogos diferentes é de uma loja, e o nome registrado é o dela.
            var registro = instalados.Where(i => Dentro(a.Executavel, i.Pasta)).OrderByDescending(i => i.Pasta.Length)
                .FirstOrDefault(i => !Auxiliar().IsMatch(i.Nome) && achados.Where(x => Dentro(x.Executavel, i.Pasta)).Select(x => x.Raiz).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1).Nome;
            foreach (var n in new[] { registro, a.Nome, NomeDaPasta(a.Raiz) })
                if (n is not null && Marca().Replace(n, "").Trim() is { Length: > 0 } limpo) return limpo;
            return Path.GetFileNameWithoutExtension(a.Executavel);
        }
        return achados.Select(a => new JogoNoDisco(Nome(a), a.Executavel))
            .DistinctBy(j => (j.Nome.ToLowerInvariant(), Path.GetFileName(j.Executavel).ToLowerInvariant()))
            .OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static string? NomeDaPasta(string raiz)
    {
        for (var p = new DirectoryInfo(raiz); p?.Parent is not null; p = p.Parent)
            if (!PastasSemNome.Contains(p.Name)) return p.Name;
        return null;
    }

    static List<(string Pasta, string Nome)> Instalados()
    {
        var r = new List<(string, string)>();
        foreach (var (raiz, vista) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            using var b = RegistryKey.OpenBaseKey(raiz, vista);
            using var lista = b.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
            foreach (var chave in lista?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                try
                {
                    using var k = lista!.OpenSubKey(chave);
                    if (k?.GetValue("DisplayName") is string nome && k.GetValue("InstallLocation") is string pasta && pasta.Trim(' ', '"') is { Length: > 3 } limpa)
                        r.Add((Path.TrimEndingDirectorySeparator(Path.GetFullPath(limpa)), nome));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException) { }
            }
        }
        return r;
    }

    // Tabelas de importação do formato PE: a normal e a de carga adiada.
    public static HashSet<string> Bibliotecas(string arquivo)
    {
        var nomes = new HashSet<string>();
        try
        {
            using var f = File.OpenHandle(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            byte[] Ler(long onde, int quanto)
            {
                var b = new byte[quanto];
                int lidos = 0;
                while (lidos < quanto && RandomAccess.Read(f, b.AsSpan(lidos), onde + lidos) is > 0 and var n) lidos += n;
                return b;
            }
            static uint U32(byte[] b, int i) => i >= 0 && i + 4 <= b.Length ? BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i)) : 0;
            static ushort U16(byte[] b, int i) => i >= 0 && i + 2 <= b.Length ? BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(i)) : (ushort)0;

            var c = Ler(0, 4096);
            int pe = (int)Math.Min(U32(c, 60), 1u << 20);
            if (U16(c, 0) != 0x5A4D) return nomes;
            if (pe > 2048) { c = Ler(pe, 4096); pe = 0; }
            if (U32(c, pe) != 0x4550) return nomes;
            int opcional = pe + 24, secoes = opcional + U16(c, pe + 20), diretorios = opcional + (U16(c, opcional) == 0x20B ? 112 : 96);
            long? Lugar(uint rva)
            {
                for (int i = 0; i < U16(c, pe + 6); i++)
                {
                    int s = secoes + i * 40;
                    uint va = U32(c, s + 12), bruto = U32(c, s + 16);
                    if (rva >= va && rva - va < bruto) return rva - va + U32(c, s + 20);
                }
                return null;
            }
            foreach (var (indice, tamanho, campo) in new[] { (1, 20, 12), (13, 32, 4) })
            {
                if (U32(c, diretorios + indice * 8) is not (> 0 and var rva) || Lugar(rva) is not { } onde) continue;
                var tabela = Ler(onde, tamanho * 512);
                for (int i = campo; U32(tabela, i) is > 0 and var nome; i += tamanho)
                {
                    if (Lugar(nome) is not { } inicio) break;
                    var texto = Ler(inicio, 64);
                    int fim = Array.IndexOf(texto, (byte)0);
                    if (fim > 0) nomes.Add(Encoding.ASCII.GetString(texto, 0, fim).ToLowerInvariant());
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return nomes;
    }
}
