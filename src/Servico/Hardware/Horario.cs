using System.Globalization;

namespace SetupHub.Servico.Hardware;

static class Horario
{
    public static bool Dentro(string inicio, string fim, DateTime agora)
    {
        if (!TimeSpan.TryParseExact(inicio, @"hh\:mm", CultureInfo.InvariantCulture, out var a) || !TimeSpan.TryParseExact(fim, @"hh\:mm", CultureInfo.InvariantCulture, out var b)) return false;
        var t = agora.TimeOfDay;
        return a <= b ? t >= a && t < b : t >= a || t < b;
    }
}
