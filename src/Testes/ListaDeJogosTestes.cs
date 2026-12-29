using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class ListaDeJogosTestes
{
    static Config ComDois() => ListaDeJogos.ComJogo(ListaDeJogos.ComJogo(new Config(), @"C:\J\Um\um.exe", "Senua’s Saga: Um"), @"C:\J\Dois\dois.exe", "Senua’s Saga: Um e Dois");

    static PerfilJogo Achar(Config c, string busca) => ListaDeJogos.Achar(c.Jogos.Lista, j => j.Nome, busca, "na lista");

    [Fact]
    public void JogoEntraESaiDaListaSemMexerNosOutros()
    {
        var c = ComDois();
        Assert.Equal("Senua’s Saga: Um", ListaDeJogos.DoArquivo(c, @"D:\Outra\UM.EXE")?.Nome);
        var n = ListaDeJogos.SemJogo(c, @"C:\J\Um\um.exe");
        Assert.Equal(@"C:\J\Dois\dois.exe", Assert.Single(n.Jogos.Lista).Executavel);
        Assert.Equal(2, c.Jogos.Lista.Count);
    }

    [Fact]
    public void NomeÉAchadoSemPontuaçãoEONomeInteiroVence()
    {
        var c = ComDois();
        Assert.Equal(@"C:\J\Um\um.exe", Achar(c, "senuas saga um").Executavel);
        Assert.Equal(@"C:\J\Dois\dois.exe", Achar(c, "dois").Executavel);
        Assert.Contains("mais de um", Assert.Throws<ErroSetupHub>(() => Achar(c, "saga")).Message);
        Assert.Contains("não está na lista", Assert.Throws<ErroSetupHub>(() => Achar(c, "três")).Message);
        Assert.Throws<ErroSetupHub>(() => Achar(c, "!!"));
    }

    [Fact]
    public void AjusteGráficoDoJogoÉAceitoSemGrupoEVoltaAoVazio()
    {
        const string campo = "jogos.lista[Senua’s Saga: Um].graficos.antiLag";
        var c = Caminho.Definir(ComDois(), campo, "true");
        Assert.True(c.Jogos.Lista[0].Graficos!.AntiLag);
        Assert.Null(c.Jogos.Lista[1].Graficos);
        Assert.Null(Caminho.Definir(c, campo, "padrao").Jogos.Lista[0].Graficos);
        Assert.Equal("", Caminho.Definir(ComDois(), "jogos.lista[0].perfil", "nenhum").Jogos.Lista[0].Perfil);
        Assert.Throws<ErroSetupHub>(() => Caminho.Definir(ComDois(), "jogos.lista[0].graficos.naoExiste", "true"));
        Assert.Throws<ErroSetupHub>(() => Caminho.Definir(ComDois(), "jogos.lista[0].processador.x", "1"));
    }

    [Fact]
    public void MostraSóOQueMudaComOJogoAberto()
    {
        var geral = new Ajustes3D { AntiLag = true, Fsr = true };
        Assert.Equal(("antiLag", "false"), Assert.Single(AjustesGraficos.Diferencas(geral, new Ajustes3D { AntiLag = false, Fsr = true })));
        Assert.Empty(AjustesGraficos.Diferencas(geral, geral));
    }
}
