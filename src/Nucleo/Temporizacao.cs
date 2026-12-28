namespace SetupHub.Nucleo;

public sealed record Tempos(int RelogioKhz, int TotalH, int TotalV, int FrenteH, int FrenteV, int PulsoH, int PulsoV);

// CVT com intervalo reduzido, da VESA: o driver da AMD recusa o pedido que traz só a resolução e o nome do padrão.
public static class Temporizacao
{
    const int IntervaloH = 160, FrenteH = 48, PulsoH = 32, FrenteV = 3, CostasV = 6, PassoDoRelogioKhz = 250;
    const double IntervaloMinimoUs = 460;

    public static Tempos Calcular(int largura, int altura, int hz)
    {
        int pulsoV = Pulso(largura, altura);
        double linhaUs = (1e6 / hz - IntervaloMinimoUs) / altura;
        int intervaloV = Math.Max((int)Math.Floor(IntervaloMinimoUs / linhaUs) + 1, FrenteV + pulsoV + CostasV);
        int totalH = largura + IntervaloH, totalV = altura + intervaloV;
        int relogio = (int)((long)totalH * totalV * hz / 1000 / PassoDoRelogioKhz * PassoDoRelogioKhz);
        return new Tempos(relogio, totalH, totalV, FrenteH, FrenteV, PulsoH, pulsoV);
    }

    // Na norma, a duração do pulso vertical identifica a proporção da tela.
    static int Pulso(int l, int a) =>
        l * 3 == a * 4 ? 4 : l * 9 == a * 16 ? 5 : l * 10 == a * 16 ? 6 : l * 4 == a * 5 || l * 9 == a * 15 ? 7 : 10;

    public static string? Recusa(int largura, int altura, int hz) =>
        largura is < 320 or > 15360 ? $"largura de {largura} pixels: aceito de 320 a 15360"
        : altura is < 200 or > 8640 ? $"altura de {altura} pixels: aceito de 200 a 8640"
        : hz is < 24 or > 500 ? $"{hz} Hz: aceito de 24 a 500 Hz"
        : null;
}
