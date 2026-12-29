using System.IO;
using System.Windows.Media.Imaging;
using SetupHub.Janela.Kit;
using Xunit;

namespace SetupHub.Testes;

public sealed class IconeArquivoTestes
{
    [Fact]
    public async Task Varios_icones_pedidos_juntos_chegam_todos()
    {
        var pasta = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var programas = new[] { "notepad", "cmd", "mspaint", "regedt32", "taskmgr", "calc", "charmap", "msinfo32", "dxdiag", "cleanmgr", "control", "mmc", "write", "osk" }
            .Select(n => Path.Combine(pasta, n + ".exe")).Where(File.Exists).ToList();
        BitmapSource?[] icones = await Task.WhenAll(programas.Select(p => IconeArquivo.Ler(p)));
        Assert.Empty(programas.Where((_, i) => icones[i] is null));
    }

    [Fact]
    public async Task Icone_maior_vem_no_tamanho_pedido()
    {
        var icone = await IconeArquivo.Ler(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"), 112);
        Assert.Equal(112, icone!.PixelWidth);
    }
}
