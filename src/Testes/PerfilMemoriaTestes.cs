using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public class PerfilMemoriaTestes
{
    static InfoSistema S(string medida, params (string nome, string valor)[] ops) =>
        new() { MemoriaPerfil = medida, OpcoesBios = ops.Select(o => new OpcaoBios { Nome = o.nome, Valor = o.valor }).ToList() };

    [Theory]
    [InlineData("6000 MT/s", true)]
    [InlineData("5986 MT/s", true)]
    [InlineData("4800 MT/s", false)]
    [InlineData("", false)]
    public void Perfil_so_vale_na_velocidade_dele(string medida, bool vale)
    {
        var s = S(medida, ("A-XMP", "Disabled"), ("EXPO", "Profile 1"), ("EXPO", "Disabled"), ("DRAM Frequency", "Auto"), ("Adjusted DRAM Frequency Value", "6000"));
        Assert.Equal(("EXPO", 6000), PerfilMemoria.Escolhido(s));
        Assert.Equal(vale, PerfilMemoria.Valendo(s));
    }

    [Theory]
    [InlineData("EXPO", "Disabled", "6000")]
    [InlineData("A-XMP", "Auto", "6000")]
    [InlineData("EXPO", "Profile 1", "Auto")]
    public void Sem_perfil_ou_sem_velocidade_informada_nada_e_afirmado(string opcao, string valor, string velocidade)
    {
        var s = S("6000 MT/s", (opcao, valor), ("Memory Frequency", velocidade), ("Memory Target Speed", "3200"));
        Assert.Null(PerfilMemoria.Escolhido(s));
        Assert.False(PerfilMemoria.Valendo(s));
    }
}
