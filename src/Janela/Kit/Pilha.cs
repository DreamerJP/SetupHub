using System.Windows;
using System.Windows.Controls;

namespace SetupHub.Janela.Kit;

sealed class Pilha : Panel
{
    public enum Altura { Conteudo, Cresce, Lista }

    static readonly DependencyProperty AlturaProperty = DependencyProperty.RegisterAttached("Altura", typeof(Altura), typeof(Pilha), new FrameworkPropertyMetadata(Altura.Conteudo, FrameworkPropertyMetadataOptions.AffectsParentMeasure));
    static Altura De(UIElement e) => (Altura)e.GetValue(AlturaProperty);
    public static T Cresce<T>(T e) where T : UIElement { e.SetValue(AlturaProperty, Altura.Cresce); return e; }
    // Conteúdo rolável: recebe a altura que houver, a partir da mínima, em vez de pedir a do conteúdo inteiro.
    public static T Lista<T>(T e, double minimo) where T : FrameworkElement { e.SetValue(AlturaProperty, Altura.Lista); e.MinHeight = minimo; return e; }

    readonly double vao;
    double minima;
    // Dentro de uma rolagem a altura chega infinita; esta é a que a pilha ocupa pelo menos.
    public double AlturaMinima { get => minima; set { if (Math.Abs(minima - value) < 0.5) return; minima = value; InvalidateMeasure(); } }

    public Pilha(double vao, params UIElement?[] filhos)
    {
        this.vao = vao;
        foreach (var f in filhos) if (f is not null) Children.Add(f);
    }

    List<UIElement> Visiveis() => InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();

    static double Minimo(UIElement e) => De(e) == Altura.Lista ? ((FrameworkElement)e).MinHeight : e.DesiredSize.Height;

    protected override Size MeasureOverride(Size disp)
    {
        var lista = Visiveis();
        double alvo = double.IsInfinity(disp.Height) ? minima : disp.Height, soma = vao * Math.Max(0, lista.Count - 1), largura = 0;
        foreach (var c in lista)
        {
            c.Measure(new Size(disp.Width, De(c) == Altura.Lista ? ((FrameworkElement)c).MinHeight : double.PositiveInfinity));
            soma += Minimo(c);
        }
        var crescem = lista.Where(c => De(c) != Altura.Conteudo).ToList();
        double parte = crescem.Count > 0 ? Math.Max(0, alvo - soma) / crescem.Count : 0;
        if (parte > 0) foreach (var c in crescem) c.Measure(new Size(disp.Width, Minimo(c) + parte));
        foreach (var c in lista) largura = Math.Max(largura, c.DesiredSize.Width);
        return new Size(largura, soma + parte * crescem.Count);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var lista = Visiveis();
        double soma = vao * Math.Max(0, lista.Count - 1) + lista.Sum(c => c.DesiredSize.Height);
        int crescem = lista.Count(c => De(c) != Altura.Conteudo);
        double parte = crescem > 0 ? Math.Max(0, final.Height - soma) / crescem : 0, y = 0;
        foreach (var c in lista)
        {
            double h = c.DesiredSize.Height + (De(c) == Altura.Conteudo ? 0 : parte);
            c.Arrange(new Rect(0, y, final.Width, h));
            y += h + vao;
        }
        return final;
    }
}

sealed class Lado : Panel
{
    readonly double vao;
    int colunas;
    public int Colunas { set { if (colunas == value) return; colunas = value; InvalidateMeasure(); } }

    public Lado(double vao, params UIElement?[] filhos) : this(vao, 0, filhos) { }

    // Com colunas maior que zero, quebra a linha ao completar esse número; cada linha tem a altura do mais alto dela.
    public Lado(double vao, int colunas, params UIElement?[] filhos)
    {
        this.vao = vao; this.colunas = colunas;
        foreach (var f in filhos) if (f is not null) Children.Add(f);
    }

    List<UIElement[]> Linhas()
    {
        var v = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToArray();
        return v.Length == 0 ? new() : v.Chunk(colunas > 0 ? colunas : v.Length).ToList();
    }

    double Largura(double total, UIElement[] linha, int linhas)
    {
        int n = linhas > 1 ? colunas : linha.Length;
        return Math.Max(0, (total - vao * (n - 1)) / n);
    }

    protected override Size MeasureOverride(Size disp)
    {
        var linhas = Linhas();
        double total = double.IsInfinity(disp.Width) ? 1000 : disp.Width, altura = vao * Math.Max(0, linhas.Count - 1);
        var alturas = new List<double>();
        foreach (var l in linhas)
        {
            double w = Largura(total, l, linhas.Count);
            foreach (var c in l) c.Measure(new Size(w, double.PositiveInfinity));
            alturas.Add(l.Max(c => c.DesiredSize.Height));
        }
        altura += alturas.Sum();
        double sobra = double.IsInfinity(disp.Height) ? 0 : Math.Max(0, disp.Height - altura) / Math.Max(1, linhas.Count);
        // Medir de novo com a altura da linha deixa o gráfico ou a lista de dentro ocupar o que o vizinho mais alto abriu.
        for (int i = 0; i < linhas.Count; i++)
            foreach (var c in linhas[i])
                if (c.DesiredSize.Height < alturas[i] + sobra - 0.5) c.Measure(new Size(Largura(total, linhas[i], linhas.Count), alturas[i] + sobra));
        return new Size(double.IsInfinity(disp.Width) ? 0 : total, altura + sobra * linhas.Count);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var linhas = Linhas();
        double soma = linhas.Sum(l => l.Max(c => c.DesiredSize.Height)) + vao * Math.Max(0, linhas.Count - 1), y = 0;
        double sobra = Math.Max(0, final.Height - soma) / Math.Max(1, linhas.Count);
        foreach (var l in linhas)
        {
            double w = Largura(final.Width, l, linhas.Count), h = l.Max(c => c.DesiredSize.Height) + sobra, x = 0;
            foreach (var c in l) { c.Arrange(new Rect(x, y, w, h)); x += w + vao; }
            y += h + vao;
        }
        return final;
    }
}
