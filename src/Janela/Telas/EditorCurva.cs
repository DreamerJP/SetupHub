using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

sealed class EditorCurva
{
    const int Quantos = 5;
    public readonly Pilha Raiz;
    readonly GraficoCurva grafico;
    readonly Grid campos;
    readonly List<(CampoNum t, CampoNum p)> pontos = new();
    List<Ponto> atual = new();
    public event Action<List<Ponto>>? Mudou;

    public EditorCurva(Brush cor)
    {
        grafico = new GraficoCurva(cor);
        grafico.Mudou += Avisar;
        campos = new Grid { Margin = new Thickness(0, 8, 0, 10) };
        campos.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(K.P.L(34)) });
        campos.RowDefinitions.Add(new RowDefinition()); campos.RowDefinitions.Add(new RowDefinition());
        void Por(FrameworkElement e, int linha, int coluna) { Grid.SetRow(e, linha); Grid.SetColumn(e, coluna); campos.Children.Add(e); }
        Por(K.T("°C", 14, K.P.Apagado), 0, 0);
        Por(K.T("%", 14, K.P.Apagado), 1, 0);
        for (int i = 0; i < Quantos; i++)
        {
            campos.ColumnDefinitions.Add(new ColumnDefinition());
            var t = new CampoNum("", double.NaN) { AceitaVazio = false, Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 6) };
            var p = new CampoNum("", double.NaN) { AceitaVazio = false, Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0) };
            int k = i;
            t.Confirmou += v => Ponto(k, v, null);
            p.Confirmou += v => Ponto(k, null, v);
            pontos.Add((t, p));
            Por(t, 0, i + 1); Por(p, 1, i + 1);
        }
        Raiz = new Pilha(0, Pilha.Cresce(grafico), campos);
    }

    void Avisar(List<Ponto> nova) => Mudou?.Invoke(nova.OrderBy(x => x.T).ToList());

    void Ponto(int i, double? t, double? p)
    {
        var nova = atual.Select(x => new Ponto(x.T, x.P)).ToList();
        if (i >= nova.Count) return;
        if (t is double tt) nova[i].T = Math.Clamp(tt, 0, 100);
        if (p is double pp) nova[i].P = Math.Clamp(pp, 0, 100);
        Avisar(nova);
    }

    // Nula quando as peças selecionadas têm curvas diferentes: não há o que mostrar nem o que arrastar.
    public void Mostrar(List<Ponto>? curva, double? agora, bool editavel)
    {
        atual = curva ?? new();
        grafico.Editavel = editavel && curva is not null;
        grafico.Mostrar(atual, agora);
        campos.Visivel(editavel);
        if (!editavel) return;
        for (int i = 0; i < Quantos; i++)
        {
            var x = atual.ElementAtOrDefault(i);
            pontos[i].t.Definir(x?.T); pontos[i].p.Definir(x?.P);
            pontos[i].t.IsEnabled = pontos[i].p.IsEnabled = x is not null;
        }
    }

    public double? Agora { set => grafico.Agora = value; }
}
