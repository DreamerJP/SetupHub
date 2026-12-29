using System.Windows;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

sealed class Assistente
{
    public readonly Cartao Cartao;
    readonly System.Windows.Controls.TextBlock texto;
    readonly Barra barra;
    readonly Botao botao;
    readonly string tarefa;

    public Assistente(string titulo, string efeito, string tarefa, Func<Task> iniciar)
    {
        this.tarefa = tarefa;
        texto = K.Nota(efeito, 14, K.P.Secundario);
        barra = new Barra(K.P.Texto) { Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
        botao = Botao.Contorno("Iniciar", () => _ = App.Lig.Estado?.Tarefa is { Rodando: true } ? Tela.Fazer("tarefa.cancelar", null, "Cancelamento solicitado. O ajuste anterior será restaurado.") : iniciar(), K.P.L(110));
        var linha = K.Grade("* auto", 20, K.Col(3, K.Titulo(titulo), texto, barra), botao);
        linha.Margin = new Thickness(0, 12, 0, 6);
        Cartao = new Cartao((UIElement?)null, null, linha);
    }

    public void Estado(Tarefa? t)
    {
        bool minha = t?.Nome.Contains(tarefa) == true, rodando = minha && t!.Rodando;
        botao.Texto = rodando ? "Cancelar" : "Iniciar";
        botao.IsEnabled = rodando || t is not { Rodando: true };
        barra.Visivel(rodando);
        if (!minha) return;
        if (rodando) { barra.Valor(t!.Progresso); texto.Text = $"{t.Progresso * 100:0}%. {t.Etapa}"; }
        else if (t!.Resultado is { } r) texto.Text = r;
    }
}
