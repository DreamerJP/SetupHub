using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Kit;

abstract class ComEixos : FrameworkElement
{
    protected const double Esquerda = 46, Topo = 9, Base = 24;
    protected Rect Area => new(Esquerda, Topo, Math.Max(1, ActualWidth - Esquerda - 1), Math.Max(1, ActualHeight - Topo - Base));

    protected void Eixos(DrawingContext dc, string alto, string meio, string baixo, string inicio, string fim)
    {
        var a = Area;
        var caneta = new Pen(K.P.Linha, 1);
        foreach (var (y, texto) in new[] { (a.Top, alto), (a.Top + a.Height / 2, meio), (a.Bottom, baixo) })
        {
            dc.DrawLine(caneta, new Point(a.Left, Math.Round(y) + 0.5), new Point(a.Right, Math.Round(y) + 0.5));
            var t = this.Texto(texto, 13, K.P.Apagado);
            dc.DrawText(t, new Point(0, y - t.Height / 2));
        }
        dc.DrawText(this.Texto(inicio, 13, K.P.Apagado), new Point(a.Left, a.Bottom + 5));
        var f = this.Texto(fim, 13, K.P.Apagado);
        dc.DrawText(f, new Point(a.Right - f.Width, a.Bottom + 5));
    }
}

sealed class Grafico : ComEixos
{
    readonly List<(string sensor, Brush cor)> series;
    readonly double min;
    double max;
    readonly string unidade;
    readonly bool eixos;

    public Grafico(double min, double max, string unidade, params (string sensor, Brush cor)[] series) : this(true, min, max, unidade, series) { }

    Grafico(bool eixos, double min, double max, string unidade, params (string sensor, Brush cor)[] series)
    {
        this.eixos = eixos; this.min = min; this.max = max; this.unidade = unidade; this.series = series.ToList();
        ClipToBounds = true;
        MinHeight = eixos ? 112 : 16;
        if (eixos) Margin = new Thickness(0, 0, 0, 8);
    }

    public static Grafico Traco(string sensor, Brush cor) => new(false, 0, 0, "", (sensor, cor));

    public void Series(IEnumerable<(string sensor, Brush cor)> novas) { series.Clear(); series.AddRange(novas); InvalidateVisual(); }

    public void Atualizar(double? topo = null)
    {
        if (topo is double t)
        {
            foreach (var (s, _) in series) foreach (var v in Historico.De(s)) if (v > t) t = v;
            double passo = t > 1000 ? 500 : t > 400 ? 100 : t > 100 ? 50 : 20;
            max = Math.Max(passo, Math.Ceiling(t / passo) * passo);
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var a = eixos ? Area : new Rect(0, 2, ActualWidth, Math.Max(1, ActualHeight - 2));
        if (a.Width < 10) return;
        if (eixos) Eixos(dc, K.N(max) + unidade, K.N((min + max) / 2) + unidade, K.N(min) + unidade, "há 2 min", "agora");
        foreach (var (sensor, cor) in series) Linha(dc, a, Historico.De(sensor), cor);
    }

    void Linha(DrawingContext dc, Rect a, IReadOnlyList<double> v, Brush cor)
    {
        double lo = min, hi = max;
        if (!eixos)
        {
            // Pelo menos 24 graus de altura: variação de 1 °C não pode parecer um salto.
            var lidos = v.Where(double.IsFinite).ToList();
            if (lidos.Count == 0) return;
            double meio = (lidos.Min() + lidos.Max()) / 2, metade = Math.Max(12, (lidos.Max() - lidos.Min()) / 2 * 1.15);
            lo = meio - metade; hi = meio + metade;
        }
        double X(int i) => a.Left + a.Width * (Historico.Pontos - v.Count + i) / (Historico.Pontos - 1);
        double Y(double x) => a.Bottom - (Math.Clamp(x, lo, hi) - lo) / (hi - lo) * a.Height;
        var linha = new StreamGeometry();
        var area = new StreamGeometry();
        using (var c = linha.Open())
        using (var p = area.Open())
        {
            int aberto = -1;
            for (int i = 0; i <= v.Count; i++)
            {
                bool lido = i < v.Count && double.IsFinite(v[i]);
                if (!lido) { if (aberto >= 0) p.LineTo(new Point(X(i - 1), a.Bottom), true, false); aberto = -1; continue; }
                var q = new Point(X(i), Y(v[i]));
                if (aberto < 0) { aberto = i; c.BeginFigure(q, false, false); p.BeginFigure(new Point(q.X, a.Bottom), true, true); p.LineTo(q, true, false); }
                else { c.LineTo(q, true, true); p.LineTo(q, true, false); }
            }
        }
        linha.Freeze(); area.Freeze();
        if (!eixos) { dc.PushOpacity(0.12); dc.DrawGeometry(cor, null, area); dc.Pop(); }
        dc.DrawGeometry(null, new Pen(cor, eixos ? 2 : 1.6) { LineJoin = PenLineJoin.Round }, linha);
    }
}

sealed class GraficoCurva : ComEixos
{
    const double TMin = 30, TMax = 100;
    List<Ponto> pontos = new();
    double? agora;
    readonly Brush cor;
    int pego = -1;
    public bool Editavel;
    public event Action<List<Ponto>>? Mudou;

