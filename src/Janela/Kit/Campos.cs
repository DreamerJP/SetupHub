using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace SetupHub.Janela.Kit;

abstract class Campo : Border
{
    protected readonly TextBox caixa;
    readonly TextBlock? dica;
    bool destaque;

    protected Campo(string unidade, double largura, string? exemplo)
    {
        caixa = new TextBox
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = K.P.Texto, CaretBrush = K.P.Texto, FontFamily = K.P.Corpo, FontSize = K.P.F(15),
            VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 0, 4, 0), SelectionBrush = K.P.Cpu, FocusVisualStyle = null,
        };
        var area = new Grid { Children = { caixa } };
        if (exemplo is not null)
        {
            dica = K.T(exemplo, 15, K.P.Apagado);
            dica.Margin = new Thickness(11, 0, 4, 0); dica.IsHitTestVisible = false;
            area.Children.Insert(0, dica);
        }
        if (unidade.Length > 0)
        {
            var un = K.T(unidade, 14, K.P.Apagado);
            un.Margin = new Thickness(0, 0, 10, 0);
            Child = K.Grade("* auto", 0, area, un);
        }
        else Child = area;
        Width = largura; Height = K.P.E(34); CornerRadius = new CornerRadius(Paleta.Raio); BorderThickness = new Thickness(1); Background = K.P.Poco;
        if (!double.IsNaN(largura)) HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Center; Cursor = Cursors.IBeam;
        Contorno();
        MouseLeftButtonDown += (_, _) => caixa.Focus();
        caixa.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Confirmar(); e.Handled = true; }
            else if (e.Key == Key.Escape) { Desfazer(); e.Handled = true; }
        };
        caixa.GotKeyboardFocus += (_, _) => { Contorno(); caixa.SelectAll(); };
        caixa.LostKeyboardFocus += (_, _) => { Contorno(); Confirmar(); };
        caixa.TextChanged += (_, _) => { dica?.Visivel(caixa.Text.Length == 0); Editado(); };
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.45;
    }

    public bool Destaque { set { destaque = value; Contorno(); } }
    void Contorno() => BorderBrush = caixa.IsKeyboardFocused || destaque ? K.P.Texto : K.P.Borda;

    protected void Escrever(string texto) { if (!caixa.IsKeyboardFocused) caixa.Text = texto; }
    protected abstract void Confirmar();
    protected abstract void Desfazer();
    protected virtual void Editado() { }
    public void Focar() => caixa.Focus();
}

sealed class CampoNum : Campo
{
    public event Action<double?>? Confirmou;
    public event Action? Digitou;
    double? ultimo;
    public bool AceitaVazio = true;

    public CampoNum(string unidade = "", double? largura = null) : base(unidade, largura ?? K.P.Curto, null) { }

    static string Texto(double? v) => v is double d ? d.ToString("0.###", K.Br) : "";

    public void Definir(double? v) { ultimo = v; Escrever(Texto(v)); }

    public double? Escrito => double.TryParse(caixa.Text.Trim().Replace('.', ','), NumberStyles.Float, K.Br, out var d) ? d : null;

    protected override void Editado() => Digitou?.Invoke();
    protected override void Desfazer() => caixa.Text = Texto(ultimo);

    protected override void Confirmar()
    {
        bool vazio = caixa.Text.Trim().Length == 0;
        var v = vazio ? null : Escrito;
        if (v is null && !(vazio && AceitaVazio)) { Desfazer(); return; }
        if (v == ultimo) return;
        ultimo = v;
        Confirmou?.Invoke(v);
    }
}

sealed class CampoTexto : Campo
{
    string ultimo = "";
    public event Action<string>? Confirmou;
    public event Action<string>? Editou;
    public Func<string, bool> Aceita = _ => true;

    public CampoTexto(double largura, string? exemplo = null) : base("", largura, exemplo) { }

    public string Texto => caixa.Text.Trim();
    public void Definir(string v) { ultimo = v; Escrever(v); }

    protected override void Editado() => Editou?.Invoke(Texto);
    protected override void Desfazer() => caixa.Text = ultimo;

    protected override void Confirmar()
    {
        if (Texto == ultimo) return;
        if (!Aceita(Texto)) { Desfazer(); return; }
        ultimo = Texto;
        Confirmou?.Invoke(ultimo);
    }
}

// A lista só é montada ao abrir: as telas têm dezenas de escolhas e quase nenhuma é aberta.
class Escolha : Botao
{
    protected readonly TextBlock rotulo;
    protected List<(string valor, string texto, string? sub)> opcoes = new();
    public event Action<string>? Escolheu;
    public string? Valor { get; private set; }
    public string SemValor = "vários";

    public Escolha(double? largura = null)
    {
        Height = K.P.E(34); BorderThickness = new Thickness(1); BorderBrush = K.P.Borda; Fundo = K.P.Poco; Padding = new Thickness(11, 0, 9, 0);
        Width = largura ?? double.NaN;
        HorizontalAlignment = HorizontalAlignment.Right; VerticalAlignment = VerticalAlignment.Center;
        rotulo = K.T("");
        var seta = K.Icone("M6 9l6 6 6-6", 13, K.P.Apagado, 2);
        seta.Margin = new Thickness(8, 1, 0, 0);
        Child = K.Grade("* auto", 0, rotulo, seta);
        Clique += Abrir;
    }

    public Escolha(double? largura, IEnumerable<(string valor, string texto)> ops) : this(largura) => Opcoes(ops);

    public void Opcoes(IEnumerable<(string valor, string texto)> ops) => Opcoes(ops.Select(o => (o.valor, o.texto, (string?)null)));
    public void Opcoes(IEnumerable<(string valor, string texto, string? sub)> ops) { opcoes = ops.ToList(); Selecionar(Valor); }

