using System.Text;
using System.Text.Json;

namespace SetupHub.Nucleo;

// Ficha que o monitor envia pelo cabo (padrão VESA EDID, com as extensões CTA-861).
public static class Edid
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
                case 0xFD:
                    w.WriteString("faixaVerticalHz", $"{e[d + 5] + ((e[d + 4] & 1) != 0 ? 255 : 0)} a {e[d + 6] + ((e[d + 4] & 2) != 0 ? 255 : 0)}");
                    w.WriteString("faixaHorizontalKhz", $"{e[d + 7]} a {e[d + 8]}");
                    break;
            }
        }
        if (FreeSync(e) is { } amd) w.WriteString("freeSync", amd);
        if (HdmiVrr(e) is { } vrr) w.WriteString("hdmiVrr", vrr.Length > 0 ? vrr : "não informado pelo monitor");
        if (Blocos(e).Any(b => b.Tag == 7 && b.Tamanho >= 1 && e[b.Inicio + 1] == 6)) w.WriteBoolean("hdr", true);
        w.WriteString("edidSemSerie", Convert.ToHexString(SemSerie(e)));
    }

    public static bool InformaSincroniaVariavel(byte[] e) => e.Length >= 128 && (FreeSync(e) is not null || HdmiVrr(e) is { Length: > 0 });

    // Bloco da AMD: a faixa do FreeSync vem nos bytes 6 e 7 a partir do cabeçalho.
    static string? FreeSync(byte[] e) =>
        DoFabricante(e, 0x00001A) is not { } b ? null : b.Tamanho >= 7 ? $"de {e[b.Inicio + 6]} a {e[b.Inicio + 7]} Hz" : "informado, sem faixa";

    // Bloco do HDMI Forum: a faixa de taxa variável (VRR) vem nos bytes 9 e 10; máximo zero é monitor sem ela.
    static string? HdmiVrr(byte[] e)
    {
        if (DoFabricante(e, 0xC45DD8) is not { } b) return null;
        int maximo = b.Tamanho >= 10 ? (e[b.Inicio + 9] & 0xC0) << 2 | e[b.Inicio + 10] : 0;
        return maximo > 0 ? $"de {e[b.Inicio + 9] & 63} a {maximo} Hz" : "";
    }

    static (int Inicio, int Tag, int Tamanho)? DoFabricante(byte[] e, int oui)
    {
        foreach (var b in Blocos(e))
            if (b.Tag == 3 && b.Tamanho >= 3 && (e[b.Inicio + 1] | e[b.Inicio + 2] << 8 | e[b.Inicio + 3] << 16) == oui) return b;
        return null;
    }

    static IEnumerable<(int Inicio, int Tag, int Tamanho)> Blocos(byte[] e)
    {
        int extensoes = Math.Min(e[126], (e.Length - 128) / 128);
        for (int b = 128; b <= extensoes * 128; b += 128)
        {
            if (e[b] != 0x02) continue;
            int fim = b + Math.Min((int)e[b + 2], 127);
            for (int i = b + 4; i < fim;)
            {
                int n = e[i] & 31;
                if (i + n >= e.Length) break;
                yield return (i, e[i] >> 5, n);
                i += n + 1;
            }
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
