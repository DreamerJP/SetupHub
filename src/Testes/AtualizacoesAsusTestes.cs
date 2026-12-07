using SetupHub.Janela.Agente;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class AtualizacoesAsusTestes
{
    // Trecho da resposta real do site da ASUS para a PRIME A520M-E, com as três BIOS mais recentes.
    const string Resposta = """
        {"Result":{"Count":29,"Obj":[{"Name":"BIOS","Count":1,"Files":[
          {"Version":"3645","Description":"Improve system compatibility","ReleaseDate":"2026/09/15","IsRelease":"1",
           "DownloadUrl":{"Global":"https://dlcdnets.asus.com/pub/ASUS/mb/BIOS/PRIME-A520M-E-ASUS-3645.zip","China":null}},
          {"Version":"3644","Description":"Mitigate fTPM vulnerabilities","ReleaseDate":"2026/08/27","IsRelease":"1",
           "DownloadUrl":{"Global":"https://dlcdnets.asus.com/pub/ASUS/mb/BIOS/PRIME-A520M-E-ASUS-3644.zip","China":null}},
          {"Version":"3636","Description":"Improve system compatibility","ReleaseDate":"2026/01/27","IsRelease":"1",
           "DownloadUrl":{"Global":"https://dlcdnets.asus.com/pub/ASUS/mb/BIOS/PRIME-A520M-E-ASUS-3636.zip","China":null}}]}]},
         "Status":"SUCCESS","Message":""}
        """;

    [Fact]
    public void BIOS_mais_nova_que_a_instalada_aparece_como_nova()
    {
        var lista = AtualizacoesAsus.Interpretar(Resposta, "PRIME A520M-E", "3636");
        Assert.Equal(new[] { "3645", "3644", "3636" }, lista.Select(a => a.Versao));
        Assert.Equal(new[] { true, true, false }, lista.Select(a => a.Nova));
        Assert.Equal("15/09/2026", lista[0].Data);
        Assert.EndsWith("PRIME-A520M-E-ASUS-3645.zip", lista[0].Endereco);
    }

    [Fact]
    public void Com_a_mais_nova_instalada_nenhuma_e_nova() =>
        Assert.DoesNotContain(AtualizacoesAsus.Interpretar(Resposta, "PRIME A520M-E", "3645"), a => a.Nova);

    [Fact]
    public void Versao_instalada_sem_numero_nao_marca_nenhuma_como_nova() =>
        Assert.DoesNotContain(AtualizacoesAsus.Interpretar(Resposta, "PRIME A520M-E", "F12"), a => a.Nova);

    [Fact]
    public void Placa_que_o_site_nao_conhece_vira_erro_com_o_nome_dela()
    {
        var e = Assert.Throws<ErroSetupHub>(() => AtualizacoesAsus.Interpretar("""{"Result":null,"Status":"FAIL","Message":"FAIL"}""", "PLACA X", "3636"));
        Assert.Contains("PLACA X", e.Message);
    }
}
