using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

sealed class AdicionarJogo
{
    public readonly Grid Raiz;
    readonly Action<string> adicionado;
    readonly Action fechar;
    readonly TextBlock situacao;
    readonly StackPanel lista = new();
    readonly CancellationTokenSource cancelar = new();

    public AdicionarJogo(Action<string> adicionado, Action fechar)
    {
        this.adicionado = adicionado;
        this.fechar = fechar;
        var P = K.P;
        situacao = K.Nota("Procurando nos discos deste PC…", 13);
        var rolagem = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0), Margin = new Thickness(0, 14, 0, 14) };
        var escolher = Botao.Contorno("Escolher arquivo", () => _ = Escolher(), 36);
        escolher.Width = 160;
        var sair = Botao.Contorno("Fechar", Fechar, 36);
        sair.Width = 110;
        var botoes = K.Grade("auto * auto", 8, escolher, new Border(), sair);

        var cartao = new Grid();
        cartao.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cartao.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cartao.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var cabecalho = K.Col(2, K.T("Adicionar jogo", 22, P.Texto, FontWeights.SemiBold), situacao);
        Grid.SetRow(rolagem, 1); Grid.SetRow(botoes, 2);
        cartao.Children.Add(cabecalho); cartao.Children.Add(rolagem); cartao.Children.Add(botoes);
        var moldura = new Border
        {
            Background = P.Painel, BorderBrush = P.BordaForte, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(P.RaioCartao),
            Padding = new Thickness(24, 20, 24, 18), Width = 640, VerticalAlignment = VerticalAlignment.Center, Child = cartao,
        };
        Raiz = new Grid { Background = new SolidColorBrush(Color.FromArgb(0xB4, 0, 0, 0)), Children = { moldura } };
        Raiz.SizeChanged += (_, e) => moldura.MaxHeight = Math.Max(300, e.NewSize.Height - 96);
        _ = Procurar();
    }

    async Task Procurar()
    {
        List<JogoNoDisco> achados;
        try
        {
            achados = await Task.Factory.StartNew(() =>
            {
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                return BuscaDeJogos.Procurar(cancelar.Token);
            }, cancelar.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e)
        {
            RegistroJanela.Erro("Procurar jogos nos discos", e);
            situacao.Text = $"A busca falhou: {e.Message} O jogo ainda pode ser adicionado por \"Escolher arquivo\".";
            return;
        }
        var novos = achados.Where(j => !AcoesJogos.NaLista(j.Executavel)).ToList();
        situacao.Text = novos.Count > 0 ? "Jogos encontrados neste PC e ainda fora da lista. Os demais são adicionados por \"Escolher arquivo\"."
            : achados.Count > 0 ? "Todos os jogos encontrados neste PC já estão na lista. Os demais são adicionados por \"Escolher arquivo\"."
            : "Nenhum jogo reconhecido neste PC. O jogo pode ser adicionado por \"Escolher arquivo\".";
        foreach (var j in novos) lista.Children.Add(Linha(j));
    }

    UIElement Linha(JogoNoDisco j)
    {
        var P = K.P;
        var nome = K.T(j.Nome, 14, P.Texto, FontWeights.SemiBold);
        var caminho = K.T(j.Executavel, 12, P.Apagado);
        nome.TextWrapping = caminho.TextWrapping = TextWrapping.NoWrap;
        nome.TextTrimming = caminho.TextTrimming = TextTrimming.CharacterEllipsis;
        var texto = K.Col(1, nome, caminho);
        texto.VerticalAlignment = VerticalAlignment.Center;
        texto.ToolTip = j.Executavel;
        var icone = new Image { Width = P.E(28), Height = P.E(28), Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
        _ = PorIcone(icone, j.Executavel);
        Botao adicionar = null!;
        adicionar = Botao.Contorno("Adicionar", () => _ = Adicionar(j, adicionar), 32);
        adicionar.Width = 110; adicionar.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Height = P.E(54), BorderBrush = P.Linha, BorderThickness = new Thickness(0, 0, 0, 1), Child = K.Grade("auto * auto", 12, icone, texto, adicionar) };
    }

    static async Task PorIcone(Image imagem, string arquivo)
    {
        try { imagem.Source = await Task.Run(() => IconeArquivo.Ler(arquivo)); }
        catch (Exception e) { RegistroJanela.Erro("Ícone de " + arquivo, e); }
    }

    async Task Adicionar(JogoNoDisco j, Botao botao)
    {
        botao.IsEnabled = false;
        if (await AcoesJogos.Adicionar(j.Executavel, j.Nome)) { botao.TextoBotao = "Adicionado"; adicionado(j.Executavel); }
        else botao.IsEnabled = true;
    }

    async Task Escolher()
    {
        if (await AcoesJogos.EscolherArquivo() is not string exe) return;
        adicionado(exe);
        Fechar();
    }

    void Fechar() { cancelar.Cancel(); fechar(); }
}
