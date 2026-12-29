using System.Windows;
using SetupHub.Janela.Kit;

namespace SetupHub.Janela.Telas;

sealed class TelaComErro : Tela
{
    readonly string motivo;
    public TelaComErro(string motivo) => this.motivo = motivo;
    protected override FrameworkElement Montar() => new Pilha(8, K.Titulo("Esta tela não abriu"), K.Nota(motivo, 15, P.Secundario), K.Nota("Detalhes registrados no arquivo erros.txt, na pasta do SetupHub do usuário."));
}
