using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware;

// O PawnIO pode ficar com o serviço registrado e "rodando" sem o dispositivo dele, como sobra de uma desinstalação.
// Nesse estado a biblioteca de sensores lê processador e chip da placa-mãe zerados sem acusar erro; por isso vale
// a abertura do dispositivo, não o estado do serviço.
static class AcessoHardware
{
    const string Dispositivo = @"\\?\GLOBALROOT\Device\PawnIO";
    const int ArquivoNaoEncontrado = 2, CaminhoNaoEncontrado = 3;

    public static string Instalador => Path.Combine(Caminhos.Kits, "PawnIO_setup.exe");

    public static bool ServicoRegistrado()
    {
        try { using var s = new ServiceController("PawnIO"); return s.Status != 0; }
        catch { return false; }
    }

    // Abre sem pedir leitura nem escrita: só "não encontrado" conta como ausente; acesso negado é dispositivo presente.
    public static bool Presente()
    {
        var h = CreateFileW(Dispositivo, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (h != new IntPtr(-1)) { CloseHandle(h); return true; }
        int erro = Marshal.GetLastWin32Error();
        return erro is not (ArquivoNaoEncontrado or CaminhoNaoEncontrado);
    }

    // Devolve o código de saída do instalador do PawnIO; -1 se passou do tempo, -2 se o instalador não existe.
    public static int Instalar(string instalador, int msLimite)
    {
        if (!File.Exists(instalador)) return -2;
        using var p = Process.Start(new ProcessStartInfo(instalador, "-install -silent") { UseShellExecute = false, CreateNoWindow = true })!;
        if (!p.WaitForExit(msLimite)) { try { p.Kill(true); } catch { } return -1; }
        return p.ExitCode;
    }

    public static string DescreverCodigo(int codigo) => codigo switch
    {
        -1 => "o instalador do PawnIO passou do tempo",
        -2 => "o instalador do PawnIO não está na pasta do SetupHub",
        -3 => "o serviço está sem privilégio de administrador",
        -4 => "o instalador do PawnIO não abriu",
        _ => $"o instalador do PawnIO terminou com código {codigo}",
    };

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateFileW(string nome, uint acesso, uint compartilhar, IntPtr seguranca, uint criacao, uint atributos, IntPtr modelo);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
}
