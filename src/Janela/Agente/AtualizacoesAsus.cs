using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Agente;

// Pelo serviço de suporte do site da ASUS, que responde sem login; a placa é procurada pelo nome que o Windows informa.
sealed class AtualizacoesAsus : IFonteAtualizacoes
{
    static readonly HttpClient http = Criar();
    readonly string placa;

    public AtualizacoesAsus(Peca placaMae) { placa = placaMae.Modelo; }

    static HttpClient Criar()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd(Produto.Nome);
        return h;
    }

    public string Pagina => $"https://www.asus.com/supportonly/{Uri.EscapeDataString(placa)}/HelpDesk_BIOS/";

    public async Task<List<Atualizacao>> Buscar(IntPtr janela, string biosInstalada, string dataBios)
    {
        var texto = await http.GetStringAsync($"https://www.asus.com/support/api/product.asmx/GetPDBIOS?website=global&model={Uri.EscapeDataString(placa)}&cpu=");
        return Interpretar(texto, placa, biosInstalada);
    }

    public static List<Atualizacao> Interpretar(string texto, string placa, string biosInstalada)
    {
        using var doc = JsonDocument.Parse(texto);
        if (!doc.RootElement.TryGetProperty("Result", out var res) || res.ValueKind != JsonValueKind.Object || !res.TryGetProperty("Obj", out var grupos))
            throw new ErroSetupHub($"o site da ASUS não encontrou a placa {placa}");
        var bios = grupos.EnumerateArray().FirstOrDefault(g => Texto(g, "Name") == "BIOS");
        var r = new List<Atualizacao>();
        if (bios.ValueKind != JsonValueKind.Object || !bios.TryGetProperty("Files", out var arquivos)) return r;
        // A ASUS numera a BIOS só com algarismos e em ordem; é o mesmo número que o Windows mostra como versão instalada.
        bool comparavel = int.TryParse(biosInstalada.Trim(), out int instalada);
        foreach (var a in arquivos.EnumerateArray().Where(a => Texto(a, "IsRelease") == "1").Take(3))
        {
            var versao = Texto(a, "Version");
            var data = DateTime.TryParseExact(Texto(a, "ReleaseDate"), "yyyy/MM/dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "";
            var endereco = a.TryGetProperty("DownloadUrl", out var url) && url.ValueKind == JsonValueKind.Object ? Texto(url, "Global") : "";
            r.Add(new Atualizacao
            {
                Tipo = "BIOS", Nome = Texto(a, "Description"), Versao = versao, Data = data, Endereco = endereco,
                Nova = comparavel && int.TryParse(versao, out int numero) && numero > instalada,
            });
        }
        return r;
    }

    static string Texto(JsonElement e, string nome) => e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
