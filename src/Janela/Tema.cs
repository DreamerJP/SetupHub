using System.Windows;
using System.Windows.Media;
using SetupHub.Nucleo;
using Microsoft.Win32;

namespace SetupHub.Janela;

sealed class Paleta
{
    public bool Claro { get; private init; }
    public SolidColorBrush Fundo = null!, Menu = null!, Sup = null!, Sup2 = null!, Poco = null!, Linha = null!, Borda = null!;
    public SolidColorBrush Texto = null!, Secundario = null!, Apagado = null!, Inverso = null!;
    public SolidColorBrush Cpu = null!, Gpu = null!, Morno = null!, Quente = null!;
    public readonly FontFamily Corpo = Fonte("Saira Semi Condensed"), Numero = Fonte("Saira Extra Condensed");
    public double Escala { get; private init; } = 1;
    public double Espaco { get; private init; } = 1;
    public const double RaioCartao = 10, Raio = 7, Vao = 16;

    // Acima de 1 as larguras fixas acompanham o texto; abaixo, encolher só apertaria os controles.
    double EscalaLargura => Math.Max(1, Escala);
    public double F(double tamanho) => tamanho * Escala;
    public double E(double altura) => altura * Espaco * Math.Max(1, 0.4 + 0.6 * Escala);
    public double L(double largura) => Math.Round(largura * EscalaLargura);
    public double Curto => L(92);
    public double Medio => L(176);
    public double Longo => L(232);

    static FontFamily Fonte(string familia) => new(new Uri($"pack://application:,,,/{typeof(Paleta).Assembly.GetName().Name};component/"), "./Fontes/#" + familia);

    public static SolidColorBrush Cor(string hex) => Pincel((Color)ColorConverter.ConvertFromString(hex));

    static SolidColorBrush Pincel(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public static bool WindowsClaro()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 1;
        }
        catch { return false; }
    }

    public static Paleta De(ConfigAparencia a)
    {
        bool claro = a.Tema == "claro" || a.Tema == "windows" && WindowsClaro();
        var p = new Paleta { Claro = claro, Escala = a.TamanhoTexto / 100.0, Espaco = a.Densidade == "confortavel" ? 1.18 : 1 };
        if (claro)
        {
            p.Fundo = Cor("#EEF1F4"); p.Menu = Cor("#E4E9EE"); p.Sup = Cor("#FFFFFF"); p.Sup2 = Cor("#E2E8EE"); p.Poco = Cor("#F1F4F7");
            p.Linha = Cor("#E1E7EC"); p.Borda = Cor("#B6C1CC"); p.Texto = Cor("#141A20"); p.Secundario = Cor("#3B4652"); p.Apagado = Cor("#566270");
            p.Morno = Cor("#96610A"); p.Quente = Cor("#B83A17"); p.Inverso = p.Sup;
        }
        else
        {
            p.Fundo = Cor("#0F1317"); p.Menu = Cor("#0B0F13"); p.Sup = Cor("#171D24"); p.Sup2 = Cor("#212A34"); p.Poco = Cor("#0C1014");
            p.Linha = Cor("#232C36"); p.Borda = Cor("#35414E"); p.Texto = Cor("#EEF1F5"); p.Secundario = Cor("#B9C2CD"); p.Apagado = Cor("#98A3B0");
            p.Morno = Cor("#F2B045"); p.Quente = Cor("#F2643D"); p.Inverso = p.Fundo;
        }
        p.Cpu = CorDaPeca(a.CorProcessador, new ConfigAparencia().CorProcessador, claro);
        p.Gpu = CorDaPeca(a.CorPlacaDeVideo, new ConfigAparencia().CorPlacaDeVideo, claro);
        return p;
    }

    static SolidColorBrush CorDaPeca(string escolhida, string padrao, bool claro)
    {
        var c = Cor(Validacao.CorValida(escolhida) ? escolhida : padrao).Color;
        // 4,5 para 1 sobre branco: a menor diferença com que linha e número continuam legíveis.
        while (claro && 1.05 / (Luminancia(c) + 0.05) < 4.5) c = Color.FromRgb((byte)(c.R * 0.95), (byte)(c.G * 0.95), (byte)(c.B * 0.95));
        return Pincel(c);
    }

    static double Luminancia(Color c)
    {
        static double Canal(byte v) => v / 255.0 is var x && x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        return 0.2126 * Canal(c.R) + 0.7152 * Canal(c.G) + 0.0722 * Canal(c.B);
    }

    public static (double morno, double quente) LimitesCpu(Config? c) { var q = Padroes.Alerta(c, "cpu.temp", Padroes.AlertaCpu); return (q - 15, q); }
    public static (double morno, double quente) LimitesGpu(Config? c) { var q = Padroes.Alerta(c, "gpu.quente", Padroes.AlertaGpu); return (q - 15, q); }

    public Brush CalorCpu(double? t, Config? c) => Calor(t, LimitesCpu(c), Cpu);
    public Brush CalorGpu(double? t, Config? c) => Calor(t, LimitesGpu(c), Gpu);
    Brush Calor(double? t, (double morno, double quente) l, Brush normal) => t is not double v ? normal : v >= l.quente ? Quente : v >= l.morno ? Morno : normal;
}
