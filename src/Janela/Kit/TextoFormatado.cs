using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace SetupHub.Janela.Kit;

// Marcação das notas de release do GitHub: títulos (#), listas (- * 1.), citação (>), divisória (---), **negrito**, *itálico*, `código` e [texto](link).
static partial class TextoFormatado
{
    public static StackPanel Montar(string texto)
    {
        var P = K.P;
        var corpo = new StackPanel();
        var paragrafo = new List<string>();
        void Fechar()
        {
            if (paragrafo.Count == 0) return;
            corpo.Children.Add(Bloco(string.Join(" ", paragrafo), 14, P.Secundario, FontWeights.Normal, new Thickness(0, P.E(4), 0, P.E(8))));
            paragrafo.Clear();
        }
        foreach (var bruta in texto.Replace("\r\n", "\n").Split('\n'))
        {
            var linha = bruta.TrimEnd();
            var limpa = linha.TrimStart();
            if (limpa.Length == 0) { Fechar(); continue; }
            if (Titulo().Match(limpa) is { Success: true } t)
            {
                Fechar();
                int nivel = t.Groups[1].Length;
                double tamanho = nivel switch { 1 => 19, 2 => 16.5, _ => 14.5 };
                corpo.Children.Add(Bloco(t.Groups[2].Value, tamanho, P.Texto, FontWeights.SemiBold, new Thickness(0, P.E(corpo.Children.Count == 0 ? 0 : 14), 0, P.E(6))));
                continue;
            }
            if (Divisoria().IsMatch(limpa))
            {
                Fechar();
                corpo.Children.Add(new Border { Height = 1, Background = P.Linha, Margin = new Thickness(0, P.E(10), 0, P.E(10)) });
                continue;
            }
            if (Item().Match(linha) is { Success: true } i)
            {
                Fechar();
                int recuo = i.Groups[1].Value.Replace("\t", "  ").Length / 2;
                var marca = char.IsDigit(i.Groups[2].Value[0]) ? i.Groups[2].Value : "•";
                corpo.Children.Add(ItemLista(marca, i.Groups[3].Value, recuo));
                continue;
            }
            if (limpa.StartsWith('>'))
            {
                Fechar();
                var citacao = Bloco(limpa.TrimStart('>', ' '), 13.5, P.Apagado, FontWeights.Normal, new Thickness(0));
                corpo.Children.Add(new Border
                {
                    BorderBrush = P.BordaForte, BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(12, 2, 0, 2),
                    Margin = new Thickness(0, P.E(4), 0, P.E(8)), Child = citacao,
                });
                continue;
            }
            paragrafo.Add(limpa);
        }
        Fechar();
        return corpo;
    }

    static UIElement ItemLista(string marca, string texto, int recuo)
    {
        var P = K.P;
        var g = new Grid { Margin = new Thickness(recuo * 18, P.E(2), 0, P.E(4)) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var m = K.T(marca, 14, P.Apagado);
        m.VerticalAlignment = VerticalAlignment.Top;
        g.Children.Add(m);
        var t = Bloco(texto, 14, P.Secundario, FontWeights.Normal, new Thickness(0));
        Grid.SetColumn(t, 1);
        g.Children.Add(t);
        return g;
    }

    static TextBlock Bloco(string texto, double tamanho, Brush cor, FontWeight peso, Thickness margem)
    {
        var t = new TextBlock
        {
            FontSize = K.P.F(tamanho), Foreground = cor, FontWeight = peso, FontFamily = K.P.Corpo, TextWrapping = TextWrapping.Wrap,
            LineHeight = K.P.F(tamanho * 1.45), Margin = margem,
        };
        int fim = 0;
        foreach (Match m in Trecho().Matches(texto))
        {
            if (m.Index > fim) t.Inlines.Add(new Run(texto[fim..m.Index]));
            if (m.Groups["negrito"].Success) t.Inlines.Add(new Run(m.Groups["negrito"].Value) { FontWeight = FontWeights.SemiBold, Foreground = K.P.Texto });
            else if (m.Groups["codigo"].Success) t.Inlines.Add(new Run(m.Groups["codigo"].Value) { FontFamily = new FontFamily("Consolas"), Background = K.P.Poco });
            else if (m.Groups["link"].Success) t.Inlines.Add(new Run(m.Groups["link"].Value) { Foreground = K.P.Texto, TextDecorations = TextDecorations.Underline });
            else t.Inlines.Add(new Run(m.Groups["italico"].Value) { FontStyle = FontStyles.Italic });
            fim = m.Index + m.Length;
        }
        if (fim < texto.Length) t.Inlines.Add(new Run(texto[fim..]));
        return t;
    }

    [GeneratedRegex(@"^(#{1,6})\s+(.+?)\s*#*$")] private static partial Regex Titulo();
    [GeneratedRegex(@"^(-{3,}|\*{3,}|_{3,})$")] private static partial Regex Divisoria();
    [GeneratedRegex(@"^(\s*)([-*+]|\d+[.)])\s+(.+)$")] private static partial Regex Item();
    [GeneratedRegex(@"\*\*(?<negrito>.+?)\*\*|__(?<negrito>.+?)__|`(?<codigo>[^`]+)`|\[(?<link>[^\]]+)\]\([^)]+\)|\*(?<italico>[^*\s][^*]*)\*|(?<![\w])_(?<italico>[^_]+)_(?![\w])")] private static partial Regex Trecho();
}
