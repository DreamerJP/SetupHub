using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class AjustesConfirmadosTestes
{
    readonly Config c = Padroes.Config(Enumerable.Empty<VentoinhaPlaca>(), Enumerable.Empty<SaidaLuzPlaca>());
    readonly EstadoMaquina m = new();
    readonly Faixas f = new()
    {
        Campos = { ["placaDeVideo.tensao"] = new() { Disponivel = true, Min = -200, Max = 0, Passo = 1 }, ["processador.ppt"] = new() { Disponivel = true, Min = 20, Max = 200, Passo = 1 } },
    };

    Perfil P(string nome) => c.Perfis.First(p => p.Nome == nome);

    void Ajustar(int tensao)
    {
        c.PlacaDeVideo = new() { Tensao = tensao };
        P(c.PerfilAtivo).PlacaDeVideo = new() { Tensao = tensao };
        AjustesConfirmados.Aplicado(m, c.PerfilAtivo, c.PlacaDeVideo, 1);
    }

    [Fact]
    public void Queda_devolve_o_ajuste_seguro_tambem_ao_perfil()
    {
        c.PerfilAtivo = "Desempenho";
        Ajustar(-40);
        AjustesConfirmados.ConfirmarPendentes(m, c.PerfilAtivo);
        Ajustar(-150);
        Assert.NotNull(m.GpuPendente);
        var outros = Json.Texto(P("Econômico").PlacaDeVideo);
        Assert.Equal((false, true), AjustesConfirmados.Voltar(c, m, _ => null, f));
        Assert.Equal((-40, -40), (c.PlacaDeVideo.Tensao, P("Desempenho").PlacaDeVideo!.Tensao));
        Assert.Equal(outros, Json.Texto(P("Econômico").PlacaDeVideo));
        Assert.Null(m.GpuPendente);
    }

    [Fact]
    public void Queda_sem_nada_confirmado_volta_ao_de_fabrica_do_perfil()
    {
        c.PerfilAtivo = "Desempenho";
        Ajustar(-150);
        AjustesConfirmados.Voltar(c, m, _ => new Perfil { PlacaDeVideo = new() { Tensao = -10 } }, f);
        Assert.Equal((-10, -10), (c.PlacaDeVideo.Tensao, P("Desempenho").PlacaDeVideo!.Tensao));
    }

    [Fact]
    public void Ajuste_confirmado_num_perfil_nao_fica_pendente_ao_voltar_a_ele()
    {
        c.PerfilAtivo = "Desempenho";
        Ajustar(-40);
        AjustesConfirmados.ConfirmarPendentes(m, c.PerfilAtivo);
        c.PerfilAtivo = "Equilibrado";
        Ajustar(0);
        AjustesConfirmados.ConfirmarPendentes(m, c.PerfilAtivo);
        AjustesConfirmados.Aplicado(m, "Desempenho", new ConfigPlacaDeVideo { Tensao = -40 }, 2);
        Assert.Null(m.GpuPendente);
    }

    [Fact]
    public void Queda_por_ajuste_do_processador_nao_desfaz_a_escolha_de_SMT()
    {
        c.PerfilAtivo = "Desempenho";
        c.Processador = new() { Ppt = 199, Smt = false };
        P("Desempenho").Processador = new() { Ppt = 199 };
        AjustesConfirmados.Aplicado(m, c.PerfilAtivo, c.Processador, 1);
        Assert.Null(m.ProcessadorPendente!.Smt);
        AjustesConfirmados.Voltar(c, m, _ => null, f);
        Assert.Equal((null, false), (c.Processador.Ppt, c.Processador.Smt));
        Assert.Null(P("Desempenho").Processador!.Smt);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(null, true, true)]
    [InlineData(0.0, null, false)]
    [InlineData(0.0, true, false)]
    [InlineData(0.0, false, true)]
    public void SMT_a_espera_do_reinicio_so_aceita_o_que_ja_foi_gravado(double? espera, bool? novo, bool aceito)
    {
        f.Campos["processador.smt"] = new() { Atual = 1, AoReiniciar = espera };
        var anterior = Json.Copia(c);
        anterior.Processador.Smt = espera is null ? null : false;
        c.Processador.Smt = novo;
        Assert.Equal(aceito, !Validacao.Conferir(c, f, m, anterior).Any(x => x.StartsWith("SMT")));
    }

    [Fact]
    public void SMT_e_recusado_dentro_de_perfil()
    {
        Assert.Empty(Validacao.Conferir(c, f, m));
        P("Desempenho").Processador = new() { Smt = false };
        Assert.Contains(Validacao.Conferir(c, f, m), x => x.Contains("SMT"));
    }
}
