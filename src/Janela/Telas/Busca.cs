using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

sealed class Busca : Border
{
    readonly TextBox caixa;
    readonly Popup lista;
    readonly StackPanel itens = new();
    readonly TextBlock resposta;
    readonly ScrollViewer rolagem;
    readonly Action<Ajuste> ir;
    List<Action> acoes = new();
    int marcado;

    public Busca(Action<Ajuste> ir)
    {
        this.ir = ir;
        var P = K.P;
        caixa = new TextBox
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = P.Texto, CaretBrush = P.Texto, FontFamily = P.Corpo, FontSize = P.F(15),
            VerticalContentAlignment = VerticalAlignment.Center, SelectionBrush = P.Cpu, FocusVisualStyle = null, Padding = new Thickness(0),
        };
        var dica = K.T("Ajuste ou comando", 15, P.Apagado);
        dica.IsHitTestVisible = false; dica.Margin = new Thickness(3, 0, 0, 0);
        Child = K.Grade("auto *", 8, K.Icone("M10.5 4a6.5 6.5 0 1 0 0 13 6.5 6.5 0 0 0 0-13zM15.5 15.5 20 20", 15, P.Apagado, 2), new Grid { Children = { dica, caixa } });
        Height = P.E(36); Padding = new Thickness(11, 0, 8, 0); CornerRadius = new CornerRadius(Paleta.Raio); VerticalAlignment = VerticalAlignment.Center;
        Background = P.Poco; BorderBrush = P.Borda; BorderThickness = new Thickness(1); ToolTip = "Ctrl K";
        resposta = K.Nota("", 13, P.Texto);
        resposta.FontFamily = new FontFamily("Consolas"); resposta.Margin = new Thickness(8);
        rolagem = new ScrollViewer { MaxHeight = 400, MaxWidth = 640, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        lista = K.Suspenso(this, rolagem);
        caixa.GotKeyboardFocus += (_, _) => { BorderBrush = P.Texto; if (caixa.Text.Length > 0) Procurar(); };
        caixa.LostKeyboardFocus += (_, _) => BorderBrush = P.Borda;
        caixa.TextChanged += (_, _) => { dica.Visivel(caixa.Text.Length == 0); Procurar(); };
        caixa.PreviewKeyDown += Tecla;
    }

    public void Focar() { caixa.Focus(); caixa.SelectAll(); }

    void Tecla(object s, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: caixa.Text = ""; lista.IsOpen = false; break;
            case Key.Down or Key.Up when acoes.Count > 0: Marcar((marcado + (e.Key == Key.Down ? 1 : acoes.Count - 1)) % acoes.Count); break;
            case Key.Enter when acoes.Count > 0: acoes[marcado](); break;
            default: return;
        }
        e.Handled = true;
    }

    void Marcar(int i)
    {
        marcado = i;
        for (int k = 0; k < itens.Children.Count; k++) ((Botao)itens.Children[k]).Fundo = k == i ? K.P.Borda : Brushes.Transparent;
    }

    static string Simples(string s) =>
        new(s.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).Select(char.ToLowerInvariant).ToArray());

    void Procurar()
    {
        var texto = caixa.Text.Trim();
        itens.Children.Clear(); acoes = new();
        if (texto.Length == 0) { lista.IsOpen = false; return; }
        var palavras = Simples(texto).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var achados = Ajuste.Todos.Where(a => a.Existe(App.Lig.Faixas))
            .Select(a => (a, alvo: Simples(a.Nome + " " + Painel.NomeDe(a.Tela))))
            .Where(x => palavras.All(x.alvo.Contains)).OrderByDescending(x => x.alvo.StartsWith(palavras[0])).Take(7);
        foreach (var (a, _) in achados) Item(a.Nome, Painel.NomeDe(a.Tela), () => { Limpar(); ir(a); });
        Item("Executar comando", texto, () => _ = Executar(texto));
        Marcar(0);
        rolagem.Content = itens;
        ((Border)lista.Child).MinWidth = ActualWidth;
        lista.IsOpen = true;
    }

    void Item(string nome, string sub, Action acao)
    {
        var b = new Botao { Focusable = false, CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 6, 14, 6), Sobre = K.P.Borda, Child = K.Col(1, K.T(nome), K.T(sub, 13, K.P.Secundario)) };
        b.Clique += acao;
        itens.Children.Add(b);
        acoes.Add(acao);
    }

    void Limpar() { caixa.Text = ""; lista.IsOpen = false; Keyboard.ClearFocus(); }

    async Task Executar(string linha)
    {
        if (linha.StartsWith(Produto.Comando + " ", StringComparison.OrdinalIgnoreCase)) linha = linha[(Produto.Comando.Length + 1)..];
        if (Interprete.ProcurarAtualizacoes(Interprete.Palavras(linha))) { Limpar(); await Atualizador.Procurar(true); return; }
        acoes.Clear();
        Responder("Executando", K.P.Apagado);
        var (codigo, saida) = await App.Lig.Comando(linha);
        if (codigo == 0) caixa.Text = "";
        Responder(saida.Length > 0 ? saida : codigo == 0 ? "Comando executado." : "Comando recusado.", codigo == 0 ? K.P.Texto : K.P.Morno);
    }

    void Responder(string texto, Brush cor)
    {
        resposta.Text = texto; resposta.Foreground = cor;
        rolagem.Content = resposta;
        lista.IsOpen = true;
    }
}
