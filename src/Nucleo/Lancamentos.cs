using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace SetupHub.Nucleo;

public sealed class VersaoNova
{
    public string Versao { get; init; } = "";
    public DateTime Data { get; init; }
    // Texto do release como foi escrito no GitHub, com a marcação de títulos, listas e negrito.
    public string Notas { get; init; } = "";
    public string Instalador { get; init; } = "";
    public string NomeArquivo { get; init; } = "";
    public long Tamanho { get; init; }
    public string Sha256 { get; init; } = "";
    // Versões publicadas entre a instalada e esta, da mais nova para a mais antiga: quem pulou alguma vê o que mudou nela.
    public IReadOnlyList<NotasDeVersao> Anteriores { get; init; } = [];
}

public sealed record NotasDeVersao(string Versao, DateTime Data, string Notas);

// Pelo último release publicado no GitHub: o repositório é público e a consulta não precisa de login.
public static class Lancamentos
{
    static readonly HttpClient http = Criar();

    static HttpClient Criar()
    {
        var h = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        h.DefaultRequestHeaders.UserAgent.ParseAdd(Produto.Nome);
        return h;
    }

    public static string? FalhaDeRede(Exception e) => e switch
    {
        TaskCanceledException => "o site não respondeu a tempo",
        HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError or HttpRequestError.ProxyTunnelError } => "sem conexão com a internet",
        _ => null,
    };

    // Nula quando a versão instalada já é a mais nova.
    public static async Task<VersaoNova?> Procurar(CancellationToken ct = default)
    {
        using var tempo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        tempo.CancelAfter(TimeSpan.FromSeconds(20));
        using var pedido = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Produto.Repositorio}/releases/latest");
        pedido.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var r = await http.SendAsync(pedido, tempo.Token);
        if (!r.IsSuccessStatusCode) throw new ErroSetupHub($"o GitHub respondeu com o código {(int)r.StatusCode}");
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync(tempo.Token));
        var raiz = doc.RootElement;
        string Texto(JsonElement e, string nome) => e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        var tag = Texto(raiz, "tag_name");
        if (!MaisNova(tag, Produto.Versao)) return null;
        var exe = raiz.TryGetProperty("assets", out var anexos)
            ? anexos.EnumerateArray().FirstOrDefault(a => Texto(a, "name").EndsWith("-Instalador.exe", StringComparison.OrdinalIgnoreCase))
            : default;
        if (exe.ValueKind != JsonValueKind.Object) throw new ErroSetupHub($"o release {tag} não tem instalador");
        var digest = Texto(exe, "digest");
        return new VersaoNova
        {
            Versao = tag.TrimStart('v', 'V'),
            Data = Data(Texto(raiz, "published_at")),
            Notas = Texto(raiz, "body").Replace("\r\n", "\n"),
            Instalador = Texto(exe, "browser_download_url"),
            NomeArquivo = Texto(exe, "name"),
            Tamanho = exe.TryGetProperty("size", out var t) && t.TryGetInt64(out var bytes) ? bytes : 0,
            Sha256 = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..].ToLowerInvariant() : "",
            Anteriores = await Intermediarias(tag, Produto.Versao, tempo.Token),
        };
    }

    static DateTime Data(string iso) =>
        DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d.ToLocalTime() : default;

    // Falha aqui não impede a atualização: sem a lista, a tela mostra só as notas da versão nova.
    static async Task<IReadOnlyList<NotasDeVersao>> Intermediarias(string nova, string instalada, CancellationToken ct)
    {
        try
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Produto.Repositorio}/releases?per_page=100");
            pedido.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var r = await http.SendAsync(pedido, ct);
            if (!r.IsSuccessStatusCode) return [];
            using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct));
            var lista = new List<(Version numero, NotasDeVersao notas)>();
            foreach (var rel in doc.RootElement.EnumerateArray())
            {
                if (rel.TryGetProperty("draft", out var rascunho) && rascunho.ValueKind == JsonValueKind.True) continue;
                if (rel.TryGetProperty("prerelease", out var teste) && teste.ValueKind == JsonValueKind.True) continue;
                var tag = rel.TryGetProperty("tag_name", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "";
                if (!MaisNova(tag, instalada) || !MaisNova(nova, tag.TrimStart('v', 'V'))) continue;
                string Texto(string nome) => rel.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
                lista.Add((Version.Parse(tag.TrimStart('v', 'V')), new NotasDeVersao(tag.TrimStart('v', 'V'), Data(Texto("published_at")), Texto("body").Replace("\r\n", "\n"))));
            }
            return lista.OrderByDescending(x => x.numero).Select(x => x.notas).ToList();
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException or TaskCanceledException) { return []; }
    }

    public static bool MaisNova(string tag, string instalada) =>
        Version.TryParse(tag.TrimStart('v', 'V'), out var nova) && Version.TryParse(instalada, out var atual) && nova > atual;

    // Arquivo que não bate com o código de verificação publicado pelo GitHub é apagado e nunca chega a rodar.
    public static async Task<string> Baixar(VersaoNova v, string pasta, Action<long, long>? progresso, CancellationToken ct)
    {
        if (v.Sha256.Length == 0) throw new ErroSetupHub($"o GitHub não publicou o código de verificação do instalador {v.Versao}");
        Directory.CreateDirectory(pasta);
        var destino = Path.Combine(pasta, Path.GetFileName(v.NomeArquivo));
        try
        {
            using (var r = await http.GetAsync(v.Instalador, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                if (!r.IsSuccessStatusCode) throw new ErroSetupHub($"o download respondeu com o código {(int)r.StatusCode}");
                long total = r.Content.Headers.ContentLength ?? v.Tamanho;
                await using var origem = await r.Content.ReadAsStreamAsync(ct);
                await using var arquivo = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, true);
                var buffer = new byte[1 << 16];
                long lidos = 0;
                int n;
                while ((n = await origem.ReadAsync(buffer, ct)) > 0)
                {
                    await arquivo.WriteAsync(buffer.AsMemory(0, n), ct);
                    lidos += n;
                    progresso?.Invoke(lidos, total);
                }
            }
            await using (var ler = File.OpenRead(destino))
            {
                var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(ler, ct));
                if (hash != v.Sha256) throw new ErroSetupHub("o arquivo baixado não confere com o publicado no GitHub");
            }
            return destino;
        }
        catch
        {
            try { File.Delete(destino); } catch { }
            throw;
        }
    }
}
