using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class PlacaNvidiaTestes
{
    static readonly Dictionary<uint, uint> PadraoDoDriver = new()
    {
        [AjustesDrs.QuadrosNaFila] = 0, [AjustesDrs.ModoDeEnergia] = 5, [AjustesDrs.SincroniaVertical] = 0x60925292,
        [AjustesDrs.FiltroModo] = 0, [AjustesDrs.FiltroNivel] = 1, [AjustesDrs.LimiteDeQuadros] = 0,
    };

    sealed class Drs
    {
        public readonly Dictionary<uint, uint> V = new(PadraoDoDriver);
        public AjustesDrs Driver => new(id => V.TryGetValue(id, out var v) ? v : null, (id, v) => { V[id] = v; return 0; });
    }

    static Faixas ComNvidia()
    {
        var f = new Faixas { AjustesDeVideo = true, AreasLidas = { "placaDeVideo", "graficos" } };
        f.Pecas.PlacaDeVideo = new Peca { Fabricante = Fabricante.Nvidia, Modelo = "Placa de teste" };
        foreach (var campo in AjustesGraficos.Recursos.SelectMany(r => r.Niveis.Select(n => n.Campo).Prepend(r.Campo)).Append("chillFps"))
            f.Campos["graficos." + campo] = new Faixa { Disponivel = false, Motivo = "sem suporte" };
        foreach (var (campo, (_, valores)) in AjustesDrs.Opcoes) f.Campos["graficos." + campo] = new Faixa { Max = 2, Opcoes = valores.Length > 2 ? valores.Select(v => v.Texto).ToList() : null };
        f.Campos["graficos.anisotropicaNivel"] = new Faixa { Min = 2, Max = 16, Passo = 1 };
        f.Campos["graficos.frtc"] = new Faixa { Max = 1 };
        f.Campos["graficos.frtcFps"] = new Faixa { Min = 20, Max = 1023, Passo = 1 };
        f.Campos["graficos.porJogo"] = new Faixa { Disponivel = false, Motivo = "o driver lê ao abrir o jogo" };
        f.Campos["placaDeVideo.modo"] = new Faixa { Disponivel = false, Motivo = "sem suporte" };
        f.Campos["placaDeVideo.limiteEnergia"] = new Faixa { Min = -40, Max = 0, Passo = 1, Unidade = "%" };
        return f;
    }

    static Config Nova(Faixas f)
    {
        var c = Padroes.Config(Enumerable.Empty<VentoinhaPlaca>(), Enumerable.Empty<SaidaLuzPlaca>(), f.Pecas.PlacaDeVideo.Fabricante);
        Padroes.AjustarAoHardware(c, f);
        return c;
    }

    [Fact]
    public void Ajustes_do_driver_vao_e_voltam_ao_que_estava()
    {
        var d = new Drs();
        d.V[AjustesDrs.QuadrosNaFila] = 3; d.V[AjustesDrs.LimiteDeQuadros] = 97; d.V[AjustesDrs.SincroniaVertical] = 0x18888888;
        var antes = new Dictionary<uint, uint>(d.V);
        var o = new OriginaisDeVideo();
        var tudo = new Ajustes3D { AntiLag = true, ModoEnergia = "maximo", Vsync = "sempre-desligado", Anisotropica = true, AnisotropicaNivel = 16, Frtc = true, FrtcFps = 60 };
        Assert.Empty(d.Driver.Aplicar(tudo, o));
        Assert.Equal(new uint[] { 1, 1, 0x08416747, 1, 16, 60 }, new[] { AjustesDrs.QuadrosNaFila, AjustesDrs.ModoDeEnergia, AjustesDrs.SincroniaVertical, AjustesDrs.FiltroModo, AjustesDrs.FiltroNivel, AjustesDrs.LimiteDeQuadros }.Select(x => d.V[x]));
        Assert.Empty(d.Driver.Aplicar(new Ajustes3D { Frtc = false }, o));
        Assert.Equal(0u, d.V[AjustesDrs.LimiteDeQuadros]);
        Assert.Empty(d.Driver.Aplicar(new Ajustes3D(), Json.DeTexto<OriginaisDeVideo>(Json.Texto(o))!));
        Assert.Equal(antes.OrderBy(x => x.Key), d.V.OrderBy(x => x.Key));
    }

    [Fact]
    public void Ajuste_ausente_do_driver_vira_falha_e_nao_gravacao()
    {
        var d = new Drs();
        d.V.Remove(AjustesDrs.ModoDeEnergia);
        Assert.Single(d.Driver.Aplicar(new Ajustes3D { ModoEnergia = "maximo" }, new OriginaisDeVideo()));
        Assert.DoesNotContain(AjustesDrs.ModoDeEnergia, d.V.Keys);
    }

    [Fact]
    public void Perfis_prontos_usam_so_o_que_a_placa_nvidia_aceita_e_nao_deixam_sobra()
    {
        var f = ComNvidia();
        var c = Nova(f);
        Assert.Equal(new int?[] { -40, 0, 0 }, c.Perfis.Select(p => p.PlacaDeVideo!.LimiteEnergia));
        foreach (var p in c.Perfis)
        {
            Assert.Equal(Json.Texto(p.PlacaDeVideo), Json.Texto(Validacao.SemTravados(p.PlacaDeVideo!, f, "placaDeVideo")));
            Assert.Equal(Json.Texto(p.Graficos), Json.Texto(Validacao.SemTravados(p.Graficos!, f, "graficos")));
        }
        Assert.Empty(Validacao.Conferir(c, f, new EstadoMaquina()));
        var d = new Drs();
        var o = new OriginaisDeVideo();
        foreach (var i in new[] { 0, 2, 1, 0, 1, 2 })
        {
            Assert.Empty(d.Driver.Aplicar(c.Perfis[i].Graficos!, o));
            foreach (var (k, v) in AjustesGraficos.Valores(c.Perfis[i].Graficos!).Where(x => !x.Key.StartsWith("frtc"))) Assert.Equal(v, d.Driver.Ler(k));
            Assert.Equal(i == 0 ? 60u : 0u, d.V[AjustesDrs.LimiteDeQuadros]);
        }
        Assert.Empty(d.Driver.Aplicar(new Ajustes3D(), o));
        Assert.Equal(PadraoDoDriver.OrderBy(x => x.Key), d.V.OrderBy(x => x.Key));
    }

    [Theory]
    [InlineData("1.63")]
    [InlineData("1.65")]
    [InlineData("nova")]
    public void Perfis_prontos_chegam_aos_valores_da_nvidia(string de)
    {
        var f = ComNvidia();
        var c = Nova(f);
        if (de != "nova") c.Perfis = Padroes.PerfisProntos(new Config());
        if (de == "1.63")
            foreach (var p in c.Perfis)
            {
                bool forte = p.Nome == "Desempenho";
                p.PlacaDeVideo = new ConfigPlacaDeVideo { LimiteEnergia = forte ? 10 : null };
                p.Graficos = forte ? new Ajustes3D { AntiLag = true } : null;
                if (!forte) p.Areas.Remove("graficos");
            }
        Padroes.AjustarAoHardware(c, f);
        Assert.True(Padroes.AtualizarPerfisProntos(c, f));
        var certo = Nova(f);
        foreach (var p in c.Perfis)
        {
            var alvo = certo.Perfis.First(x => x.Nome == p.Nome);
            Assert.Equal(Json.Texto(alvo.Graficos), Json.Texto(p.Graficos));
            Assert.Equal(Json.Texto(alvo.PlacaDeVideo), Json.Texto(p.PlacaDeVideo));
            Assert.Contains("graficos", p.Areas);
        }
        var ativo = c.Perfis.First(p => p.Nome == c.PerfilAtivo);
        Assert.False(DiferencaPerfil.Area(ativo, c, "graficos", f));
        Assert.False(DiferencaPerfil.Area(ativo, c, "placaDeVideo", f));
        Assert.False(Padroes.AtualizarPerfisProntos(c, f));
        Assert.Equal(Json.Texto(certo.Perfis[0].Graficos), Json.Texto(Padroes.Fabrica(c.Perfis[0], Enumerable.Empty<VentoinhaPlaca>(), Fabricante.Nvidia)!.Graficos));
    }

    [Fact]
    public void Escolha_que_a_placa_nao_tem_e_ajuste_por_jogo_sao_recusados()
    {
        var f = ComNvidia();
        List<string> Com(Action<Config> mudar) { var c = Nova(f); mudar(c); return Validacao.Conferir(c, f, new EstadoMaquina(), Nova(f)); }
        Assert.Contains("ligado-salvo-app", Assert.Single(Com(c => c.Jogos.Global.Vsync = "ligado-salvo-app")));
        Assert.Empty(Com(c => c.Jogos.Global.Vsync = "sempre-ligado"));
        Assert.Single(Com(c => c.Jogos.Global.FrtcFps = 10));
        Assert.Contains("ao abrir o jogo", Assert.Single(Com(c => c.Jogos.Lista.Add(new PerfilJogo { Nome = "Jogo", Executavel = "jogo.exe", Graficos = new Ajustes3D { AntiLag = true } }))));
        Assert.Empty(Com(c => c.Jogos.Lista.Add(new PerfilJogo { Nome = "Jogo", Executavel = "jogo.exe", Graficos = new Ajustes3D() })));
    }
}
