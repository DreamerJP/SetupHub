using System.IO;
using System.Text;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class BuscaDeJogosTestes : IDisposable
{
    readonly string raiz = Path.Combine(Path.GetTempPath(), "SetupHub.Testes", Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(raiz)) Directory.Delete(raiz, true); }

    string Criar(string caminho, byte[]? conteudo = null)
    {
        var a = Path.Combine(raiz, caminho);
        Directory.CreateDirectory(Path.GetDirectoryName(a)!);
        File.WriteAllBytes(a, conteudo ?? Array.Empty<byte>());
        return a;
    }

    List<JogoNoDisco> Procurar(params (string, string)[] instalados) => BuscaDeJogos.ProcurarEm(raiz, instalados.Select(i => (Path.Combine(raiz, i.Item1), i.Item2)).ToList());

    static byte[] Programa(string[] normais, string[] adiadas)
    {
        const int secao = 0x400, rva = 0x1000;
        var b = new byte[0x2000];
        void U16(int i, int v) => BitConverter.GetBytes((ushort)v).CopyTo(b, i);
        void U32(int i, int v) => BitConverter.GetBytes(v).CopyTo(b, i);
        U16(0, 0x5A4D); U32(60, 0x80); U32(0x80, 0x4550); U16(0x86, 1); U16(0x94, 240); U16(0x98, 0x20B);
        U32(0x98 + 112 + 8, rva); U32(0x98 + 112 + 104, rva + 0x400);
        int s = 0x98 + 240;
        U32(s + 8, 0x1000); U32(s + 12, rva); U32(s + 16, 0x1000); U32(s + 20, secao);
        int texto = 0x800;
        void Tabela(int inicio, int tamanho, int campo, string[] nomes)
        {
            for (int i = 0; i < nomes.Length; i++)
            {
                U32(secao + inicio + i * tamanho + campo, rva + texto);
                Encoding.ASCII.GetBytes(nomes[i]).CopyTo(b, secao + texto);
                texto += nomes[i].Length + 1;
            }
        }
        Tabela(0, 20, 12, normais); Tabela(0x400, 32, 4, adiadas);
        return b;
    }

    [Fact]
    public void Unity_usa_o_nome_que_o_jogo_traz()
    {
        Criar(@"A\Jogo.exe"); Criar(@"A\UnityPlayer.dll"); Criar(@"A\UnityCrashHandler64.exe"); Criar(@"A\Jogo_Data\app.info", "Estúdio\nNome do Jogo™"u8.ToArray());
        var j = Assert.Single(Procurar());
        Assert.Equal("Nome do Jogo", j.Nome);
        Assert.EndsWith(@"A\Jogo.exe", j.Executavel);
    }

    [Fact]
    public void Unreal_escolhe_o_programa_que_fica_aberto_e_o_nome_da_pasta()
    {
        Criar(@"Meu Jogo\Projeto.exe"); Criar(@"Meu Jogo\Engine\Binaries\Win64\EpicWebHelper.exe"); Criar(@"Meu Jogo\Engine\Binaries\Win64\Outro.exe");
        Criar(@"Meu Jogo\Projeto\Binaries\Win64\Projeto-Win64-Shipping.exe"); Criar(@"Meu Jogo\Projeto\Binaries\Win64\Projeto_BE.exe"); Criar(@"Meu Jogo\Projeto\Binaries\Win64\Extra.exe");
        var j = Assert.Single(Procurar());
        Assert.Equal("Meu Jogo", j.Nome);
        Assert.EndsWith("Projeto-Win64-Shipping.exe", j.Executavel);
    }

    [Fact]
    public void Pasta_de_nome_generico_da_lugar_a_de_cima()
    {
        Criar(@"Nome Certo\Live\Engine\x.txt"); Criar(@"Nome Certo\Live\P\Binaries\Win64\P-Win64-Shipping.exe");
        Assert.Equal("Nome Certo", Assert.Single(Procurar()).Nome);
    }

    [Fact]
    public void Nome_registrado_no_Windows_vale_so_para_pasta_de_um_jogo()
    {
        foreach (var n in new[] { "Um", "Dois" }) { Criar($@"Loja\{n}\{n}.exe"); Criar($@"Loja\{n}\{n}.pck"); }
        Assert.Equal(new[] { "Dois", "Um: Edição Final" }, Procurar(("Loja", "Loja de Jogos"), (@"Loja\Um", "Um: Edição Final")).Select(j => j.Nome));
    }

    [Theory]
    [InlineData("D3D12.dll", "XINPUT1_4.dll", true)]
    [InlineData("vulkan-1.dll", "steam_api64.dll", true)]
    [InlineData("d3d11.dll", "KERNEL32.dll", false)]
    [InlineData("USER32.dll", "XINPUT1_4.dll", false)]
    public void Outros_motores_sao_reconhecidos_pelas_bibliotecas(string normal, string adiada, bool jogo)
    {
        Criar(@"Pasta\Programa.exe", Programa(new[] { "KERNEL32.dll", normal }, new[] { adiada }));
        Assert.Equal(jogo ? 1 : 0, Procurar().Count);
    }

    [Fact]
    public void Arquivo_que_nao_e_programa_nao_derruba_a_busca()
    {
        Criar(@"A\vazio.exe"); Criar(@"A\lixo.exe", Enumerable.Repeat((byte)0xFF, 5000).ToArray());
        var cortado = Programa(new[] { "d3d11.dll" }, new[] { "xinput1_4.dll" }); Criar(@"A\cortado.exe", cortado[..0x300]);
        Assert.Empty(Procurar());
    }

    [Fact, Trait("Tipo", "Aceitacao")]
    public void Discos_deste_computador()
    {
        var t = System.Diagnostics.Stopwatch.StartNew();
        var jogos = BuscaDeJogos.Procurar();
        Assert.True(t.Elapsed.TotalSeconds < 60, $"{t.Elapsed.TotalSeconds:0.0} s");
        Assert.All(jogos, j => Assert.True(File.Exists(j.Executavel)));
    }
}
