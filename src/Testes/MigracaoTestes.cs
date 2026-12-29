using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class MigracaoTestes
{
    static Config Antiga()
    {
        var c = Padroes.Config(Enumerable.Empty<VentoinhaPlaca>(), Enumerable.Empty<SaidaLuzPlaca>());
        c.Versao = 0;
        c.Jogos.Perfil = null;
        return c;
    }

    [Fact]
    public void Jogos_no_mesmo_perfil_passam_a_seguir_o_padrao_e_os_demais_ficam_como_estavam()
    {
        var c = Antiga();
        c.Jogos.Lista.AddRange(new PerfilJogo[] { new() { Nome = "A", Executavel = "a.exe", Perfil = "Desempenho" }, new() { Nome = "B", Executavel = "b.exe", Perfil = "Econômico" }, new() { Nome = "C", Executavel = "c.exe" } });
        Migracao.Atualizar(c);
        Assert.Equal(new[] { null, "Econômico", "" }, c.Jogos.Lista.Select(j => j.Perfil));
        Assert.Equal(new[] { "Desempenho", "Econômico", null }, c.Jogos.Lista.Select(c.Jogos.PerfilDe));
        Assert.Empty(Migracao.Atualizar(c));
    }

    [Fact]
    public void Limite_geral_vai_para_os_perfis_sem_afrouxar_o_menor()
    {
        var c = Antiga();
        c.Jogos.LimiteQuadros = 117;
        c.Perfis[0].Graficos = new() { Frtc = true, FrtcFps = 60 };
        c.Perfis[1].Graficos = new() { Frtc = false };
        c.Perfis[2].Graficos = new() { Chill = true, ChillMin = 40, ChillMax = 200 };
        Assert.Single(Migracao.Atualizar(c));
        Assert.Equal(new int?[] { 60, 117, 117 }, c.Perfis.Take(3).Select(p => AjustesGraficos.Limite(p.Graficos!)));
        Assert.True(c.Perfis[2].Graficos!.Chill);
        Assert.Null(c.Jogos.LimiteQuadros);
        Assert.DoesNotContain("frtc", Json.Texto(c), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Validacao.Conferir(c, new Faixas(), new()));
    }

    [Fact]
    public void Trocas_de_energia_viram_perfis_que_so_mudam_a_energia()
    {
        var c = Antiga();
        c.Energia.Regras = new()
        {
            new() { Tipo = "programa", Programa = @"C:\R\render.exe", Plano = "desempenho" },
            new() { Tipo = "ocioso", Minutos = 20, Plano = "economia" },
            new() { Tipo = "horario", Inicio = "22:00", Fim = "07:00", Plano = "economia" },
            new() { Tipo = "ocioso", Minutos = 5, Plano = "economia", Ligada = false },
        };
        int antes = c.Perfis.Count;
        Assert.Equal(4, Migracao.Atualizar(c).Count);
        var novos = c.Perfis.Skip(antes).ToList();
        Assert.Equal(3, novos.Count);
        Assert.All(novos, p => Assert.Equal(new[] { "energia" }, p.Areas));
        Assert.Equal((@"C:\R\render.exe", 20, "22:00-07:00"), (novos[0].Programas[0], novos[1].MinutosSemUso, novos[2].Horario));
        Assert.Null(c.Energia.Regras);
        Assert.Empty(Validacao.Conferir(c, new Faixas(), new()));
    }

    [Fact]
    public void Alerta_de_fabrica_passa_a_seguir_o_limite_da_peca_e_o_escolhido_a_mao_fica()
    {
        var c = Antiga();
        foreach (var a in c.Alertas) a.PeloLimite = false;
        c.Alertas.First(a => a.Sensor == "gpu.quente").Acima = 92;
        Migracao.Atualizar(c);
        var f = new Faixas { Campos = { ["processador.limiteTemperatura"] = new() { Disponivel = true, Padrao = 89, Atual = 70 }, ["placaDeVideo.limiteQuente"] = new() { Disponivel = true, Atual = 110 } } };
        Padroes.AlertasPeloLimite(c, f);
        Assert.Equal((84, 92), (Padroes.Alerta(c, "cpu.temp", 0), Padroes.Alerta(c, "gpu.quente", 0)));
    }

    [Fact]
    public void Alerta_mudado_a_mao_deixa_de_seguir_o_limite()
    {
        var antes = Padroes.Config(Enumerable.Empty<VentoinhaPlaca>(), Enumerable.Empty<SaidaLuzPlaca>());
        var novo = Json.Copia(antes);
        novo.Alertas.First(a => a.Sensor == "cpu.temp").Acima = 80;
        Padroes.AlertasAMao(novo, antes);
        Padroes.AlertasPeloLimite(novo, new Faixas { Campos = { ["processador.limiteTemperatura"] = new() { Disponivel = true, Atual = 95 }, ["placaDeVideo.limiteNucleo"] = new() { Disponivel = true, Atual = 97 } } });
        Assert.Equal((80, 92), (Padroes.Alerta(novo, "cpu.temp", 0), Padroes.Alerta(novo, "gpu.quente", 0)));

        var devolvido = Json.Copia(novo);
        devolvido.Alertas.First(a => a.Sensor == "cpu.temp").PeloLimite = true;
        Padroes.AlertasAMao(devolvido, novo);
        Padroes.AlertasPeloLimite(devolvido, new Faixas { Campos = { ["processador.limiteTemperatura"] = new() { Disponivel = true, Atual = 95 } } });
        Assert.Equal(90, Padroes.Alerta(devolvido, "cpu.temp", 0));
    }

    [Fact]
    public void Quadros_do_inicio_mantem_ordem_e_escondidos_e_ganham_os_novos()
    {
        var c = Antiga();
        c.Aparencia.Inicio = new() { new() { Tipo = "ventoinhas" }, new() { Tipo = "fluxoDeAr" }, new() { Tipo = "luz", Visivel = false }, new() { Tipo = "processador" } };
        Migracao.Atualizar(c);
        Assert.Equal(new[] { "ventoinhas", "luz", "processador" }, c.Aparencia.Inicio.Take(3).Select(q => q.Tipo));
        Assert.False(c.Aparencia.Inicio[1].Visivel);
        Assert.Equal(Padroes.QuadrosInicio().Select(q => q.Tipo).Order(), c.Aparencia.Inicio.Select(q => q.Tipo).Order());
    }

    [Fact]
    public void Lugar_das_ventoinhas_vem_do_desenho_antigo()
    {
        var c = Antiga();
        c.Aparencia.FluxoDeAr = new() { Ventoinhas = { ["sys1"] = new() { X = 47, Y = 104 }, ["sys3"] = new() { X = 435, Y = 96 } } };
        Migracao.Atualizar(c);
        Assert.Equal(("entrada-frente", "saida-traseira"), (c.Aparencia.LocalVentoinhas["sys1"], c.Aparencia.LocalVentoinhas["sys3"]));
        Assert.Null(c.Aparencia.FluxoDeAr);
    }

    [Fact]
    public void Perfil_antigo_perde_o_SMT_e_ganha_fim_de_horario()
    {
        var c = Antiga();
        c.Processador.Smt = false;
        c.Perfis[0].Processador = new() { Smt = false, Ppt = 80 };
        c.Perfis[0].Horario = "22:00";
        c.Perfis[1].Horario = "00:00-00:00";
        Migracao.Atualizar(c);
        Assert.Equal((null, 80, "22:00-21:59"), (c.Perfis[0].Processador!.Smt, c.Perfis[0].Processador!.Ppt, c.Perfis[0].Horario));
        Assert.Equal("00:00-23:59", c.Perfis[1].Horario);
        Assert.False(c.Processador.Smt);
    }
}
