using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SetupHub.Janela.Kit;

class Botao : Border
{
    static Style? foco;
    Brush normal = Brushes.Transparent;
    bool apertado;

    public event Action? Clique;
    public Brush Sobre = K.P.Sup2;

    public Botao()
    {
        Focusable = true;
        Cursor = Cursors.Hand;
        FocusVisualStyle = foco ??= Foco();
        SnapsToDevicePixels = true;
        CornerRadius = new CornerRadius(Paleta.Raio);
        Background = normal;
        MouseEnter += (_, _) => Background = Sobre;
        MouseLeave += (_, _) => { apertado = false; Background = normal; };
        MouseLeftButtonDown += (_, e) => { apertado = true; e.Handled = true; Focus(); };
        MouseLeftButtonUp += (_, e) => { if (apertado && IsEnabled) Clique?.Invoke(); apertado = false; e.Handled = true; };
        KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space && IsEnabled) { Clique?.Invoke(); e.Handled = true; } };
        IsEnabledChanged += (_, _) => { Opacity = IsEnabled ? 1 : 0.45; Background = normal; };
    }

    public Brush Fundo { get => normal; set { normal = value; Background = IsMouseOver && IsEnabled ? Sobre : value; } }

    static Style Foco()
    {
        var r = new FrameworkElementFactory(typeof(Rectangle));
        r.SetValue(Shape.StrokeProperty, K.P.Cpu);
        r.SetValue(Shape.StrokeThicknessProperty, 2.0);
        r.SetValue(Rectangle.RadiusXProperty, 8.0);
        r.SetValue(Rectangle.RadiusYProperty, 8.0);
        r.SetValue(FrameworkElement.MarginProperty, new Thickness(-3));
        var s = new Style();
        s.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate { VisualTree = r }));
        return s;
    }
    public static void NovoTema() => foco = null;
    public static Style EstiloFoco => foco ??= Foco();

    static Botao Montar(string texto, Action acao, Brush cor, FontWeight peso, double largura)
    {
        var t = K.T(texto, 15, cor, peso);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Botao { Height = K.P.E(34), BorderThickness = new Thickness(1), Padding = new Thickness(14, 0, 14, 0), Width = largura, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Child = t };
        b.Clique += acao;
        return b;
    }

    public static Botao Contorno(string texto, Action acao, double largura = double.NaN)
    {
        var b = Montar(texto, acao, K.P.Texto, FontWeights.Normal, largura);
        b.BorderBrush = K.P.Borda;
        return b;
    }

    public static Botao Cheio(string texto, Action acao, double largura = double.NaN)
    {
        var b = Montar(texto, acao, K.P.Inverso, FontWeights.SemiBold, largura);
        b.BorderBrush = b.Fundo = K.P.Texto;
        b.Sobre = K.P.Secundario;
        return b;
    }

    public string Texto
    {
        get => (Child as TextBlock)?.Text ?? "";
        set { if (Child is TextBlock t) t.Text = value; }
    }

    public static Botao Link(string texto, Action acao)
    {
        var seta = K.Icone("m9 6 6 6-6 6", 14, K.P.Apagado, 2);
        seta.Margin = new Thickness(4, 2, 0, 0);
        var b = new Botao { Child = K.Lin(0, K.Titulo(texto), seta), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(-6, 0, 0, 0) };
        b.Clique += acao;
        return b;
    }
}

sealed class Segmentado : Border
{
    readonly List<(string valor, Botao b, TextBlock t)> botoes = new();
    public event Action<string>? Escolheu;
    public string? Valor { get; private set; }

    public Segmentado(IEnumerable<(string valor, string texto)> opcoes, bool esticar = false)
    {
        Panel painel = esticar ? new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 } : new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (valor, texto) in opcoes)
        {
            var t = K.T(texto, 15, K.P.Secundario, FontWeights.Medium);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            var b = new Botao { CornerRadius = new CornerRadius(6), Padding = new Thickness(esticar ? 4 : 13, 0, esticar ? 4 : 13, 0), Child = t };
            b.Clique += () => { if (Valor == valor) return; Selecionar(valor); Escolheu?.Invoke(valor); };
            painel.Children.Add(b);
            botoes.Add((valor, b, t));
        }
        Child = painel;
        Height = K.P.E(36); Padding = new Thickness(3); CornerRadius = new CornerRadius(8);
        Background = K.P.Claro ? K.P.Sup2 : K.P.Poco;
        HorizontalAlignment = esticar ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Center;
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.45;
    }

    public void Selecionar(string? valor)
    {
        Valor = valor;
        foreach (var (v, b, t) in botoes)
        {
            bool on = v == valor;
            b.Sobre = on ? K.P.Claro ? K.P.Sup : K.P.Borda : K.P.Claro ? K.P.Poco : K.P.Sup2;
            b.Fundo = on ? b.Sobre : Brushes.Transparent;
            t.Foreground = on ? K.P.Texto : K.P.Secundario;
        }
    }

    public void Mostrar(string valor, bool sim) => botoes.First(x => x.valor == valor).b.Visivel(sim);
}

sealed class Abas : Grid
{
    readonly List<(string valor, Botao b, TextBlock t)> abas = new();
    readonly StackPanel nomes = new() { Orientation = Orientation.Horizontal };
    public readonly StackPanel Direita = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    public event Action<string>? Escolheu;
    public string Valor { get; private set; } = "";

