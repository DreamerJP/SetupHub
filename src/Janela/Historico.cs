using SetupHub.Nucleo;

namespace SetupHub.Janela;

// Os últimos 2 minutos de cada leitura, guardados uma vez só para todas as telas: ao trocar de tela o gráfico já nasce completo.
static class Historico
{
    public const int Pontos = 120;
    static readonly Dictionary<string, List<double>> series = new();

    public static IReadOnlyList<double> De(string sensor) => series.TryGetValue(sensor, out var s) ? s : Array.Empty<double>();

    static Dictionary<string, double?> Leituras(Estado e)
    {
        var l = new Dictionary<string, double?>
        {
            ["cpu.temp"] = e.Cpu.TempMaisQuente, ["cpu.consumo"] = e.Cpu.Consumo,
            ["gpu.quente"] = e.Gpu.TempMaisQuente, ["gpu.temp"] = e.Gpu.Temp, ["gpu.consumo"] = e.Gpu.ConsumoTotal ?? e.Gpu.Consumo,
        };
        foreach (var v in e.Ventoinhas) l["fan." + v.Id] = v.Rpm;
        return l;
    }

    public static void Receber(Estado e)
    {
        foreach (var (sensor, valor) in Leituras(e))
        {
            if (!series.TryGetValue(sensor, out var s)) series[sensor] = s = new List<double>(Pontos + 1);
            s.Add(valor ?? double.NaN);
            if (s.Count > Pontos) s.RemoveAt(0);
        }
    }

    // Um segundo sem medida entre dois medidos é desencontro entre os relógios das duas pontas, não sensor calado.
    static List<double> SemFalhaIsolada(List<double> s)
    {
        for (int i = 1; i < s.Count; i++)
            if (double.IsNaN(s[i]) && (i == s.Count - 1 || !double.IsNaN(s[i + 1]))) s[i] = s[i - 1];
        return s;
    }

    // O que o serviço mediu antes de a janela existir.
    public static async Task Preencher(Estado e)
    {
        long agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        await Task.WhenAll(Leituras(e).Keys.Select(async sensor =>
        {
            var r = await App.Lig.Pedir("historico", Ligacao.Args(("sensor", sensor), ("de", agora - Pontos + 1), ("ate", agora), ("pontos", Pontos)));
            if (Json.Ler<SerieHistorico>(r.Dados) is { Valores.Length: > 0 } s) App.Interface(() => series[sensor] = SemFalhaIsolada(s.Valores.TakeLast(Pontos).ToList()));
        }));
    }
}
