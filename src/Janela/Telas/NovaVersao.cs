using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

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
        var data = v.Data == default ? "" : $"publicada em {v.Data:dd/MM/yyyy}, ";
        situacao = K.T("", 13, P.Secundario);
        barra = new Barra(P.Cpu) { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
        pular = Botao.Contorno("Pular esta versão", () => { Atualizador.Pular(v.Versao); fechar(); });
        depois = Botao.Contorno("Depois", Depois);
        atualizar = Botao.Cheio("Atualizar agora", () => _ = Atualizar());
        var andamento = K.Col(0, situacao, barra);
        andamento.VerticalAlignment = VerticalAlignment.Center;
        Raiz = Dialogo.Montar($"{Produto.Nome} {v.Versao}", K.T($"{data}versão instalada: {Produto.Versao}", 14, P.Apagado), Notas(v), K.Grade("* auto", 16, andamento, K.Lin(8, pular, depois, atualizar)), 760);
    }

    static UIElement Notas(VersaoNova v)
    {
        static StackPanel Texto(string notas) => TextoFormatado.Montar(notas.Trim().Length > 0 ? notas : "Esta versão não tem notas.");
        if (v.Anteriores.Count == 0) return Texto(v.Notas);
        var P = K.P;
        var todas = new StackPanel();
        foreach (var n in v.Anteriores.Prepend(new NotasDeVersao(v.Versao, v.Data, v.Notas)))
        {
            if (todas.Children.Count > 0) todas.Children.Add(new Border { Height = 1, Background = P.Linha, Margin = new Thickness(0, P.E(18), 0, P.E(18)) });
            var data = n.Data == default ? "" : $"publicada em {n.Data:dd/MM/yyyy}";
            var cabecalho = K.Grade("auto *", 10, K.T($"Versão {n.Versao}", 20, P.Texto, FontWeights.SemiBold), K.T(data, 14, P.Apagado));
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
        depois.Texto = "Cancelar";
        barra.Visibility = Visibility.Visible;
        barra.Valor(0);
        situacao.Text = "Baixando";
        baixando = new CancellationTokenSource();
        try
        {
            var arquivo = await Lancamentos.Baixar(v, Atualizador.Pasta, Progresso, baixando.Token);
            situacao.Text = "Arquivo conferido. Abrindo o instalador.";
            baixando = null;
            if (!Atualizador.Instalar(arquivo)) { Voltar("Atualização cancelada na permissão do Windows."); return; }
            // Aberta, a janela religaria o serviço que o instalador para, e a pasta do programa ficaria presa.
            App.FecharJanela();
        }
        catch (OperationCanceledException) { Voltar("Download cancelado."); }
        catch (Exception e) when (e is HttpRequestException or ErroSetupHub or IOException or UnauthorizedAccessException)
        {
            RegistroJanela.Erro("Baixar a versão nova", e);
            Voltar("Falha no download: " + e.Message);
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
        depois.Texto = "Depois";
    }
}