    public Abas(params (string valor, string texto)[] opcoes)
    {
        foreach (var (valor, texto) in opcoes)
        {
            var t = K.T(texto, 16);
            var b = new Botao { Child = t, CornerRadius = new CornerRadius(0), BorderThickness = new Thickness(0, 0, 0, 2), Margin = new Thickness(0, 0, 24, 0), Sobre = Brushes.Transparent };
            b.Clique += () => Ir(valor);
            nomes.Children.Add(b);
            abas.Add((valor, b, t));
        }
        Height = K.P.E(46);
        Children.Add(new Border { BorderBrush = K.P.Linha, BorderThickness = new Thickness(0, 0, 0, 1) });
        Children.Add(nomes);
        Children.Add(Direita);
    }

    public void Ir(string valor)
    {
        Valor = valor;
        foreach (var (v, b, t) in abas)
        {
            b.BorderBrush = v == valor ? K.P.Texto : Brushes.Transparent;
            t.Foreground = v == valor ? K.P.Texto : K.P.Secundario;
            t.FontWeight = v == valor ? FontWeights.Medium : FontWeights.Normal;
        }
        Escolheu?.Invoke(valor);
    }

    public void Mostrar(string valor, bool sim) => abas.First(a => a.valor == valor).b.Visivel(sim);
}

sealed class Opcoes : StackPanel
{
    readonly List<(string valor, Botao b, Ellipse marca, TextBlock nome, TextBlock sub, TextBlock direita)> itens = new();
    public event Action<string>? Escolheu;

    public Opcoes(IEnumerable<(string valor, string nome, string sub)> opcoes)
    {
        foreach (var (valor, nome, sub) in opcoes)
        {
            var marca = new Ellipse { Width = 18, Height = 18 };
            var n = K.T(nome); var s = K.T(sub, 13, K.P.Apagado); var d = K.Num("", 19);
            var g = K.Grade("18 * auto", 12, marca, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { n, s } }, d);
            var b = new Botao { Child = g, CornerRadius = new CornerRadius(0), BorderBrush = K.P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), MinHeight = K.P.E(52), Padding = new Thickness(0, 5, 0, 5), Sobre = Brushes.Transparent };
            b.Clique += () => Escolheu?.Invoke(valor);
            Children.Add(b);
            itens.Add((valor, b, marca, n, s, d));
        }
        Selecionar(null);
    }

    public void Selecionar(string? valor)
    {
        foreach (var i in itens)
        {
            bool on = i.valor == valor;
            i.marca.Stroke = on ? K.P.Texto : K.P.Apagado;
            i.marca.StrokeThickness = on ? 6 : 2;
            i.nome.FontWeight = on ? FontWeights.Medium : FontWeights.Normal;
        }
    }

    public void Definir(string valor, string direita, bool mostrar)
    {
        var i = itens.First(x => x.valor == valor);
        i.direita.Text = direita;
        i.b.Visivel(mostrar);
    }
}

sealed class Caixa : Border
{
    readonly Path visto = new() { Data = Geometry.Parse("M3 7.5l3 3 5.5-6.5"), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };

    public Caixa(bool marcada = false)
    {
        Width = Height = 18; CornerRadius = new CornerRadius(4); VerticalAlignment = VerticalAlignment.Center;
        visto.Stroke = K.P.Inverso;
        Child = visto;
        Marcada = marcada;
    }

    public bool Marcada
    {
        set
        {
            Background = value ? K.P.Texto : Brushes.Transparent;
            BorderBrush = K.P.Apagado;
            BorderThickness = new Thickness(value ? 0 : 2);
            visto.Margin = new Thickness(value ? 1.5 : 0);
            visto.Visibility = value ? Visibility.Visible : Visibility.Hidden;
        }
    }
}

sealed class Chave : Border
{
    readonly Border bola = new() { Width = 16, Height = 16, CornerRadius = new CornerRadius(8) };
    public event Action<bool>? Mudou;
    bool ligada;
    public bool Ligada { get => ligada; set { ligada = value; Pintar(); } }

    public Chave()
    {
        Width = 42; Height = 22; CornerRadius = new CornerRadius(11); Padding = new Thickness(3);
        Cursor = Cursors.Hand; Focusable = true; FocusVisualStyle = Botao.EstiloFoco;
        HorizontalAlignment = HorizontalAlignment.Right; VerticalAlignment = VerticalAlignment.Center;
        Child = bola;
        Pintar();
        MouseLeftButtonUp += (_, e) => { Trocar(); e.Handled = true; };
        KeyDown += (_, e) => { if (e.Key is Key.Space or Key.Enter) { Trocar(); e.Handled = true; } };
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.45;
    }

    void Trocar()
    {
        if (!IsEnabled) return;
        Ligada = !Ligada;
        Mudou?.Invoke(Ligada);
    }

    void Pintar()
    {
        Background = ligada ? K.P.Texto : K.P.Borda;
        bola.Background = ligada ? K.P.Inverso : K.P.Claro ? K.P.Sup : K.P.Secundario;
        bola.HorizontalAlignment = ligada ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }
}
