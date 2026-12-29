using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace SetupHub.Janela.Kit;

static class IconeArquivo
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Info
    {
        public IntPtr Alca;
        public int Indice;
        public uint Atributos;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string? Nome;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string? Tipo;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfoW(string arquivo, uint atributos, out Info info, uint tamanho, uint opcoes);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint PrivateExtractIconsW(string arquivo, int indice, int largura, int altura, out IntPtr alca, out uint id, uint quantos, uint opcoes);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr alca);

    const uint Icone = 0x00000100;
    const int LadoComum = 32;

    static readonly SemaphoreSlim vez = new(1);

    // O Windows só garante o ícone em linha de execução STA; as do pool são MTA, e pedidos juntos voltam vazios.
    public static async Task<BitmapSource?> Ler(string arquivo, int lado = LadoComum)
    {
        await vez.WaitAsync();
        try
        {
            var fim = new TaskCompletionSource<BitmapSource?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var leitura = new Thread(() =>
            {
                try { fim.SetResult(Abrir(arquivo, lado)); }
                catch (Exception e) { fim.SetException(e); }
            }) { IsBackground = true };
            leitura.SetApartmentState(ApartmentState.STA);
            leitura.Start();
            return await fim.Task;
        }
        finally { vez.Release(); }
    }

    static BitmapSource? Abrir(string arquivo, int lado)
    {
        if (!File.Exists(arquivo)) return null;
        if (lado > LadoComum && PrivateExtractIconsW(arquivo, 0, lado, lado, out var maior, out _, 1, 0) == 1 && maior != IntPtr.Zero) return Imagem(maior, lado);
        if (SHGetFileInfoW(arquivo, 0, out var info, (uint)Marshal.SizeOf<Info>(), Icone) == IntPtr.Zero || info.Alca == IntPtr.Zero) return null;
        return Imagem(info.Alca, LadoComum);
    }

    static BitmapSource? Imagem(IntPtr alca, int lado)
    {
        try
        {
            var imagem = Imaging.CreateBitmapSourceFromHIcon(alca, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(lado, lado));
            imagem.Freeze();
            return imagem;
        }
        catch { return null; }
        finally { DestroyIcon(alca); }
    }
}
