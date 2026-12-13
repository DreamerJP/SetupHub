using SetupHub.Janela.Agente.PlacasDeVideo;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

// Mexe na tela de verdade (escala e taxa variável) e devolve ao fim: roda só quando pedido.
[Trait("Tipo", "Aceitacao")]
public sealed class TelasNvidiaAceitacao
{
    [Fact]
    public void Escala_aplica_e_volta_ao_que_a_tela_tinha()
    {
        using var placa = new PlacaDeVideoNvidia();
        placa.Abrir();
        var f = new Faixas();
        placa.Faixas(f);
        var tela = f.Telas.FirstOrDefault(t => t.Suporta.Contains("escalaGpu"));
        if (f.Telas.Count == 0) return;
        Assert.NotNull(tela);
        var antes = placa.LerTelas().First(t => t.Id == tela.Id);
        Assert.NotNull(antes.EscalaGpu);

        var pedido = new ConfigTelas { Lista = { new AjusteTela { Id = tela.Id, Nome = tela.Nome, EscalaGpu = !antes.EscalaGpu } } };
        Assert.Empty(placa.AplicarTelas(pedido));
        var depois = placa.LerTelas().First(t => t.Id == tela.Id);
        Assert.Equal(!antes.EscalaGpu, depois.EscalaGpu);

        Assert.Empty(placa.AplicarTelas(new ConfigTelas()));
        var volta = placa.LerTelas().First(t => t.Id == tela.Id);
        Assert.Equal(antes.EscalaGpu, volta.EscalaGpu);
    }

    [Fact]
    public void Taxa_variavel_liga_desliga_e_volta_ao_que_a_tela_tinha()
    {
        using var placa = new PlacaDeVideoNvidia();
        placa.Abrir();
        var f = new Faixas();
        placa.Faixas(f);
        foreach (var t in f.Telas.Where(t => t.Suporta.Contains("freesync")))
        {
            var antes = placa.LerTelas().First(x => x.Id == t.Id).FreeSync;
            Assert.Empty(placa.AplicarTelas(new ConfigTelas { Lista = { new AjusteTela { Id = t.Id, FreeSync = antes != true } } }));
            Assert.Equal(antes != true, placa.LerTelas().First(x => x.Id == t.Id).FreeSync);
            Assert.Empty(placa.AplicarTelas(new ConfigTelas()));
            Assert.Equal(antes, placa.LerTelas().First(x => x.Id == t.Id).FreeSync);
        }
    }
}
