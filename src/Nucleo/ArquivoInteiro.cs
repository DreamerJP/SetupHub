using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace SetupHub.Nucleo;

// Para arquivo que não pode ficar pela metade. O Windows segura o conteúdo na memória e grava depois; se o PC
// desliga antes, a troca de nome já feita deixa o arquivo com o tamanho certo e só zeros dentro. Por isso o
// conteúdo vai inteiro para o provisório, é forçado até o disco, e só então a troca, também forçada, acontece.
public static class ArquivoInteiro
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool MoveFileExW(string de, string para, uint opcoes);

    const uint SubstituirExistente = 0x1, EsperarODisco = 0x8;

    // Um provisório por arquivo, com nome fixo: dois gravando ao mesmo tempo dividiriam o mesmo provisório.
    static readonly object trava = new();

    public static void Gravar(string caminho, string texto, Encoding? codificacao = null)
    {
        var c = codificacao ?? new UTF8Encoding(false);
        var provisorio = caminho + ".tmp";
        lock (trava)
        {
            try
            {
                using (var f = new FileStream(provisorio, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    f.Write(c.GetPreamble());
                    f.Write(c.GetBytes(texto));
                    f.Flush(true);
                }
                if (!MoveFileExW(provisorio, caminho, SubstituirExistente | EsperarODisco)) throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
            catch
            {
                try { File.Delete(provisorio); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                throw;
            }
        }
    }
}
