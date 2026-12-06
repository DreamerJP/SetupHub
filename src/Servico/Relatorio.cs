using System.IO.Compression;
using SetupHub.Nucleo;

namespace SetupHub.Servico;

// Os arquivos que bastam para analisar um PC sem acesso a ele; o histórico de sensores fica de fora pelo tamanho.
static class Relatorio
{
    static string[] Arquivos =>
    [
        Caminhos.Registro, Caminhos.Registro + ".1", Caminhos.Erros, Caminhos.Config, Caminhos.EstadoMaquina,
        Caminhos.Faixas, Caminhos.Sistema, Caminhos.Bios, Path.Combine(Caminhos.Dados, "instalacao.txt"),
    ];

    public static byte[] Montar()
    {
        Registro.Descarregar();
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var caminho in Arquivos)
            {
                if (!File.Exists(caminho)) continue;
                using var origem = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var destino = zip.CreateEntry(Path.GetFileName(caminho), CompressionLevel.Optimal).Open();
                origem.CopyTo(destino);
            }
        return ms.ToArray();
    }
}
