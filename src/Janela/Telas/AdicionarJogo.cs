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
    readonly StackPanel lista = new() { Visibility = Visibility.Collapsed };
    readonly CancellationTokenSource cancelar = new();

    public AdicionarJogo(Action<string> adicionado, Action fechar)
    {
        this.adicionado = adicionado;
        this.fechar = fechar;
        situacao = K.Nota("Procurando nos discos deste PC", 14);
        var botoes = K.Grade("auto * auto", 8, Botao.Contorno("Escolher arquivo", () => _ = Escolher()), null, Botao.Contorno("Fechar", Fechar));
        Raiz = Dialogo.Montar("Adicionar jogo", situacao, lista, botoes, 640);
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
        lista.Visivel(novos.Count > 0);
    }

    UIElement Linha(JogoNoDisco j)
    {
        var P = K.P;
        var caminho = K.T(j.Executavel, 13, P.Apagado);
        var texto = K.Col(1, K.T(j.Nome, 15, P.Texto, FontWeights.Medium), caminho);
        texto.VerticalAlignment = VerticalAlignment.Center;
        texto.ToolTip = j.Executavel;
        var icone = new Image { Width = 28, Height = 28, VerticalAlignment = VerticalAlignment.Center };
        _ = PorIcone(icone, j.Executavel);
        Botao adicionar = null!;
        adicionar = Botao.Contorno("Adicionar", () => _ = Adicionar(j, adicionar), P.L(110));
        return new Border { Height = P.E(54), BorderBrush = P.Linha, BorderThickness = new Thickness(0, lista.Children.Count > 0 ? 1 : 0, 0, 0), Child = K.Grade("auto * auto", 12, icone, texto, adicionar) };
    }

    public static async Task PorIcone(Image imagem, string arquivo, int lado = 32)
    {
        try { imagem.Source = await IconeArquivo.Ler(arquivo, lado); }
        catch (Exception e) { RegistroJanela.Erro("Ícone de " + arquivo, e); }
    }

    async Task Adicionar(JogoNoDisco j, Botao botao)
    {
        botao.IsEnabled = false;
        if (await AcoesJogos.Adicionar(j.Executavel, j.Nome)) { botao.Texto = "Adicionado"; adicionado(j.Executavel); }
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
