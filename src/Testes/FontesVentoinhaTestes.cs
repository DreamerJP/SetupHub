using SetupHub.Janela.Telas;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class FontesVentoinhaTestes
{
    [Fact]
    public void Placa_sem_sensor_dos_reguladores_nao_oferece_essa_fonte()
    {
        var ids = AcoesVentoinhas.FontesDaPlaca(new TemperaturasPlaca { Sistema = "Temperature #2" }, new[] { "maior" }).Select(f => f.Id).ToList();
        Assert.Contains("sistema", ids);
        Assert.DoesNotContain("vrm", ids);
    }

    [Fact]
    public void Fonte_ja_em_uso_continua_aparecendo_mesmo_sem_leitura()
    {
        var ids = AcoesVentoinhas.FontesDaPlaca(new TemperaturasPlaca(), new[] { "vrm" }).Select(f => f.Id).ToList();
        Assert.Contains("vrm", ids);
        Assert.DoesNotContain("sistema", ids);
    }

    [Fact]
    public void Placa_com_todos_os_sensores_oferece_todas_as_fontes()
    {
        var t = new TemperaturasPlaca { Sistema = "System", Vrm = "VRM MOS", Chipset = "PCH" };
        Assert.Equal(AcoesVentoinhas.Fontes.Length, AcoesVentoinhas.FontesDaPlaca(t, Array.Empty<string>()).Count());
    }
}
