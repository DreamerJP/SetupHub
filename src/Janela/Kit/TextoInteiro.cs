using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace SetupHub.Janela.Kit;

// Um único ponto para todos os textos: a medida só roda quando o mouse entra, então texto que ninguém aponta não custa nada.
// Dica posta à mão, no texto ou em quem o contém, vale mais que a frase inteira e não é trocada.
static class TextoInteiro
{
    sealed class Dica : ToolTip { }

    public static void Ligar() => EventManager.RegisterClassHandler(typeof(TextBlock), UIElement.MouseEnterEvent, new MouseEventHandler(Entrou));

    static void Entrou(object origem, MouseEventArgs e)
    {
        var t = (TextBlock)origem;
        if (t.TextTrimming == TextTrimming.None || t.ToolTip is not (null or Dica) || DicaAcima(t)) return;
        if (!Cortado(t)) { t.ToolTip = null; return; }
        if (t.ToolTip is Dica d) d.Content = t.Text;
        else t.ToolTip = new Dica { Content = t.Text };
    }

    static bool DicaAcima(DependencyObject o)
    {
        for (var p = VisualTreeHelper.GetParent(o); p is not null; p = VisualTreeHelper.GetParent(p))
            if (p is FrameworkElement { ToolTip: not null }) return true;
        return false;
    }

    static bool Cortado(TextBlock t)
    {
        if (t.Text.Length == 0) return false;
        double largura = t.ActualWidth - t.Padding.Left - t.Padding.Right;
        var medida = new FormattedText(t.Text, CultureInfo.CurrentUICulture, t.FlowDirection,
            new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(t).PixelsPerDip);
        int inicio = 0;
        foreach (var trecho in t.Inlines.OfType<Run>())
        {
            if (inicio + trecho.Text.Length > t.Text.Length) break;
            medida.SetFontFamily(trecho.FontFamily, inicio, trecho.Text.Length);
            medida.SetFontWeight(trecho.FontWeight, inicio, trecho.Text.Length);
            medida.SetFontSize(trecho.FontSize, inicio, trecho.Text.Length);
            inicio += trecho.Text.Length;
        }
        if (t.TextWrapping == TextWrapping.NoWrap) return medida.WidthIncludingTrailingWhitespace > largura + 0.5;
        medida.MaxTextWidth = Math.Max(1, largura);
        if (!double.IsNaN(t.LineHeight)) medida.LineHeight = t.LineHeight;
        return medida.Height > t.ActualHeight - t.Padding.Top - t.Padding.Bottom + 0.5;
    }
}
