using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SetupHub.Nucleo;

public enum Fabricante { Desconhecido, Amd, Intel, Nvidia, Msi, Asus, Gigabyte, AsRock, Ami, Insyde, Phoenix }

public sealed class Peca
{
    public Fabricante Fabricante { get; set; }
    public string Modelo { get; set; } = "";
}

public sealed class PecasPc
{
    public Peca Processador { get; set; } = new();
    public Peca PlacaDeVideo { get; set; } = new();
    public Peca PlacaMae { get; set; } = new();
    public Peca Bios { get; set; } = new();
    public string DriverDeVideo { get; set; } = "";
    public int MemoriaDeVideoMb { get; set; }

    // Quem chama decide onde registrar: a biblioteca não tem registro próprio.
    [JsonIgnore] public List<(string Peca, Exception Erro)> Falhas { get; } = new();

    // Cada peça à parte: a falha de uma não apaga as outras.
    public static PecasPc Identificar()
    {
        var p = new PecasPc();
        void Ler(string peca, Action ler)
        {
            try { ler(); }
            catch (Exception e) { p.Falhas.Add((peca, e)); }
        }
        Ler("processador", () =>
        {
            using var cpu = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            p.Processador = Nova(cpu?.GetValue("VendorIdentifier") as string, cpu?.GetValue("ProcessorNameString") as string);
        });
        Ler("placa-mãe e BIOS", () =>
        {
            using var bios = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            var modelo = bios?.GetValue("BaseBoardProduct") as string ?? "";
            int parenteses = modelo.IndexOf('(');
            p.PlacaMae = Nova(bios?.GetValue("BaseBoardManufacturer") as string, parenteses > 0 ? modelo[..parenteses] : modelo);
            p.Bios = Nova(bios?.GetValue("BIOSVendor") as string, bios?.GetValue("BIOSVersion") as string);
        });
        Ler("placa de vídeo", () => PlacaDeVideoPrincipal(p));
        return p;
    }

    public bool MesmaPlacaDeVideo(PecasPc outra) =>
        PlacaDeVideo.Modelo == outra.PlacaDeVideo.Modelo && DriverDeVideo == outra.DriverDeVideo && MemoriaDeVideoMb == outra.MemoriaDeVideoMb;

    public override string ToString() =>
        $"processador {Processador.Fabricante} \"{Processador.Modelo}\"; placa-mãe {PlacaMae.Fabricante} \"{PlacaMae.Modelo}\"; BIOS {Bios.Fabricante} \"{Bios.Modelo}\"; "
        + $"placa de vídeo {PlacaDeVideo.Fabricante} \"{PlacaDeVideo.Modelo}\", driver {DriverDeVideo}, {MemoriaDeVideoMb} MB";

    static Peca Nova(string? fabricante, string? modelo) => new() { Fabricante = Fabricantes.De(fabricante ?? ""), Modelo = (modelo ?? "").Trim() };

    // Com mais de uma (a do processador e a dedicada), vale a de mais memória.
    static void PlacaDeVideoPrincipal(PecasPc p)
    {
        using var classe = Registry.LocalMachine.OpenSubKey(AdaptadoresVideo.ChaveClasse);
        var presentes = AdaptadoresVideo.Presentes();
        long maior = -1;
        foreach (var nome in classe?.GetSubKeyNames() ?? Array.Empty<string>())
        {
            if (!int.TryParse(nome, out _) || presentes?.Contains(nome) == false) continue;
            using var k = classe!.OpenSubKey(nome);
            var peca = Nova(k?.GetValue("ProviderName") as string, k?.GetValue("DriverDesc") as string);
            if (peca.Fabricante == Fabricante.Desconhecido) continue;
            long memoria = (k?.GetValue("HardwareInformation.qwMemorySize") ?? k?.GetValue("HardwareInformation.MemorySize")) switch
            {
                long q => q,
                int d => (uint)d,
                byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
                _ => 0,
            };
            if (memoria <= maior) continue;
            maior = memoria;
            p.PlacaDeVideo = peca;
            p.DriverDeVideo = k?.GetValue("DriverVersion") as string ?? "";
            p.MemoriaDeVideoMb = (int)(memoria / (1024 * 1024));
        }
    }
}

public static class Fabricantes
{
    static readonly (Regex Trecho, Fabricante Fabricante)[] Trechos =
    {
        (Palavra("AuthenticAMD|AMD|Advanced Micro Devices"), Fabricante.Amd),
        (Palavra("GenuineIntel|Intel"), Fabricante.Intel),
        (Palavra("NVIDIA"), Fabricante.Nvidia),
        (Palavra("Micro-Star|MSI"), Fabricante.Msi),
        (Palavra("ASUSTeK|ASUS"), Fabricante.Asus),
        (Palavra("Gigabyte"), Fabricante.Gigabyte),
        (Palavra("ASRock"), Fabricante.AsRock),
        (Palavra("American Megatrends"), Fabricante.Ami),
        (Palavra("Insyde"), Fabricante.Insyde),
        (Palavra("Phoenix"), Fabricante.Phoenix),
    };

    static Regex Palavra(string nomes) => new($@"\b({nomes})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static Fabricante De(string texto) => Trechos.FirstOrDefault(t => t.Trecho.IsMatch(texto)).Fabricante;
}