    public GraficoCurva(Brush cor)
    {
        this.cor = cor; MinHeight = 140;
        MouseLeftButtonDown += (_, e) =>
        {
            if (!Editavel) return;
            var m = e.GetPosition(this);
            pego = Enumerable.Range(0, pontos.Count).Where(i => (Lugar(pontos[i]) - m).Length < 14).DefaultIfEmpty(-1).MinBy(i => i < 0 ? 0 : (Lugar(pontos[i]) - m).Length);
            if (pego >= 0) { CaptureMouse(); e.Handled = true; }
        };
        MouseMove += (_, e) =>
        {
            var m = e.GetPosition(this);
            if (pego < 0) { Cursor = Editavel && pontos.Any(p => (Lugar(p) - m).Length < 14) ? Cursors.Hand : null; return; }
            double de = pego > 0 ? pontos[pego - 1].T + 1 : 0, ate = pego < pontos.Count - 1 ? pontos[pego + 1].T - 1 : TMax;
            pontos[pego] = new Ponto(Math.Clamp(Math.Round(TMin + (m.X - Area.Left) / Area.Width * (TMax - TMin)), Math.Min(de, ate), ate), Math.Clamp(Math.Round((Area.Bottom - m.Y) / Area.Height * 100), 0, 100));
            InvalidateVisual();
        };
        MouseLeftButtonUp += (_, _) => { if (pego < 0) return; pego = -1; ReleaseMouseCapture(); Mudou?.Invoke(pontos.ToList()); };
    }

    public void Mostrar(IEnumerable<Ponto> novos, double? agora)
    {
        this.agora = agora;
        if (pego < 0) pontos = novos.OrderBy(p => p.T).Select(p => new Ponto(p.T, p.P)).ToList();
        InvalidateVisual();
    }

    public double? Agora { set { agora = value; InvalidateVisual(); } }

    double X(double t) => Area.Left + (Math.Clamp(t, TMin, TMax) - TMin) / (TMax - TMin) * Area.Width;
    Point Lugar(Ponto p) => new(X(p.T), Area.Bottom - Math.Clamp(p.P, 0, 100) / 100 * Area.Height);

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (ActualWidth < 60) return;
        var a = Area;
        Eixos(dc, "100%", "50%", "0%", $"{TMin:0} °C", $"{TMax:0} °C");
        if (pontos.Count == 0) return;
        if (agora is double t)
        {
            double x = X(t);
            dc.DrawLine(new Pen(K.P.Apagado, 1) { DashStyle = new DashStyle(new double[] { 3, 4 }, 0) }, new Point(x, a.Top), new Point(x, a.Bottom));
            var texto = this.Texto($"agora, {t:0} °C", 13, K.P.Secundario);
            dc.DrawText(texto, new Point(x + 6 + texto.Width > a.Right ? x - 6 - texto.Width : x + 6, Curvas.Avaliar(pontos, t) < 50 ? a.Top + 2 : a.Bottom - texto.Height - 2));
        }
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(a.Left, Lugar(pontos[0]).Y), false, false);
            foreach (var p in pontos) c.LineTo(Lugar(p), true, true);
            c.LineTo(new Point(a.Right, Lugar(pontos[^1]).Y), true, true);
        }
        g.Freeze();
        dc.DrawGeometry(null, new Pen(cor, 2) { LineJoin = PenLineJoin.Round }, g);
        if (Editavel) foreach (var p in pontos) dc.DrawEllipse(cor, new Pen(K.P.Sup, 2), Lugar(p), 7, 7);
    }
}
