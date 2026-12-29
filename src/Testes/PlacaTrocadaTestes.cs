using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class PlacaTrocadaTestes
{
    static Faixas ComPlaca() => new()
    {
        AjustesDeVideo = true, AreasLidas = { "placaDeVideo", "graficos", "telas" }, Telas = { new InfoTela { Id = "1" } },
        Campos = { ["placaDeVideo.limiteEnergia"] = new Faixa { Min = -30, Max = 0, Passo = 1 }, ["placaDeVideo.modo"] = new Faixa { Max = 1 }, ["graficos.antiLag"] = new Faixa(), ["processador.ppt"] = new Faixa() },
    };

    static Config Nova() => Padroes.Config(Enumerable.Empty<VentoinhaPlaca>(), Enumerable.Empty<SaidaLuzPlaca>());

    [Fact]
    public void Ajustes_da_placa_anterior_sao_descartados_e_os_de_fabrica_cabem_na_nova()
    {
        var f = ComPlaca();
        var c = Nova();
        c.Hardware.PlacaDeVideo = "Placa retirada";
        c.PlacaDeVideo.LimiteEnergia = 20; c.Jogos.Global.Chill = true;
        c.Perfis[0].PlacaDeVideo = new ConfigPlacaDeVideo { Tensao = -50 };
        Assert.Single(Padroes.DescartarDeOutroHardware(c, Nova(), "", "Placa nova"));
        Padroes.AjustarAoHardware(c, f);
        Assert.Equal("Placa nova", c.Hardware.PlacaDeVideo);
        Assert.Equal(Json.Texto(new ConfigPlacaDeVideo()), Json.Texto(c.PlacaDeVideo));
        Assert.Null(c.Jogos.Global.Chill);
        Assert.Null(c.Perfis[0].PlacaDeVideo!.Tensao);
        Assert.Equal(0, c.Perfis[2].PlacaDeVideo!.LimiteEnergia);
        Assert.DoesNotContain("placaDeVideo", Validacao.ForaDasFaixas(c, f));
    }

    [Fact]
    public void Faixas_guardadas_da_placa_anterior_sao_esquecidas()
    {
        var f = ComPlaca();
        f.EsquecerPlacaDeVideo();
        Assert.Equal(new[] { "processador.ppt" }, f.Campos.Keys);
        Assert.Empty(f.AreasLidas);
        Assert.Empty(f.Telas);
        Assert.False(f.AjustesDeVideo);
    }

    [Fact]
    public void Pecas_vem_de_um_adaptador_presente()
    {
        var presentes = AdaptadoresVideo.Presentes();
        Assert.NotNull(presentes);
        var p = PecasPc.Identificar();
        if (p.PlacaDeVideo.Modelo.Length == 0) return;
        using var classe = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(AdaptadoresVideo.ChaveClasse)!;
        Assert.Contains(presentes, n => classe.OpenSubKey(n)?.GetValue("DriverDesc") as string == p.PlacaDeVideo.Modelo);
        using var vigia = AdaptadoresVideo.Vigiar(() => { });
        Assert.NotNull(vigia);
    }
}
