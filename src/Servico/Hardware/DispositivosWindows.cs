using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware;

// Dispositivos ligados agora, pela lista de instalação do Windows. Só leitura.
static class DispositivosWindows
{
    [StructLayout(LayoutKind.Sequential)]
    struct InfoDispositivo { public int Tamanho; public Guid Classe; public uint No; public IntPtr Reservado; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevsW(IntPtr classe, string enumerador, IntPtr janela, uint opcoes);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInfo(IntPtr lista, uint indice, ref InfoDispositivo info);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceInstanceIdW(IntPtr lista, ref InfoDispositivo info, char[] id, int tamanho, out int necessario);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr lista, ref InfoDispositivo info, uint propriedade, out uint tipo, byte[] valor, int tamanho, out int necessario);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr lista);

    const uint SoPresentes = 0x2, TodasAsClasses = 0x4;
    const uint Descricao = 0x0, Fabricante = 0xB, NomeAmigavel = 0xC;

    static List<(string id, string nome, string fabricante)> Presentes(string enumerador)
    {
        var r = new List<(string, string, string)>();
        var lista = SetupDiGetClassDevsW(IntPtr.Zero, enumerador, IntPtr.Zero, SoPresentes | TodasAsClasses);
        if (lista == new IntPtr(-1)) return r;
        try
        {
            var info = new InfoDispositivo { Tamanho = Marshal.SizeOf<InfoDispositivo>() };
            for (uint i = 0; SetupDiEnumDeviceInfo(lista, i, ref info); i++)
            {
                var id = new char[512];
                if (!SetupDiGetDeviceInstanceIdW(lista, ref info, id, id.Length, out _)) continue;
                string Propriedade(uint p)
                {
                    var b = new byte[1024];
                    return SetupDiGetDeviceRegistryPropertyW(lista, ref info, p, out _, b, b.Length, out int n) && n > 2
                        ? Encoding.Unicode.GetString(b, 0, n).TrimEnd('\0') : "";
                }
                var nome = Propriedade(NomeAmigavel);
                if (nome.Length == 0) nome = Propriedade(Descricao);
                r.Add((new string(id).TrimEnd('\0'), nome, Propriedade(Fabricante)));
            }
        }
        finally { SetupDiDestroyDeviceInfoList(lista); }
        return r;
    }

    // O fim do identificador costuma ser o número de série do aparelho: fica de fora.
    static string SemSerie(string id)
    {
        var partes = id.Split('\\');
        return partes.Length > 2 ? string.Join('\\', partes[..2]) : id;
    }

    // Controladores de luz de qualquer fabricante aparecem aqui como aparelhos USB.
    public static void EscreverUsb(Utf8JsonWriter w)
    {
        w.WriteStartArray();
        foreach (var (id, nome, fabricante) in Presentes("USB").DistinctBy(d => SemSerie(d.id) + d.nome))
        {
            w.WriteStartObject();
            w.WriteString("id", SemSerie(id));
            w.WriteString("nome", nome);
            w.WriteString("fabricante", fabricante);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    public static void EscreverMonitores(Utf8JsonWriter w)
    {
        w.WriteStartArray();
        foreach (var (id, nome, _) in Presentes("DISPLAY"))
        {
            w.WriteStartObject();
            w.WriteString("id", SemSerie(id));
            w.WriteString("nome", nome);
            using var k = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{id}\Device Parameters");
            if (k?.GetValue("EDID") is byte[] edid && edid.Length >= 128) Edid.Escrever(w, edid);
            else w.WriteString("edid", "o monitor não informou");
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }
}