    public void Selecionar(string? valor)
    {
        Valor = valor;
        rotulo.Text = opcoes.FirstOrDefault(o => o.valor == valor).texto ?? valor ?? SemValor;
    }

    void Abrir()
    {
        var itens = new StackPanel();
        KeyboardNavigation.SetDirectionalNavigation(itens, KeyboardNavigationMode.Cycle);
        var lista = K.Suspenso(this, new ScrollViewer { Content = itens, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        ((Border)lista.Child).MinWidth = ActualWidth;
        Botao? atual = null;
        foreach (var (valor, texto, sub) in opcoes)
        {
            var b = new Botao { CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 7, 14, 7), Sobre = K.P.Borda, Child = sub is null ? K.T(texto) : K.Col(1, K.T(texto), K.T(sub, 13, K.P.Secundario)) };
            if (valor == Valor) { b.Fundo = K.P.Borda; atual = b; }
            b.Clique += () => { lista.IsOpen = false; Escolhido(valor); };
            itens.Children.Add(b);
        }
        itens.KeyDown += (_, e) => { if (e.Key == Key.Escape) { lista.IsOpen = false; Focus(); e.Handled = true; } };
        lista.IsOpen = true;
        (atual ?? itens.Children.OfType<Botao>().FirstOrDefault())?.Focus();
    }

    protected virtual void Escolhido(string valor) { Selecionar(valor); Escolheu?.Invoke(valor); }
}

sealed class MenuAcoes : Escolha
{
    readonly Dictionary<string, Action> acoes = new();

    public MenuAcoes(string texto) { rotulo.Text = texto; }

    public void Definir(IEnumerable<(string texto, Action acao)> itens)
    {
        acoes.Clear();
        foreach (var (t, a) in itens) acoes[t] = a;
        opcoes = acoes.Keys.Select(t => (t, t, (string?)null)).ToList();
    }

    protected override void Escolhido(string valor) => acoes[valor]();
}

sealed class Deslizante : Grid
{
    sealed class Trilho : FrameworkElement
    {
        readonly Deslizante dono;
        public Trilho(Deslizante dono) { this.dono = dono; Height = 22; Cursor = Cursors.Hand; VerticalAlignment = VerticalAlignment.Center; }

        protected override void OnRender(DrawingContext dc)
        {
            double cy = ActualHeight / 2, fim = Math.Max(8, ActualWidth - 8);
            double x = 8 + (fim - 8) * (dono.max > dono.min ? Math.Clamp((dono.valor - dono.min) / (dono.max - dono.min), 0, 1) : 0);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            dc.DrawRoundedRectangle(K.P.Borda, null, new Rect(0, cy - 2, ActualWidth, 4), 2, 2);
            dc.DrawRoundedRectangle(K.P.Texto, null, new Rect(0, cy - 2, x, 4), 2, 2);
            dc.DrawEllipse(K.P.Sup, null, new Point(x, cy), 11, 11);
            dc.DrawEllipse(K.P.Texto, null, new Point(x, cy), 8, 8);
        }
    }

    readonly Trilho trilho;
    readonly TextBlock texto;
    double min, max, passo, valor;
    bool arrastando;
    public Func<double, string> Formato = v => v.ToString("N0", K.Br);
    public event Action<double>? Mudou;
    public event Action<double>? Movendo;

    public Deslizante(double min, double max, double passo, Func<double, string>? formato = null, double? largura = null, double larguraTexto = 66)
    {
        this.min = min; this.max = max; this.passo = passo;
        if (formato is not null) Formato = formato;
        Width = largura ?? K.P.Longo; HorizontalAlignment = HorizontalAlignment.Right; VerticalAlignment = VerticalAlignment.Center;
        Focusable = true; FocusVisualStyle = Botao.EstiloFoco;
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(K.P.L(larguraTexto)) });
        trilho = new Trilho(this);
        texto = K.Num("", 18);
        texto.HorizontalAlignment = HorizontalAlignment.Right;
        SetColumn(texto, 1);
        Children.Add(trilho); Children.Add(texto);
        trilho.MouseLeftButtonDown += (_, e) => { arrastando = true; trilho.CaptureMouse(); Focus(); Mover(e); e.Handled = true; };
        trilho.MouseMove += (_, e) => { if (arrastando) Mover(e); };
        trilho.MouseLeftButtonUp += (_, e) => { if (!arrastando) return; arrastando = false; trilho.ReleaseMouseCapture(); Mudou?.Invoke(valor); };
        KeyDown += (_, e) =>
        {
            int sentido = e.Key is Key.Right or Key.Up ? 1 : e.Key is Key.Left or Key.Down ? -1 : 0;
            if (sentido == 0) return;
            e.Handled = true;
            Valor = valor + sentido * this.passo;
            Mudou?.Invoke(valor);
        };
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.45;
        Valor = min;
    }

    public void Faixa(double min, double max, double passo) { this.min = min; this.max = max; this.passo = Math.Max(0.001, passo); trilho.InvalidateVisual(); }

    // Com o mouse segurando, a leitura que chega não puxa o ajuste de volta.
    public double Valor { get => valor; set { if (!arrastando) Colocar(value); } }
    public string Texto { set => texto.Text = value; }

    void Colocar(double v)
    {
        valor = Math.Clamp(Math.Round((v - min) / passo) * passo + min, min, max);
        texto.Text = Formato(valor);
        trilho.InvalidateVisual();
    }

    void Mover(MouseEventArgs e)
    {
        Colocar(min + Math.Clamp((e.GetPosition(trilho).X - 8) / Math.Max(1, trilho.ActualWidth - 16), 0, 1) * (max - min));
        Movendo?.Invoke(valor);
    }
}
