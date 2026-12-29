using System.Globalization;
using System.Text.RegularExpressions;

namespace SetupHub.Nucleo;

// O perfil escolhido na BIOS pode não estar valendo: quando a memória não sobe na velocidade dele, a placa-mãe liga na básica e mantém a escolha.
public static partial class PerfilMemoria
{
    [GeneratedRegex(@"\b(EXPO|XMP|Extended Memory Profile)\b", RegexOptions.IgnoreCase)] private static partial Regex Perfil();
    // "Memory Target Speed", do menu da AMD, vem em MHz: metade do número em MT/s.
    [GeneratedRegex(@"\b(DRAM|Memory)\b(?! Target).*\b(Frequency|Speed)\b", RegexOptions.IgnoreCase)] private static partial Regex Velocidade();
    [GeneratedRegex(@"\d{4,5}")] private static partial Regex Numero();

    public static int? Atual(InfoSistema s) => Mts(s.MemoriaPerfil);

    // Nulo sem perfil ligado ou quando a BIOS não informa a velocidade escolhida: não há como saber se ele vale.
    public static (string nome, int mts)? Escolhido(InfoSistema s)
    {
        var ligado = s.OpcoesBios.FirstOrDefault(o => Perfil().IsMatch(o.Nome) && o.Valor.Length > 0
            && !o.Valor.StartsWith("Disable", StringComparison.OrdinalIgnoreCase) && !o.Valor.Equals("Auto", StringComparison.OrdinalIgnoreCase));
        if (ligado is null) return null;
        var mts = s.OpcoesBios.Where(o => Velocidade().IsMatch(o.Nome)).Select(o => Mts(o.Valor)).Max();
        return mts is int v ? (ligado.Nome.Contains("EXPO", StringComparison.OrdinalIgnoreCase) ? "EXPO" : "XMP", v) : null;
    }

    // A velocidade medida oscila alguns MT/s em volta da nominal.
    public static bool Valendo(InfoSistema s) => Escolhido(s) is { } p && Atual(s) >= p.mts * 0.98;

    static int? Mts(string texto) => Numero().Match(texto) is { Success: true } m ? int.Parse(m.Value, CultureInfo.InvariantCulture) : null;
}
