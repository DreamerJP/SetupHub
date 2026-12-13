using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class CompletarSaidasTestes
{
    static readonly VentoinhaPlaca[] Placa =
    {
        new() { Id = "cpu", Nome = "Fan CPU", Saida = 1 },
        new() { Id = "sys1", Nome = "Fan 1", Saida = 0 },
    };

    [Fact]
    public void Configuracao_sem_saidas_ganha_as_da_placa_mandadas_pela_BIOS()
    {
        var c = Padroes.Config(Enumerable.Empty<VentoinhaPlaca>(), Enumerable.Empty<SaidaLuzPlaca>());
        Assert.True(Padroes.CompletarSaidas(c, Placa));
        Assert.Equal(new[] { "cpu", "sys1" }, c.Ventoinhas.Saidas.Select(s => s.Id));
        Assert.All(c.Ventoinhas.Saidas, s => Assert.Equal("bios", s.Modo));
        Assert.All(c.Ventoinhas.Saidas, s => Assert.Equal(5, s.Curva.Count));
        Assert.Empty(Validacao.Conferir(c, new Faixas { Placa = new Placa { Ventoinhas = Placa.ToList() } }, new EstadoMaquina()));
    }

    [Fact]
    public void Saida_ja_configurada_nao_muda()
    {
        var c = Padroes.Config(Placa, Enumerable.Empty<SaidaLuzPlaca>());
        var antes = Json.Texto(c);
        Assert.False(Padroes.CompletarSaidas(c, Placa));
        Assert.Equal(antes, Json.Texto(c));
    }
}
