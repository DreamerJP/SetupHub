using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SetupHub.Janela.Kit;

static class Desenho
{
    // Sem limite, o WPF anima na taxa do monitor, e o gasto cresce junto com ela.
    public const int Quadros = 30;

    // Graus a partir do alto, no sentido do relógio.
    public static void Arco(this DrawingContext dc, Point c, double raio, double de, double ate, Brush cor, double traco, bool redondo = true)
    {
        if (ate - de < 0.1) return;
        Point Em(double g) => new(c.X + raio * Math.Sin(g * Math.PI / 180), c.Y - raio * Math.Cos(g * Math.PI / 180));
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            x.BeginFigure(Em(de), false, false);
            x.ArcTo(Em(Math.Min(ate, de + 359.9)), new Size(raio, raio), 0, ate - de > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        var ponta = redondo ? PenLineCap.Round : PenLineCap.Flat;
        dc.DrawGeometry(null, new Pen(cor, traco) { StartLineCap = ponta, EndLineCap = ponta }, g);
    }

    public static FormattedText Texto(this Visual v, string s, double tamanho, Brush cor, bool numero = false) =>
        new(s, K.Br, FlowDirection.LeftToRight, new Typeface(numero ? K.P.Numero : K.P.Corpo, FontStyles.Normal, numero ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            tamanho, cor, VisualTreeHelper.GetDpi(v).PixelsPerDip);
}

// Valor de 0 a 1 que desliza até o novo e só redesenha, sem refazer a disposição da tela.
abstract class Medida : FrameworkElement
{
    static readonly DependencyProperty FracaoProperty = DependencyProperty.Register("Fracao", typeof(double), typeof(Medida), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    double alvo;
    protected double Fracao => (double)GetValue(FracaoProperty);

    protected void Ir(double? v)
    {
        double novo = v is double d && double.IsFinite(d) ? Math.Clamp(d, 0, 1) : 0;
        if (Math.Abs(novo - alvo) < 0.002) return;
        alvo = novo;
        if (!IsVisible) { BeginAnimation(FracaoProperty, null); SetValue(FracaoProperty, novo); return; }
        var a = new DoubleAnimation(novo, TimeSpan.FromMilliseconds(400)) { EasingFunction = new QuadraticEase() };
        Timeline.SetDesiredFrameRate(a, Desenho.Quadros);
        BeginAnimation(FracaoProperty, a);
    }
}

sealed class Barra : Medida
{
    Brush cor;
    public Barra(Brush cor) { this.cor = cor; Height = 4; }

    public void Valor(double? fracao, Brush? nova = null)
    {
        if (nova is not null && nova != cor) { cor = nova; InvalidateVisual(); }
        Ir(fracao);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRoundedRectangle(K.P.Linha, null, new Rect(0, 0, w, h), h / 2, h / 2);
        if (Fracao > 0) dc.DrawRoundedRectangle(cor, null, new Rect(0, 0, Math.Max(h, w * Fracao), h), h / 2, h / 2);
    }
}

// Arco de 260 graus. A faixa final começa no limite lido da peça; sem limite, o arco vai até 110 °C sem faixa nenhuma.
sealed class Mostrador : Medida
{
    const double Inicio = 20, Folga = 15, SemLimite = 110, Raio = 53;
    double? temperatura, limite;
    Brush cor = K.P.Texto;
    double Fim => limite + Folga ?? SemLimite;

    public Mostrador() { Width = 190; Height = 128; }

    public void Valor(double? t, double? limite, Brush cor)
    {
        if (t is double a && temperatura is double b && Math.Round(a) == Math.Round(b) && limite == this.limite && cor == this.cor) return;
        temperatura = t; this.limite = limite; this.cor = cor;
        InvalidateVisual();
        Ir((t - Inicio) / (Fim - Inicio));
    }

    static double Grau(double fracao) => -130 + 260 * fracao;

    protected override void OnRender(DrawingContext dc)
    {
        double k = ActualHeight / 104;
        dc.PushTransform(new TranslateTransform(ActualWidth / 2, 60 * k));
        dc.PushTransform(new ScaleTransform(k, k));
        var c = new Point(0, 0);
        dc.Arco(c, Raio, -130, 130, K.P.Linha, 7);
        if (limite is double l)
        {
            double g = Grau((l - Inicio) / (Fim - Inicio));
            dc.Arco(c, Raio, 125, 130, K.P.Quente, 7);
            dc.Arco(c, Raio, g, 128, K.P.Quente, 7, false);
            var n = this.Texto(l.ToString("0"), 13, K.P.Secundario);
            double r = Raio + 8, a = g * Math.PI / 180;
            dc.DrawText(n, new Point(r * Math.Sin(a), -r * Math.Cos(a) - n.Height / 2));
        }
        if (Fracao > 0) dc.Arco(c, Raio, -130, Grau(Fracao), cor, 7);
        var numero = this.Texto(K.N(temperatura), 46, K.P.Texto, true);
        dc.DrawText(numero, new Point(-numero.Width / 2, 13 - numero.Baseline));
        var unidade = this.Texto("°C", 14, K.P.Apagado);
        dc.DrawText(unidade, new Point(-unidade.Width / 2, 33 - unidade.Baseline));
        dc.Pop(); dc.Pop();
    }
}

sealed class MostradorVentoinha : Grid
{
    sealed class Aro : Medida
    {
        public void Valor(double? fracao) => Ir(fracao);
        protected override void OnRender(DrawingContext dc)
        {
            double r = ActualWidth / 2, traco = Math.Max(2.5, ActualWidth * 0.042);
            dc.Arco(new Point(r, r), r - traco / 2, 0, 360, K.P.Linha, traco);
            dc.Arco(new Point(r, r), r - traco / 2, 0, 360 * Fracao, K.P.Texto, traco);
        }
    }

    const double RotacaoParada = 60;
    readonly RotateTransform giro = new();
    readonly Aro aro = new();
    double volta;

    public MostradorVentoinha(double tamanho, bool comAro = true)
    {
        Width = Height = tamanho; VerticalAlignment = VerticalAlignment.Center;
        double raio = tamanho * (comAro ? 0.37 : 0.48);
        Children.Add(new Image
        {
            Source = Helice.Imagem(raio, K.P.Secundario, VisualTreeHelper.GetDpi(this).PixelsPerDip), Width = 2 * raio, Height = 2 * raio, Stretch = Stretch.Fill,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = giro, RenderTransformOrigin = new Point(0.5, 0.5),
        });
        if (comAro) Children.Add(aro);
        IsVisibleChanged += (_, _) => Girar(IsVisible ? volta : 0);
    }

    public void Valor(double? rpm, double? porcentagem)
    {
        aro.Valor(porcentagem / 100);
        double nova = rpm is double r && r >= RotacaoParada ? Math.Round(Math.Max(0.7, 1500 / r), 1) : 0;
        if (nova == volta) return;
        volta = nova;
        if (IsVisible) Girar(volta);
    }

    AnimationClock? relogio;

    void Girar(double segundos)
    {
        double angulo = giro.Angle % 360;
        // Só soltar a animação deixaria o relógio dela pedindo quadros até a próxima coleta de lixo.
        relogio?.Controller?.Remove();
        relogio = null;
        giro.ApplyAnimationClock(RotateTransform.AngleProperty, null);
        giro.Angle = angulo;
        if (segundos <= 0) return;
        var a = new DoubleAnimation(angulo, angulo + 360, TimeSpan.FromSeconds(segundos)) { RepeatBehavior = RepeatBehavior.Forever };
        Timeline.SetDesiredFrameRate(a, Desenho.Quadros);
        relogio = a.CreateClock();
        giro.ApplyAnimationClock(RotateTransform.AngleProperty, relogio);
    }
}

// Cada coluna com a largura do que contém, a sobra dividida por igual e a quebra em linhas quando não cabe.
// A largura de uma coluna só cresce: seguir o número a cada segundo faria a faixa inteira tremer.
sealed class Colunado : Panel
{
    const double VaoLinhas = 12, Traco = 1;
    readonly Dictionary<UIElement, double> larguras = new();

    public Colunado() => ClipToBounds = true;

    List<UIElement[]> Linhas(double total)
    {
        var v = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToArray();
        for (int linhas = 1; linhas < v.Length; linhas++)
        {
            var quebra = v.Chunk((v.Length + linhas - 1) / linhas).ToList();
            if (quebra.All(l => l.Sum(c => larguras[c]) <= total)) return quebra;
        }
        return v.Select(c => new[] { c }).ToList();
    }

    double Largura(UIElement c, UIElement[] linha, double total) => Math.Max(0, larguras[c] + (total - linha.Sum(x => larguras[x])) / linha.Length);

    protected override Size MeasureOverride(Size disp)
    {
        foreach (UIElement c in InternalChildren)
        {
            c.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            larguras[c] = Math.Max(c.DesiredSize.Width, larguras.GetValueOrDefault(c));
        }
        double total = double.IsInfinity(disp.Width) ? larguras.Values.Sum() : disp.Width, altura = 0;
        var linhas = Linhas(total);
        foreach (var l in linhas)
        {
            foreach (var c in l) c.Measure(new Size(Largura(c, l, total), double.PositiveInfinity));
            altura += l.Max(c => c.DesiredSize.Height);
        }
        return new Size(double.IsInfinity(disp.Width) ? total : 0, altura + VaoLinhas * Math.Max(0, linhas.Count - 1));
    }

    protected override Size ArrangeOverride(Size final)
    {
        double y = 0;
        foreach (var l in Linhas(final.Width))
        {
            // O traço à esquerda da primeira coluna fica fora da área visível.
            double x = -Traco, h = l.Max(c => c.DesiredSize.Height);
            foreach (var c in l) { double w = Largura(c, l, final.Width); c.Arrange(new Rect(x, y, w, h)); x += w; }
            y += h + VaoLinhas;
        }
        return final;
    }
}

sealed class Leituras : Border
{
    sealed record Item(Border Caixa, TextBlock Nome, Run Valor, Run Unidade, Barra? Barra);
    readonly Colunado grade = new();
    readonly Dictionary<string, Item> itens = new();

    public Leituras(params (string id, string nome, Brush? barra)[] colunas)
    {
        bool barras = colunas.Any(c => c.barra is not null);
        foreach (var (id, nome, cor) in colunas)
        {
            var n = K.T(nome, 14, K.P.Apagado);
            var t = K.NumUn(out var valor, out var unidade, 30);
            var barra = cor is null ? null : new Barra(cor) { Margin = new Thickness(0, 4, 0, 0) };
            var caixa = new Border { Child = new StackPanel { Children = { n, t } }, BorderBrush = K.P.Linha, BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(16, 0, 12, 0) };
            if (barra is not null) ((StackPanel)caixa.Child).Children.Add(barra);
            else if (barras) ((StackPanel)caixa.Child).Children.Add(new Border { Height = 8 });
            itens[id] = new Item(caixa, n, valor, unidade, barra);
            grade.Children.Add(caixa);
        }
        Child = grade; Background = K.P.Sup; CornerRadius = new CornerRadius(Paleta.RaioCartao); Padding = new Thickness(0, 12, 0, 14);
        if (K.P.Claro) { BorderBrush = K.P.Linha; BorderThickness = new Thickness(1); }
    }

    public void Definir(string id, string valor, string unidade, double? fracao = null, Brush? cor = null)
    {
        var i = itens[id];
        if (unidade.Length > 0) unidade = " " + unidade;
        // Texto cortado mantém o tamanho pedido, e a faixa não saberia que precisa se redividir.
        if (valor.Length + unidade.Length != i.Valor.Text.Length + i.Unidade.Text.Length) grade.InvalidateMeasure();
        i.Valor.Text = valor;
        i.Unidade.Text = unidade;
        if (cor is not null) i.Valor.Foreground = cor;
        i.Barra?.Valor(fracao, cor);
    }

    public void Nome(string id, string nome)
    {
        if (itens[id].Nome.Text == nome) return;
        itens[id].Nome.Text = nome;
        grade.InvalidateMeasure();
    }
    public FrameworkElement Coluna(string id) => itens[id].Caixa;

    public void Mostrar(string id, bool sim) => itens[id].Caixa.Visivel(sim);
}

sealed class FitaLed : FrameworkElement
{
    Color[] cores = Array.Empty<Color>();
    double brilho = 1;
    public FitaLed(double altura = 10) => Height = altura;
    public void Mostrar(Color[] cores, double brilho) { this.cores = cores; this.brilho = brilho; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        const double Vao = 3;
        double w = (ActualWidth - Vao * (cores.Length - 1)) / Math.Max(1, cores.Length);
        for (int i = 0; i < cores.Length; i++)
        {
            var c = cores[i];
            var b = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Clamp(brilho, 0.15, 1)), c.R, c.G, c.B));
            b.Freeze();
            dc.DrawRoundedRectangle(b, null, new Rect(i * (w + Vao), 0, Math.Max(0, w), ActualHeight), 2, 2);
        }
    }
}

sealed class Colunas : FrameworkElement
{
    double[] valores = Array.Empty<double>();
    readonly Brush cor;
    readonly double vao;
    readonly bool trilho;
    public Colunas(Brush cor, double vao, bool trilho = false) { this.cor = cor; this.vao = vao; this.trilho = trilho; }
    public void Mostrar(double[] fracoes) { if (fracoes.SequenceEqual(valores)) return; valores = fracoes; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        int n = valores.Length;
        if (n == 0) return;
        double w = (ActualWidth - vao * (n - 1)) / n, h = ActualHeight, raio = trilho ? 4 : 1.5;
        if (w <= 0) return;
        for (int i = 0; i < n; i++)
        {
            double x = i * (w + vao), a = Math.Max(2, h * Math.Clamp(valores[i], 0, 1));
            if (trilho) dc.DrawRoundedRectangle(K.P.Poco, null, new Rect(x, 0, w, h), raio, raio);
            dc.DrawRoundedRectangle(valores[i] > 0 ? cor : K.P.Linha, null, new Rect(x, h - a, w, a), raio, raio);
        }
    }
}
