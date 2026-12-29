using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class LimitesTelaTestes
{
    static ResolucaoPropria M(int l, int a, int hz) => new() { Largura = l, Altura = a, Hz = hz };
    static LimitesTela Tela(FaixaDoMonitor? faixa = null, ResolucaoPropria[]? criadas = null, (int, int)? teto = null, params ResolucaoPropria[] extras) =>
        LimitesTela.De(new[] { M(1920, 1080, 143), M(1920, 1080, 59), M(1920, 1080, 30), M(1280, 720, 59) }.Concat(extras), criadas ?? Array.Empty<ResolucaoPropria>(), faixa, teto);

    static readonly FaixaDoMonitor Faixa = new(48, 144, 30, 186, 400);

    [Theory]
    [InlineData(1920, 1080, 144, null)]
    [InlineData(1600, 900, 60, null)]
    [InlineData(1280, 720, 144, null)]
    [InlineData(1600, 900, 145, "145 Hz: este monitor aceita até 144 Hz em 1600 × 900")]
    [InlineData(2560, 1440, 60, "2560 × 1440: este monitor aceita até 1920 × 1080")]
    [InlineData(1080, 1920, 60, "1080 × 1920: este monitor aceita até 1920 × 1080")]
    [InlineData(1600, 900, 24, "24 Hz: este monitor aceita a partir de 30 Hz")]
    [InlineData(100, 100, 60, "100 × 100: o mínimo é 320 × 200")]
    public void So_cria_o_que_cabe_no_monitor(int l, int a, int hz, string? recusa)
    {
        Assert.Equal(recusa, Tela(Faixa).Recusa(l, a, hz));
        Assert.Equal(recusa, Tela().Recusa(l, a, hz));
    }

    [Fact]
    public void Resolucao_criada_antes_nao_aumenta_o_limite()
    {
        var criada = M(1920, 1080, 200);
        Assert.NotNull(Tela(null, new[] { criada }, null, criada).Recusa(1920, 1080, 200));
    }

    [Fact]
    public void Resolucao_virtual_nao_aumenta_o_limite() =>
        Assert.NotNull(Tela(Faixa, null, (1920, 1080), M(3840, 2160, 60)).Recusa(2560, 1440, 60));

    [Fact]
    public void Acima_do_listado_so_dentro_do_sinal_que_o_monitor_informa()
    {
        var alta = new FaixaDoMonitor(48, 320, 30, 360, 1400);
        var modos = new[] { M(3840, 2160, 160), M(1920, 1080, 320) };
        var t = LimitesTela.De(modos, Array.Empty<ResolucaoPropria>(), alta, null);
        Assert.Null(t.Recusa(2560, 1440, 200));
        Assert.NotNull(t.Recusa(2560, 1440, 300));
        Assert.Equal(160, LimitesTela.De(modos, Array.Empty<ResolucaoPropria>(), null, null).TaxaMaxima(2560, 1440));
    }

    [Fact]
    public void Sem_leitura_do_monitor_nada_e_criado() => Assert.NotNull(new LimitesTela().Recusa(1280, 720, 60));
}
