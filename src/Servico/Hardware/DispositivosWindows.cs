using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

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

// Ficha que o monitor envia pelo cabo (padrão VESA EDID, com as extensões CTA-861).
static class Edid
{
    public static void Escrever(Utf8JsonWriter w, byte[] e)
    {
        int fab = e[8] << 8 | e[9];
        w.WriteString("fabricante", new string(new[] { (char)('A' - 1 + (fab >> 10 & 31)), (char)('A' - 1 + (fab >> 5 & 31)), (char)('A' - 1 + (fab & 31)) }));
        w.WriteString("produto", $"{e[11]:X2}{e[10]:X2}");
        w.WriteNumber("ano", 1990 + e[17]);
        w.WriteString("versaoEdid", $"{e[18]}.{e[19]}");
        for (int d = 54; d <= 108; d += 18)
        {
            if (e[d] != 0 || e[d + 1] != 0) continue;
            switch (e[d + 3])
            {
                case 0xFC: w.WriteString("modelo", Ascii(e, d + 5)); break;
                // Taxas aceitas pelo monitor; com faixa larga, costuma indicar sincronia variável.
                case 0xFD:
                    w.WriteString("faixaVerticalHz", $"{e[d + 5] + ((e[d + 4] & 1) != 0 ? 255 : 0)} a {e[d + 6] + ((e[d + 4] & 2) != 0 ? 255 : 0)}");
                    w.WriteString("faixaHorizontalKhz", $"{e[d + 7]} a {e[d + 8]}");
                    break;
            }
        }
        int extensoes = Math.Min(e[126], (e.Length - 128) / 128);
        for (int x = 1; x <= extensoes; x++) Extensao(w, e, x * 128);
        w.WriteString("edidSemSerie", Convert.ToHexString(SemSerie(e)));
    }

    static void Extensao(Utf8JsonWriter w, byte[] e, int b)
    {
        if (e[b] != 0x02) return;
        int fim = b + Math.Min((int)e[b + 2], 127);
        for (int i = b + 4; i < fim;)
        {
            int tag = e[i] >> 5, n = e[i] & 31;
            if (i + n >= e.Length) break;
            if (tag == 3 && n >= 3)
            {
                int oui = e[i + 1] | e[i + 2] << 8 | e[i + 3] << 16;
                switch (oui)
                {
                    // Bloco da AMD: a faixa do FreeSync vem nos bytes 6 e 7 a partir do cabeçalho.
                    case 0x00001A: w.WriteString("freeSync", n >= 7 ? $"de {e[i + 6]} a {e[i + 7]} Hz" : "informado, sem faixa"); break;
                    // Bloco do HDMI Forum: a faixa de taxa variável (VRR) vem nos bytes 9 e 10; máximo zero é monitor sem ela.
                    case 0xC45DD8:
                        int minimo = n >= 10 ? e[i + 9] & 63 : 0, maximo = n >= 10 ? (e[i + 9] & 0xC0) << 2 | e[i + 10] : 0;
                        w.WriteString("hdmiVrr", maximo > 0 ? $"de {minimo} a {maximo} Hz" : "não informado pelo monitor");
                        break;
                }
            }
            if (tag == 7 && n >= 1 && e[i + 1] == 6) w.WriteBoolean("hdr", true);
            i += n + 1;
        }
    }

    // Número de série zerado na cópia: no bloco principal (bytes 12 a 15) e no texto de série (descritor FF).
    static byte[] SemSerie(byte[] e)
    {
        var c = (byte[])e.Clone();
        for (int i = 12; i < 16; i++) c[i] = 0;
        for (int d = 54; d <= 108; d += 18)
            if (c[d] == 0 && c[d + 1] == 0 && c[d + 3] == 0xFF)
                for (int i = d + 5; i < d + 18; i++) c[i] = 0;
        return c;
    }

    static string Ascii(byte[] e, int inicio) => Encoding.ASCII.GetString(e, inicio, 13).Split('\n')[0].Trim();
}
