using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace SetupHub.Janela.Kit;

// Montado em código, sem XAML, para abrir rápido.
static class K
{
    public static Paleta P = null!;
    public static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    // A entrelinha que a Saira traz (1,57) foi feita para texto corrido e afasta demais as linhas de uma tela de controles.
    const double Entrelinha = 1.3;

    public static TextBlock T(string texto, double tamanho = 15, Brush? cor = null, FontWeight? peso = null, FontFamily? fonte = null)
        => new()
        {
            Text = texto, FontSize = P.F(tamanho), Foreground = cor ?? P.Texto, FontWeight = peso ?? FontWeights.Normal,
            FontFamily = fonte ?? P.Corpo, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
            LineHeight = P.F(tamanho) * Entrelinha, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };

    public static TextBlock Titulo(string texto) => T(texto, 16, P.Texto, FontWeights.SemiBold);
    public static TextBlock Num(string texto, double tamanho, Brush? cor = null) => T(texto, tamanho, cor, FontWeights.SemiBold, P.Numero);
    public static TextBlock Nota(string texto, double tamanho = 13, Brush? cor = null)
    {
        var t = T(texto, tamanho, cor ?? P.Apagado);
        t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None;
        return t;
    }

    public static TextBlock NumUn(out Run valor, out Run unidade, double tamanho, double tamanhoUnidade = 14)
    {
        var t = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            LineHeight = P.F(tamanho) * Entrelinha, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };
        valor = new Run("–") { FontFamily = P.Numero, FontWeight = FontWeights.SemiBold, FontSize = P.F(tamanho), Foreground = P.Texto };
        unidade = new Run { FontFamily = P.Corpo, FontSize = P.F(tamanhoUnidade), Foreground = P.Apagado };
        t.Inlines.Add(valor);
        t.Inlines.Add(unidade);
        return t;
    }

    public static string N(double? v, int casas = 0) => v is double d && double.IsFinite(d) ? d.ToString("N" + casas, Br) : "–";

    static StackPanel Pilha(Orientation sentido, double vao, UIElement?[] filhos)
    {
        var s = new StackPanel { Orientation = sentido };
        foreach (var f in filhos)
        {
            if (f is null) continue;
            if (s.Children.Count > 0 && f is FrameworkElement e)
                e.Margin = sentido == Orientation.Vertical
                    ? new Thickness(e.Margin.Left, e.Margin.Top + vao, e.Margin.Right, e.Margin.Bottom)
                    : new Thickness(e.Margin.Left + vao, e.Margin.Top, e.Margin.Right, e.Margin.Bottom);
            s.Children.Add(f);
        }
        return s;
    }

    public static StackPanel Col(double vao, params UIElement?[] filhos) => Pilha(Orientation.Vertical, vao, filhos);
    public static StackPanel Lin(double vao, params UIElement?[] filhos) => Pilha(Orientation.Horizontal, vao, filhos);

    // Grade com colunas: "*" divide o resto, número fixa a largura, "auto" ajusta ao conteúdo.
    public static Grid Grade(string colunas, double vao, params UIElement?[] filhos)
    {
        var g = new Grid();
        var cs = colunas.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int passo = vao > 0 ? 2 : 1;
        for (int i = 0; i < cs.Length; i++)
        {
            if (i > 0 && vao > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(vao) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = Largura(cs[i]) });
        }
        for (int i = 0; i < filhos.Length; i++)
        {
            if (filhos[i] is not { } f) continue;
            Grid.SetColumn(f, i * passo);
            g.Children.Add(f);
        }
        return g;
    }

    static GridLength Largura(string s) => s switch
    {
        "*" => new GridLength(1, GridUnitType.Star),
        "auto" => GridLength.Auto,
        _ when s.EndsWith('*') => new GridLength(double.Parse(s.TrimEnd('*'), CultureInfo.InvariantCulture), GridUnitType.Star),
        _ => new GridLength(double.Parse(s, CultureInfo.InvariantCulture)),
    };

    // Escalado para o tamanho pedido a partir de um desenho feito numa caixa de 24.
    public static Viewbox Icone(string dados, double tamanho, Brush cor, double traco = 1.7)
    {
        var path = new Path { Data = Geometry.Parse(dados), Stroke = cor, StrokeThickness = traco, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        return new Viewbox { Width = tamanho, Height = tamanho, VerticalAlignment = VerticalAlignment.Center, Child = new Canvas { Width = 24, Height = 24, Children = { path } } };
    }

    const double Sombra = 12, Folga = 4;

    // O texto do elemento suspenso não herda a fonte da janela.
    public static Popup Suspenso(UIElement alvo, UIElement conteudo, Thickness? recuo = null)
    {
        var caixa = new Border
        {
            Background = P.Sup2, BorderBrush = P.Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = recuo ?? new Thickness(6),
            Margin = new Thickness(Sombra, Folga, Sombra, Sombra + Folga), Child = conteudo,
            Effect = new DropShadowEffect { BlurRadius = Sombra, ShadowDepth = 3, Direction = 270, Opacity = P.Claro ? 0.2 : 0.45, Color = Colors.Black },
        };
        TextElement.SetFontFamily(caixa, P.Corpo);
        TextElement.SetFontSize(caixa, P.F(15));
        TextElement.SetForeground(caixa, P.Texto);
        return new Popup { PlacementTarget = alvo, Placement = PlacementMode.Bottom, HorizontalOffset = -Sombra, StaysOpen = false, AllowsTransparency = true, Child = caixa };
    }

    public static T Acima<T>(DependencyObject e) where T : DependencyObject
    {
        while (e is not T) e = VisualTreeHelper.GetParent(e);
        return (T)e;
    }

    public static Popup SuspensoNaLinha(FrameworkElement linha, UIElement conteudo, Thickness recuo)
    {
        var p = Suspenso(linha, conteudo, recuo);
        p.HorizontalOffset = 0;
        var caixa = (FrameworkElement)p.Child;
        if (linha.ActualWidth > 0) caixa.Width = linha.ActualWidth;
        linha.SizeChanged += (_, e) => caixa.Width = e.NewSize.Width;
        p.Placement = PlacementMode.Custom;
        // Os tamanhos chegam em pixels da tela e o ponto devolvido é lido em unidades da janela.
        p.CustomPopupPlacementCallback = (tamanho, alvo, _) =>
        {
            double escala = VisualTreeHelper.GetDpi(linha).DpiScaleY, altura = tamanho.Height / escala, fim = alvo.Height / escala;
            var abaixo = new CustomPopupPlacement(new Point(-Sombra, fim - Folga), PopupPrimaryAxis.Horizontal);
            var acima = new CustomPopupPlacement(new Point(-Sombra, -altura - Folga), PopupPrimaryAxis.Horizontal);
            var cartao = Acima<Cartao>(linha);
            double topo = linha.TranslatePoint(default, cartao).Y;
            return topo + fim + altura > cartao.ActualHeight && topo >= altura ? new[] { acima, abaixo } : new[] { abaixo, acima };
        };
        return p;
    }

    public static void Visivel(this UIElement e, bool sim) => e.Visibility = sim ? Visibility.Visible : Visibility.Collapsed;
}
