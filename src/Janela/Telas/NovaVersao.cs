using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

// Por cima da janela inteira, até a pessoa decidir.
sealed class NovaVersao
{
    public readonly Grid Raiz;
    readonly VersaoNova v;
    readonly Action fechar;
    readonly Botao atualizar, depois, pular;
    readonly Barra barra;
    readonly TextBlock situacao;
    CancellationTokenSource? baixando;
    int ultimoPorcento = -1;

    public NovaVersao(VersaoNova v, Action fechar)
    {
        this.v = v;
        this.fechar = fechar;
        var P = K.P;
        var titulo = K.T($"{Produto.Nome} {v.Versao}", 22, P.Texto, FontWeights.SemiBold);
        var data = v.Data == default ? "" : $"Publicada em {v.Data:dd/MM/yyyy} · ";
        var subtitulo = K.T($"{data}instalada agora: {Produto.Versao}", 13, P.Apagado);
        var cabecalho = K.Col(2, titulo, subtitulo);

        var notas = Notas(v);
        var rolagem = new ScrollViewer { Content = notas, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0) };

        situacao = K.T("", 13, P.Secundario);
        barra = new Barra(P.Cpu, 4) { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
        pular = Botao.Contorno("Pular esta versão", () => { Atualizador.Pular(v.Versao); fechar(); }, 36);
        pular.Width = 160;
        depois = Botao.Contorno("Depois", Depois, 36);
        depois.Width = 110;
        atualizar = Botao.Cheio("Atualizar agora", () => _ = Atualizar(), 36);
        atualizar.Width = 170;
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        depois.Margin = atualizar.Margin = new Thickness(8, 0, 0, 0);
        botoes.Children.Add(pular); botoes.Children.Add(depois); botoes.Children.Add(atualizar);
        var andamento = K.Col(0, situacao, barra);
        andamento.VerticalAlignment = VerticalAlignment.Center;
        var acoes = K.Grade("* auto", 16, andamento, botoes);

        var cartao = new Grid();
        cartao.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cartao.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cartao.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cartao.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        UIElement Linha(int linha, UIElement e) { Grid.SetRow(e, linha); cartao.Children.Add(e); return e; }
        Linha(0, cabecalho);
        Linha(1, new Border { Height = 1, Background = P.Linha, Margin = new Thickness(0, 14, 0, 14) });
        Linha(2, rolagem);
        Linha(3, new Border { BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 14, 0, 0), Margin = new Thickness(0, 14, 0, 0), Child = acoes });

        var moldura = new Border
        {
            Background = P.Painel, BorderBrush = P.BordaForte, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(P.RaioCartao),
            Padding = new Thickness(24, 20, 24, 18), MaxWidth = 760, VerticalAlignment = VerticalAlignment.Center, Child = cartao,
        };
        Raiz = new Grid { Background = new SolidColorBrush(Color.FromArgb(0xB4, 0, 0, 0)), Children = { moldura } };
        Raiz.SizeChanged += (_, e) => moldura.MaxHeight = Math.Max(300, e.NewSize.Height - 96);
    }

    static UIElement Notas(VersaoNova v)
    {
        static StackPanel Texto(string notas) => TextoFormatado.Montar(notas.Trim().Length > 0 ? notas : "Esta versão não tem notas.");
        if (v.Anteriores.Count == 0) return Texto(v.Notas);
        var P = K.P;
        var todas = new StackPanel();
        foreach (var n in v.Anteriores.Prepend(new NotasDeVersao(v.Versao, v.Data, v.Notas)))
        {
            if (todas.Children.Count > 0) todas.Children.Add(new Border { Height = 1, Background = P.BordaForte, Margin = new Thickness(0, P.E(18), 0, P.E(18)) });
            var data = n.Data == default ? "" : $"publicada em {n.Data:dd/MM/yyyy}";
            var cabecalho = K.Grade("auto *", 10, K.T($"Versão {n.Versao}", 20, P.Texto, FontWeights.SemiBold), K.T(data, 13, P.Apagado));
            ((TextBlock)cabecalho.Children[1]).VerticalAlignment = VerticalAlignment.Bottom;
            cabecalho.Margin = new Thickness(0, 0, 0, P.E(10));
            todas.Children.Add(cabecalho);
            todas.Children.Add(Texto(n.Notas));
        }
        return todas;
    }

    void Depois()
    {
        if (baixando is not null) { baixando.Cancel(); return; }
        fechar();
    }

    async Task Atualizar()
    {
        atualizar.IsEnabled = pular.IsEnabled = false;
        depois.TextoBotao = "Cancelar";
        barra.Visibility = Visibility.Visible;
        barra.Valor(0);
        situacao.Text = "Baixando…";
        baixando = new CancellationTokenSource();
        try
        {
            var arquivo = await Lancamentos.Baixar(v, Atualizador.Pasta, Progresso, baixando.Token);
            situacao.Text = "Arquivo conferido. Abrindo o instalador…";
            baixando = null;
            if (!Atualizador.Instalar(arquivo)) { Voltar("Atualização cancelada na permissão do Windows."); return; }
            // Aberta, a janela religaria o serviço que o instalador para, e a pasta do programa ficaria presa.
            App.FecharJanela();
        }
        catch (OperationCanceledException) { Voltar("Download cancelado."); }
        catch (Exception e) when (e is HttpRequestException or ErroSetupHub or IOException or UnauthorizedAccessException)
        {
            RegistroJanela.Erro("Baixar a versão nova", e);
            Voltar("Não deu para baixar: " + e.Message);
        }
    }

    void Progresso(long lidos, long total)
    {
        int porcento = total > 0 ? (int)(lidos * 100 / total) : -1;
        if (porcento == ultimoPorcento) return;
        ultimoPorcento = porcento;
        App.Interface(() =>
        {
            barra.Valor(total > 0 ? (double)lidos / total : null);
            situacao.Text = total > 0 ? $"Baixando: {lidos / 1048576} de {total / 1048576} MB" : $"Baixando: {lidos / 1048576} MB";
        });
    }

    void Voltar(string texto)
    {
        baixando = null;
        ultimoPorcento = -1;
        situacao.Text = texto;
        barra.Visibility = Visibility.Collapsed;
        atualizar.IsEnabled = pular.IsEnabled = depois.IsEnabled = true;
        depois.TextoBotao = "Depois";
    }
}
