using System.IO;
using System.Text;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class ArquivoInteiroTestes : IDisposable
{
    readonly string pasta = Path.Combine(Path.GetTempPath(), "SetupHub.Testes", Guid.NewGuid().ToString("N"));

    public ArquivoInteiroTestes() => Directory.CreateDirectory(pasta);

    public void Dispose() => Directory.Delete(pasta, true);

    string Arquivo(string nome) => Path.Combine(pasta, nome);

    [Fact]
    public void Grava_arquivo_novo()
    {
        ArquivoInteiro.Gravar(Arquivo("a.json"), "{\"nome\":\"ventoinha\"}");
        Assert.Equal("{\"nome\":\"ventoinha\"}", File.ReadAllText(Arquivo("a.json")));
        Assert.False(File.Exists(Arquivo("a.json.tmp")));
    }

    [Fact]
    public void Substitui_o_existente_por_inteiro()
    {
        File.WriteAllText(Arquivo("a.json"), new string('x', 10_000));
        ArquivoInteiro.Gravar(Arquivo("a.json"), "curto");
        Assert.Equal("curto", File.ReadAllText(Arquivo("a.json")));
        Assert.False(File.Exists(Arquivo("a.json.tmp")));
    }

    [Fact]
    public void Sem_codificacao_grava_utf8_sem_marca_e_com_ela_quando_pedido()
    {
        ArquivoInteiro.Gravar(Arquivo("sem.txt"), "ação");
        ArquivoInteiro.Gravar(Arquivo("com.txt"), "ação", Encoding.UTF8);
        Assert.Equal(Encoding.UTF8.GetBytes("ação"), File.ReadAllBytes(Arquivo("sem.txt")));
        Assert.Equal(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("ação")), File.ReadAllBytes(Arquivo("com.txt")));
    }

    [Fact]
    public void Pasta_inexistente_falha_sem_deixar_provisorio()
    {
        var caminho = Path.Combine(pasta, "nao-existe", "a.json");
        Assert.ThrowsAny<IOException>(() => ArquivoInteiro.Gravar(caminho, "x"));
        Assert.False(File.Exists(caminho + ".tmp"));
    }

    [Fact]
    public void Destino_preso_mantem_o_original_e_apaga_o_provisorio()
    {
        File.WriteAllText(Arquivo("a.json"), "original");
        using (new FileStream(Arquivo("a.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<Exception>(() => ArquivoInteiro.Gravar(Arquivo("a.json"), "novo"));
        Assert.Equal("original", File.ReadAllText(Arquivo("a.json")));
        Assert.False(File.Exists(Arquivo("a.json.tmp")));
    }

    [Fact]
    public void Gravacoes_ao_mesmo_tempo_terminam_com_um_texto_inteiro()
    {
        var textos = Enumerable.Range(0, 16).Select(i => new string((char)('a' + i), 200_000)).ToArray();
        Parallel.ForEach(textos, t => ArquivoInteiro.Gravar(Arquivo("a.json"), t));
        Assert.Contains(File.ReadAllText(Arquivo("a.json")), textos);
        Assert.False(File.Exists(Arquivo("a.json.tmp")));
    }
}
