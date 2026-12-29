namespace SetupHub.Nucleo;

public sealed class LimitesTela
{
    const int LarguraMinima = 320, AlturaMinima = 200;

    public List<ResolucaoPropria> Modos { get; set; } = new();
    public int HzMinimo { get; set; }
    public int HzMaximo { get; set; }
    public int LinhaMaximaKhz { get; set; }
    public int RelogioMaximoMhz { get; set; }

    public static LimitesTela De(IEnumerable<ResolucaoPropria> modosDoWindows, IReadOnlyCollection<ResolucaoPropria> criadas, FaixaDoMonitor? faixa, (int Largura, int Altura)? teto)
    {
        var modos = modosDoWindows
            .Where(m => !criadas.Any(c => c.Largura == m.Largura && c.Altura == m.Altura && Math.Abs(c.Hz - m.Hz) <= 1))
            .Where(m => teto is not { } t || m.Largura <= t.Largura && m.Altura <= t.Altura)
            .Select(m => new ResolucaoPropria { Largura = m.Largura, Altura = m.Altura, Hz = Nominal(m.Hz) })
            .DistinctBy(m => (m.Largura, m.Altura, m.Hz)).ToList();
        static bool Cobre(ResolucaoPropria maior, ResolucaoPropria m) => maior != m && maior.Largura >= m.Largura && maior.Altura >= m.Altura && maior.Hz >= m.Hz;
        int menorListada = modos.Count > 0 ? modos.Min(m => m.Hz) : 0;
        return new LimitesTela
        {
            Modos = modos.Where(m => !modos.Any(x => Cobre(x, m))).OrderByDescending(m => (long)m.Largura * m.Altura).ToList(),
            HzMinimo = faixa is { HzMinimo: > 0 } f ? Math.Min(f.HzMinimo, menorListada) : menorListada,
            HzMaximo = faixa?.HzMaximo ?? 0, LinhaMaximaKhz = faixa?.LinhaMaximaKhz ?? 0, RelogioMaximoMhz = faixa?.RelogioMaximoMhz ?? 0,
        };
    }

    // O Windows corta a fração: 59,94 aparece como 59 e 143,98 como 143.
    static int Nominal(int hz)
    {
        static bool Usual(int x) => x % 5 == 0 || x % 12 == 0;
        return !Usual(hz) && Usual(hz + 1) ? hz + 1 : hz;
    }

    public ResolucaoPropria? Maior => Modos.FirstOrDefault();

    public int TaxaMaxima(int largura, int altura)
    {
        int listada = Modos.Where(m => m.Largura >= largura && m.Altura >= altura).Select(m => m.Hz).DefaultIfEmpty(0).Max();
        if (listada == 0 || LinhaMaximaKhz == 0 || RelogioMaximoMhz == 0) return listada;
        for (int hz = HzMaximo; hz > listada; hz--)
        {
            var t = Temporizacao.Calcular(largura, altura, hz);
            if (t.RelogioKhz <= RelogioMaximoMhz * 1000 && t.RelogioKhz <= (long)LinhaMaximaKhz * t.TotalH) return hz;
        }
        return listada;
    }

    public string? Recusa(int largura, int altura, int hz)
    {
        if (Maior is not { } maior) return "não foi possível ler os limites deste monitor";
        if (largura < LarguraMinima || altura < AlturaMinima) return $"{largura} × {altura}: o mínimo é {LarguraMinima} × {AlturaMinima}";
        int maxima = TaxaMaxima(largura, altura);
        return maxima == 0 ? $"{largura} × {altura}: este monitor aceita até {maior.Largura} × {maior.Altura}"
            : hz > maxima ? $"{hz} Hz: este monitor aceita até {maxima} Hz em {largura} × {altura}"
            : hz < HzMinimo ? $"{hz} Hz: este monitor aceita a partir de {HzMinimo} Hz"
            : null;
    }
}

public sealed record FaixaDoMonitor(int HzMinimo, int HzMaximo, int LinhaMinimaKhz, int LinhaMaximaKhz, int RelogioMaximoMhz);
