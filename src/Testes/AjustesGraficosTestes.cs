using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class AjustesGraficosTestes
{
    // Regras medidas num driver da AMD de verdade.
    sealed class DriverFalso : IDriverGrafico
    {
        public readonly Dictionary<string, string> V = AjustesGraficos.Recursos.SelectMany(r => r.Niveis.Select(n => (n.Campo, "50")).Prepend((r.Campo, "false"))).ToDictionary(x => x.Item1, x => x.Item2);
        public readonly HashSet<string> SemSuporte = new();
        public int Gravacoes;

        public DriverFalso()
        {
            foreach (var (k, v) in new Dictionary<string, string> { ["antiLag"] = "true", ["fsr"] = "true", ["vsync"] = "desligado-salvo-app", ["suavizacao"] = "app", ["suavizacaoNivel"] = "0",
                ["suavizacaoMetodo"] = "multiamostragem", ["tesselacao"] = "amd", ["tesselacaoNivel"] = "64", ["anisotropicaNivel"] = "0", ["chillMin"] = "75", ["chillMax"] = "140" }) V[k] = v;
        }

        public string? Ler(string campo) => SemSuporte.Contains(campo) ? null : V[campo];

        public int Gravar(string campo, string valor)
        {
            Gravacoes++;
            if (SemSuporte.Contains(campo)) return 12;
            var dono = AjustesGraficos.Recursos.FirstOrDefault(r => r.Niveis.Any(n => n.Campo == campo));
            if (dono is not null && !dono.Aceita(campo, V[dono.Campo])) return 3;
            if (dono?.Niveis.First(n => n.Campo == campo).Aceitos is { } aceitos && !aceitos.Any(x => x.ToString() == valor)) return 4;
            if (campo == "vsync" && V["enhancedSync"] == "true") return 3;
            V[campo] = valor;
            if (valor == "true")
                foreach (var outro in campo switch { "chill" => new[] { "antiLag", "boost" }, "antiLag" or "boost" => new[] { "chill" }, "rsr" => new[] { "nitidez" }, "nitidez" => new[] { "rsr" }, _ => Array.Empty<string>() }) V[outro] = "false";
            if (campo == "nitidezAreaTrabalho" && valor == "true") { V["nitidez"] = "true"; V["rsr"] = "false"; }
            if (campo == "nitidez" && valor == "false") V["nitidezAreaTrabalho"] = "false";
            return 0;
        }
    }

    static Dictionary<string, string> Foto(DriverFalso d) => new(d.V);

    [Fact]
    public void Trocar_entre_os_perfis_prontos_aplica_cada_um_por_inteiro_e_volta()
    {
        var d = new DriverFalso();
        foreach (var (k, v) in new[] { ("afmfBusca", "automatica"), ("afmfDesempenho", "automatico"), ("afmfResposta", "repetir") }) d.V[k] = v;
        var antes = Foto(d);
        var o = new OriginaisDeVideo();
        var perfis = Padroes.PerfisProntos(new Config());
        foreach (var i in new[] { 0, 1, 2, 0, 2, 1, 0 })
        {
            Assert.Empty(AjustesGraficos.Aplicar(d, perfis[i].Graficos!, o));
            foreach (var (k, v) in AjustesGraficos.Valores(perfis[i].Graficos!)) Assert.Equal(v, d.V[k]);
        }
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D(), o));
        Assert.Equal(antes.OrderBy(x => x.Key), Foto(d).OrderBy(x => x.Key));
    }

    // O nível gravado com o recurso ligado volta antes de ele ser desligado, então a volta inteira tem de bater.
    static void IdaEVolta(Ajustes3D pedido, Action<DriverFalso>? conferir = null, Action<DriverFalso>? preparar = null)
    {
        var d = new DriverFalso();
        preparar?.Invoke(d);
        var antes = Foto(d);
        var o = new OriginaisDeVideo();
        Assert.Empty(AjustesGraficos.Aplicar(d, pedido, o));
        conferir?.Invoke(d);
        o = Json.DeTexto<OriginaisDeVideo>(Json.Texto(o))!;
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D(), o));
        foreach (var r in AjustesGraficos.Recursos)
        {
            Assert.Equal(antes[r.Campo], d.V[r.Campo]);
            foreach (var n in r.Niveis.Where(n => n.Aceitos is null || n.Aceitos.Any(x => x.ToString() == antes[n.Campo]))) Assert.Equal(antes[n.Campo], d.V[n.Campo]);
        }
        Assert.Empty(o.Valores);
        int gravacoes = d.Gravacoes;
        AjustesGraficos.Aplicar(d, new Ajustes3D(), o);
        Assert.Equal(gravacoes, d.Gravacoes);
    }

    [Fact]
    public void Cada_recurso_vai_e_volta()
    {
        IdaEVolta(new Ajustes3D { Boost = true, BoostResolucaoMin = 70 }, d => Assert.Equal("70", d.V["boostResolucaoMin"]));
        IdaEVolta(new Ajustes3D { Nitidez = true, NitidezNivel = 80, NitidezAreaTrabalho = true }, d => Assert.Equal("true", d.V["nitidezAreaTrabalho"]));
        IdaEVolta(new Ajustes3D { NitidezAreaTrabalho = true });
        IdaEVolta(new Ajustes3D { Anisotropica = true, AnisotropicaNivel = 16 }, d => Assert.Equal("16", d.V["anisotropicaNivel"]));
        IdaEVolta(new Ajustes3D { Suavizacao = "substituir", SuavizacaoNivel = "4", SuavizacaoMetodo = "adaptativa" });
        IdaEVolta(new Ajustes3D { Suavizacao = "melhorar", SuavizacaoNivel = "4" }, d => Assert.Equal("0", d.V["suavizacaoNivel"]));
        IdaEVolta(new Ajustes3D { Tesselacao = "substituir", TesselacaoNivel = 8 });
        IdaEVolta(new Ajustes3D { Afmf = true, AfmfBusca = "alta", FsrQuadros = true, Fsr = false, Morfologica = true, AmpliacaoVideo = true, AmpliacaoVideoNivel = 70 }, null, d => { d.V["afmfBusca"] = "automatica"; });
        IdaEVolta(new Ajustes3D { Rsr = true, RsrNitidez = 80 }, null, d => { d.V["nitidez"] = "true"; });
    }

    [Fact]
    public void Os_que_o_Chill_desliga_voltam_com_o_padrao() =>
        IdaEVolta(new Ajustes3D { Chill = true, ChillMin = 60, ChillMax = 120 }, d => { Assert.Equal("false", d.V["antiLag"]); Assert.Equal("60", d.V["chillMin"]); });

    [Fact]
    public void Sincronia_vertical_espera_o_Enhanced_Sync()
    {
        var d = new DriverFalso(); var o = new OriginaisDeVideo();
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D { EnhancedSync = true, Vsync = "sempre-ligado" }, o));
        Assert.Equal("desligado-salvo-app", d.V["vsync"]);
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D { EnhancedSync = false, Vsync = "sempre-ligado" }, o));
        Assert.Equal("sempre-ligado", d.V["vsync"]);
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D { EnhancedSync = true }, o));
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D(), o));
        Assert.Equal(("false", "desligado-salvo-app"), (d.V["enhancedSync"], d.V["vsync"]));
    }

    [Fact]
    public void Nivel_com_recurso_desligado_espera_sem_falhar()
    {
        var d = new DriverFalso(); var o = new OriginaisDeVideo();
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D { Boost = false, BoostResolucaoMin = 70 }, o));
        Assert.Equal("50", d.V["boostResolucaoMin"]);
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D { Boost = true, BoostResolucaoMin = 70 }, o));
        Assert.Equal("70", d.V["boostResolucaoMin"]);
        Assert.Contains("Boost", AjustesGraficos.ValeQuando(new Ajustes3D { Boost = false, BoostResolucaoMin = 70 }, "boostResolucaoMin", new Faixas()));
        Assert.Null(AjustesGraficos.ValeQuando(new Ajustes3D { Boost = true, BoostResolucaoMin = 70 }, "boostResolucaoMin", new Faixas()));
    }

    [Fact]
    public void Par_que_a_placa_nao_mantem_diz_a_causa()
    {
        var falha = Assert.Single(AjustesGraficos.Aplicar(new DriverFalso(), new Ajustes3D { Rsr = true, Nitidez = true }, new OriginaisDeVideo()));
        Assert.Contains("nitidez de imagem", falha);
        Assert.Contains("Radeon Super Resolution", falha);
        Assert.Empty(AjustesGraficos.Aplicar(new DriverFalso(), new Ajustes3D { Rsr = true, Boost = true }, new OriginaisDeVideo()));
    }

    [Fact]
    public void Sem_suporte_falha_so_ao_ligar()
    {
        var d = new DriverFalso(); d.SemSuporte.Add("rsr");
        Assert.Empty(AjustesGraficos.Aplicar(d, new Ajustes3D { Rsr = false }, new OriginaisDeVideo()));
        Assert.Single(AjustesGraficos.Aplicar(d, new Ajustes3D { Rsr = true }, new OriginaisDeVideo()));
    }

    [Fact]
    public void Ajuste_do_jogo_vence_o_global_que_nao_funciona_junto()
    {
        var e = AjustesGraficos.Efetivos(new Ajustes3D { AntiLag = true, Boost = true, NitidezNivel = 40 }, new Ajustes3D { Chill = true });
        Assert.Equal((true, false, false, 40), (e.Chill, e.AntiLag, e.Boost, e.NitidezNivel));
    }

    [Fact]
    public void Ligar_um_diz_quais_mudam_junto()
    {
        var ligados = new HashSet<string> { "antiLag", "boost", "rsr", "nitidezAreaTrabalho" };
        Assert.Equal(new[] { "antiLag", "boost" }, AjustesGraficos.Acompanham("chill", true, ligados.Contains).Keys.Order());
        Assert.Empty(AjustesGraficos.Acompanham("chill", false, ligados.Contains));
        Assert.Empty(AjustesGraficos.Acompanham("boost", true, ligados.Contains));
        Assert.False(AjustesGraficos.Acompanham("nitidez", false, ligados.Contains)["nitidezAreaTrabalho"]);
        Assert.True(AjustesGraficos.Acompanham("nitidezAreaTrabalho", true, new HashSet<string>().Contains)["nitidez"]);
        Assert.False(AjustesGraficos.Acompanham("nitidezAreaTrabalho", true, new HashSet<string> { "rsr" }.Contains)["rsr"]);
    }

    [Fact]
    public void Valor_de_fabrica_vence_o_lido_na_volta()
    {
        var o = new OriginaisDeVideo(); var falhas = new List<string>(); string v = "10";
        void Aplicar(string? x) => o.Aplicar(falhas, "placaDeVideo.limiteEnergia", "limite de energia", x, () => v, n => { v = n; return 0; }, "0");
        Aplicar(null); Assert.Equal("10", v);
        Aplicar("10"); Aplicar(null); Assert.Equal("0", v);
        Aplicar("5"); Aplicar("7"); Aplicar(null); Assert.Equal("0", v);
        Assert.Empty(falhas);
        o.Aplicar(falhas, "x", "teste", "1", () => "0", _ => 3);
        Assert.Contains("recusou", Assert.Single(falhas));
        Assert.False(o.Tem("x"));
    }

    [Theory]
    [InlineData(1920, 1080, 138500, 2080, 1111)]
    [InlineData(1920, 1200, 154000, 2080, 1235)]
    [InlineData(2560, 1440, 241500, 2720, 1481)]
    public void Tempos_batem_com_a_norma_CVT(int l, int a, int khz, int totalH, int totalV)
    {
        var t = Temporizacao.Calcular(l, a, 60);
        Assert.Equal((khz, totalH, totalV), (t.RelogioKhz, t.TotalH, t.TotalV));
    }

    [Fact]
    public void Numero_em_campo_de_texto_continua_texto()
    {
        var c = Caminho.Definir(new Config(), "jogos.global.suavizacaoNivel", "4");
        Assert.Equal("4", c.Jogos.Global.SuavizacaoNivel);
        Assert.Equal(8, Caminho.Definir(c, "jogos.global.tesselacaoNivel", "8").Jogos.Global.TesselacaoNivel);
    }

    [Fact]
    public void Limite_e_um_so_mesmo_com_o_Chill_ligado()
    {
        var a = new Ajustes3D { LimiteQuadros = 0 };
        Assert.Null(AjustesGraficos.Limite(a));
        AjustesGraficos.DefinirLimite(a, 117);
        Assert.Equal(117, AjustesGraficos.Limite(a));
        a.Chill = true; a.ChillMin = 100; a.ChillMax = 200;
        Assert.Equal(117, AjustesGraficos.Limite(a));
        AjustesGraficos.DefinirLimite(a, 90);
        Assert.Equal((90, true, 90, 90), (AjustesGraficos.Limite(a), a.Chill, a.ChillMin, a.ChillMax));
        AjustesGraficos.DefinirLimite(a, 0);
        Assert.Equal((null, false), (AjustesGraficos.Limite(a), a.Chill));
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, 0, null)]
    [InlineData(null, 120, 120)]
    [InlineData(100, null, 100)]
    [InlineData(100, 0, null)]
    [InlineData(100, 100, 100)]
    public void Limite_do_jogo_vale_mesmo_com_o_Chill_proprio_dele(int? doPerfil, int? escolhido, int? vale)
    {
        var perfil = new Ajustes3D { LimiteQuadros = doPerfil };
        var j = new PerfilJogo { LimiteQuadros = 90, Graficos = new() { Chill = true, ChillMin = 60, ChillMax = 90 } };
        AjustesGraficos.DefinirLimiteDoJogo(j, perfil, doPerfil, escolhido);
        Assert.Equal(vale, AjustesGraficos.Limite(AjustesGraficos.Efetivos(perfil, j)));
        Assert.Equal((escolhido ?? doPerfil ?? 0) == (doPerfil ?? 0), j.LimiteQuadros is null);
        Assert.Null(j.Graficos?.LimiteQuadros);
    }

    [Theory]
    [InlineData(120, false, true, 120)]
    [InlineData(120, true, false, null)]
    [InlineData(0, false, false, null)]
    public void Driver_so_limita_sem_o_RivaTuner(int limite, bool rivaTuner, bool ligado, int? quadros)
    {
        var a = new Ajustes3D { LimiteQuadros = limite };
        AjustesGraficos.LimiteParaODriver(a, rivaTuner, true);
        Assert.Equal((ligado, quadros, null), (a.Frtc, a.FrtcFps, a.LimiteQuadros));
    }

    [Fact]
    public void Jogo_guarda_so_o_que_difere_do_perfil_e_volta_recurso_por_recurso()
    {
        var perfil = new Ajustes3D { AntiLag = true, Rsr = false };
        var jogo = AjustesGraficos.SoProprios(new() { AntiLag = true, Rsr = true, RsrNitidez = 60 }, perfil);
        Assert.Equal((null, true, 60), (jogo!.AntiLag, jogo.Rsr, jogo.RsrNitidez));
        Assert.Equal((1, true, false), (AjustesGraficos.Proprios(jogo), AjustesGraficos.Proprio(jogo, "rsr"), AjustesGraficos.Proprio(jogo, "antiLag")));
        Assert.Null(AjustesGraficos.Sem(jogo, "rsr"));
        Assert.Null(AjustesGraficos.SoProprios(new() { AntiLag = true }, perfil));
    }
}
