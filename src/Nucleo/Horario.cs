using System.Globalization;

namespace SetupHub.Nucleo;

public static class Horario
{
    public static bool Dentro(string inicio, string fim, DateTime agora)
    {
        if (!TimeSpan.TryParseExact(inicio, @"hh\:mm", CultureInfo.InvariantCulture, out var a) || !TimeSpan.TryParseExact(fim, @"hh\:mm", CultureInfo.InvariantCulture, out var b)) return false;
        var t = agora.TimeOfDay;
        return a <= b ? t >= a && t < b : t >= a || t < b;
    }

    // "22:30-07:00", como o perfil guarda.
    public static (string Inicio, string Fim)? Partes(string? periodo) =>
        periodo?.Split('-', StringSplitOptions.TrimEntries) is { Length: 2 } p ? (p[0], p[1]) : null;
}
