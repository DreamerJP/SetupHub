using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace SetupHub.Janela.Kit;

static class Dialogo
{
    public static Grid Montar(string titulo, UIElement subtitulo, UIElement corpo, UIElement rodape, double largura)
    {
        var P = K.P;
        var rolagem = new ScrollViewer { Content = corpo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, -10, 0), Padding = new Thickness(0, 0, 10, 0) };
        var grade = new Grid();
        foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) grade.RowDefinitions.Add(new RowDefinition { Height = h });
        var meio = new Border { Child = rolagem, BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 1), Margin = new Thickness(0, 0, 0, 14), Padding = new Thickness(0, 12, 0, 12) };
        meio.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = corpo });
        Grid.SetRow(meio, 1); Grid.SetRow(rodape, 2);
        var topo = K.Col(2, K.T(titulo, 22, P.Texto, FontWeights.SemiBold), subtitulo);
        topo.Margin = new Thickness(0, 0, 0, 14);
        grade.Children.Add(topo);
        grade.Children.Add(meio);
        grade.Children.Add(rodape);
        var moldura = new Border
        {
            Background = P.Sup, BorderBrush = P.Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Paleta.RaioCartao),
            Padding = new Thickness(24, 20, 24, 18), MaxWidth = largura, Margin = new Thickness(24), VerticalAlignment = VerticalAlignment.Center, Child = grade,
        };
        var raiz = new Grid { Background = new SolidColorBrush(Color.FromArgb(0xB4, 0, 0, 0)), Children = { moldura } };
        raiz.SizeChanged += (_, e) => moldura.MaxHeight = Math.Max(300, e.NewSize.Height - 96);
        return raiz;
    }
}
