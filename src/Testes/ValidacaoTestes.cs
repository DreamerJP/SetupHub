using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class ValidacaoTestes
{
    static readonly EstadoMaquina Maquina = new();

    static Faixas Faixas()
    {
        var f = new Faixas { Nucleos = 8 };
        f.Placa.Ventoinhas.Add(new VentoinhaPlaca { Id = "cpu", Nome = "Fan CPU", Saida = 0 });
        f.Placa.Ventoinhas.Add(new VentoinhaPlaca { Id = "sys1", Nome = "Fan 1", Saida = 1 });
        f.AreasLidas.Add("processador");
        f.Campos["processador.ppt"] = new Faixa { Min = 45, Max = 162, Passo = 1, Padrao = 162, Atual = 162, Unidade = "W" };
        f.Campos["processador.coTodos"] = new Faixa { Min = -50, Max = 30, Passo = 1, Padrao = 0 };
        f.Campos["processador.limiteTemperatura"] = new Faixa { Disponivel = false, Motivo = "travado neste PC", Atual = 95 };
        return f;
    }

    // Como o serviço monta: as curvas de fábrica passam pelo ajuste ao hardware e ao mínimo antes de qualquer conferência.
    static Config Padrao(Faixas f)
    {
        var c = Padroes.Config(f.Placa.Ventoinhas, f.Placa.SaidasLuz);
        Padroes.AjustarAoHardware(c, f);
        Padroes.AjustarMinimos(c, id => Padroes.Minimo(id, null));
        return c;
    }

    static SaidaVentoinha Saida(Config c, string id) => c.Ventoinhas.Saidas.First(s => s.Id == id);

    static List<string> Conferir(Faixas f, Action<Config> mudar, bool comAnterior = false)
    {
        var anterior = Padrao(f);
        var novo = Json.Copia(anterior);
        mudar(novo);
        return Validacao.Conferir(novo, f, Maquina, comAnterior ? anterior : null);
    }

    [Fact]
    public void Configuracao_de_fabrica_passa_na_conferencia() => Assert.Empty(Validacao.Conferir(Padrao(Faixas()), Faixas(), Maquina));

    [Fact]
    public void Fonte_que_a_placa_nao_le_e_recusada_quando_nova()
    {
        static void Vrm(Config c) { var s = Saida(c, "sys1"); s.Modo = "curva"; s.Fontes = new() { "vrm" }; }
        Assert.NotEmpty(Conferir(Faixas(), Vrm, comAnterior: true));
        var comSensor = Faixas();
        comSensor.Placa.Temperaturas.Vrm = "VRM MOS";
        Assert.Empty(Conferir(comSensor, Vrm, comAnterior: true));
    }

    [Fact]
    public void Fonte_sem_leitura_que_ja_estava_em_uso_continua_aceita()
    {
        var f = Faixas();
        var anterior = Padrao(f);
        var s = Saida(anterior, "sys1"); s.Modo = "curva"; s.Fontes = new() { "vrm" };
        var novo = Json.Copia(anterior);
        Saida(novo, "sys1").Histerese = 3;
        Assert.Empty(Validacao.Conferir(novo, f, Maquina, anterior));
        Assert.Empty(Validacao.Conferir(anterior, f, Maquina));
    }

    [Fact]
    public void Ventoinha_do_processador_nao_pode_ficar_parada()
    {
        Assert.NotEmpty(Conferir(Faixas(), c => { Saida(c, "cpu").Modo = "fixo"; Saida(c, "cpu").Fixo = 0; }));
        Assert.Empty(Conferir(Faixas(), c => { Saida(c, "sys1").Modo = "fixo"; Saida(c, "sys1").Fixo = 0; }));
    }

    [Fact]
    public void Curva_do_processador_tem_que_chegar_a_100_na_temperatura_critica()
    {
        Assert.NotEmpty(Conferir(Faixas(), c => { var s = Saida(c, "cpu"); s.Modo = "curva"; s.Curva = new() { new(30, 30), new(Padroes.CriticaCpu, 60) }; }));
        Assert.Empty(Conferir(Faixas(), c => { var s = Saida(c, "cpu"); s.Modo = "curva"; s.Curva = new() { new(30, 30), new(Padroes.CriticaCpu, 100) }; }));
    }

    [Fact]
    public void Minimo_das_que_nunca_param_sobe_curva_e_valor_fixo()
    {
        var c = Padrao(Faixas());
        var cpu = Saida(c, "cpu");
        cpu.Fixo = 10;
        cpu.Curva = new() { new(30, 5), new(Padroes.CriticaCpu, 100) };
        Padroes.AjustarMinimos(c, id => Padroes.Minimo(id, null));
        Assert.Equal(30, cpu.Fixo);
        Assert.Equal(30, cpu.Curva[0].P);
        Assert.Equal(0, Padroes.Minimo("sys1", null));
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(162, true)]
    [InlineData(200, false)]
    [InlineData(10, false)]
    public void Limite_de_consumo_so_dentro_da_faixa_lida(int ppt, bool aceito) =>
        Assert.Equal(aceito, Conferir(Faixas(), c => c.Processador.Ppt = ppt).Count == 0);

    [Theory]
    [InlineData(-20, true)]
    [InlineData(-60, false)]
    [InlineData(40, false)]
    public void Curve_Optimizer_so_dentro_da_faixa_lida(int valor, bool aceito) =>
        Assert.Equal(aceito, Conferir(Faixas(), c => c.Processador.CoTodos = valor).Count == 0);

    [Fact]
    public void Campo_travado_recusa_mudanca() => Assert.NotEmpty(Conferir(Faixas(), c => c.Processador.LimiteTemperatura = 90, comAnterior: true));

    // Guardado de outro hardware ou de antes da trava: sai da cópia conferida e nunca chega ao processador.
    [Fact]
    public void Campo_travado_ja_guardado_fica_de_fora_sem_recusar()
    {
        var c = Padrao(Faixas());
        c.Processador.LimiteTemperatura = 90;
        Assert.Empty(Validacao.Conferir(c, Faixas(), Maquina));
        Assert.Null(Validacao.SemTravados(c.Processador, Faixas(), "processador").LimiteTemperatura);
    }

    [Fact]
    public void Area_sem_faixas_lidas_recusa_mudanca()
    {
        var f = Faixas();
        f.AreasLidas.Clear();
        Assert.NotEmpty(Conferir(f, c => c.Processador.Ppt = 100, comAnterior: true));
    }

    [Fact]
    public void Valor_fora_da_faixa_gravado_aparece_depois_da_leitura()
    {
        var c = Padrao(Faixas());
        c.Processador.Ppt = 200;
        Assert.Equal(new[] { "processador" }, Validacao.ForaDasFaixas(c, Faixas()));
    }

    static Faixas SemAjustesDeVideo()
    {
        var f = Faixas();
        f.Campos["placaDeVideo.ajustes"] = new Faixa { Disponivel = false, Motivo = "sem ajustes no teste" };
        return f;
    }

    [Fact]
    public void Placa_sem_ajustes_aceita_copiar_perfil_com_valores_de_placa()
    {
        var erros = Conferir(SemAjustesDeVideo(), c =>
        {
            var p = Json.Copia(c.Perfis.First());
            p.Nome = "Cópia";
            p.PlacaDeVideo = new ConfigPlacaDeVideo { LimiteEnergia = 10 };
            p.Graficos = new Ajustes3D { AntiLag = true };
            c.Perfis.Add(p);
        }, comAnterior: true);
        Assert.Empty(erros);
    }

    [Fact]
    public void Placa_sem_ajustes_recusa_mudanca_de_proposito()
    {
        var erros = Conferir(SemAjustesDeVideo(), c => c.PlacaDeVideo.LimiteEnergia = 10, comAnterior: true);
        Assert.Contains(erros, e => e.Contains("sem ajustes no teste"));
    }

    [Theory]
    [InlineData(144, true)]
    [InlineData(100, false)]
    public void Taxa_de_atualizacao_so_entre_as_que_a_tela_aceita(double hz, bool aceito)
    {
        var f = Faixas();
        f.AreasLidas.Add("telas");
        f.Telas.Add(new InfoTela { Id = "tela1", Nome = "Tela", Taxas = new() { 60, 144 }, Suporta = new() { "hz" } });
        var erros = Conferir(f, c => c.Telas.Lista.Add(new AjusteTela { Id = "tela1", Nome = "Tela", Hz = hz }), comAnterior: true);
        Assert.Equal(aceito, erros.Count == 0);
    }

    static Faixas ComVideo()
    {
        var f = Faixas();
        f.AjustesDeVideo = true;
        f.AreasLidas.Add("graficos"); f.AreasLidas.Add("telas");
        foreach (var r in AjustesGraficos.Recursos) f.Campos["graficos." + r.Campo] = new Faixa { Max = 1 };
        foreach (var n in AjustesGraficos.Recursos.SelectMany(r => r.Niveis)) f.Campos["graficos." + n.Campo] = new Faixa { Max = 140 };
        f.Campos["graficos.chillFps"] = new Faixa { Min = 30, Max = 300, Passo = 1 };
        f.Campos["ventoinhas.gpu.ruidoMinimo"] = new Faixa { Disponivel = false, Motivo = "o driver não oferece" };
        f.Telas.Add(new InfoTela { Id = "1", Nome = "Tela", Suporta = { "escalaGpu", "modoEscala" } });
        f.Campos["telas.1.escalaInteira"] = new Faixa { Disponivel = false, Motivo = "requer a escala pela placa de vídeo ligada" };
        return f;
    }

    [Fact]
    public void Sincronia_indisponivel_manda_conferir_o_menu_do_monitor()
    {
        var f = ComVideo();
        f.Campos["telas.1.freesync"] = new Faixa { Disponivel = false, Motivo = "desligado no monitor: ativação no menu do monitor" };
        static void Ligar(Config c) => c.Telas.Lista.Add(new AjusteTela { Id = "1", Nome = "Tela", FreeSync = true });
        Assert.Contains("Tela \"Tela\": FreeSync desligado no monitor: ativação no menu do monitor.", Conferir(f, Ligar));
    }

    [Fact]
    public void Graficos_que_nao_funcionam_juntos_sao_recusados_quando_novos()
    {
        static void Junto(Config c) { c.Jogos.Global.Chill = true; c.Jogos.Global.AntiLag = true; }
        var f = ComVideo();
        Assert.Contains("não funcionam juntos", Assert.Single(Conferir(f, Junto, comAnterior: true)));
        var anterior = Padrao(f); Junto(anterior);
        var novo = Json.Copia(anterior); novo.Jogos.Global.Fsr = true;
        Assert.Empty(Validacao.Conferir(novo, f, Maquina, anterior));
        Assert.Single(Conferir(f, c => c.Jogos.Global.TesselacaoNivel = 5, comAnterior: true));
        static void SemEscala(Config c) => c.Telas.Lista.Add(new AjusteTela { Id = "1", EscalaGpu = false });
        Assert.Empty(Conferir(f, c => { c.Jogos.Global.Rsr = true; SemEscala(c); }, comAnterior: true));
        var comRsr = Padrao(f); comRsr.Jogos.Global.Rsr = true;
        var desligada = Json.Copia(comRsr); SemEscala(desligada);
        Assert.Single(Validacao.Conferir(desligada, f, Maquina, comRsr));
    }

    static Faixas ComPlaca()
    {
        var f = ComVideo();
        f.AreasLidas.Add("placaDeVideo");
        f.Campos["placaDeVideo.modo"] = new Faixa { Max = 1 };
        f.Campos["placaDeVideo.limiteEnergia"] = new Faixa { Min = -30, Max = 10, Passo = 1, Unidade = "%" };
        return f;
    }

    [Fact]
    public void Modo_de_eficiencia_nao_convive_com_outros_ajustes_da_placa()
    {
        Assert.Empty(Conferir(ComPlaca(), c => c.PlacaDeVideo.Modo = "eficiencia", comAnterior: true));
        Assert.Single(Conferir(ComPlaca(), c => { c.PlacaDeVideo.Modo = "eficiencia"; c.PlacaDeVideo.LimiteEnergia = 10; }, comAnterior: true));
        Assert.Single(Conferir(ComPlaca(), c => c.PlacaDeVideo.Modo = "outro", comAnterior: true));
        var sem = ComPlaca(); sem.Campos["placaDeVideo.modo"] = new Faixa { Disponivel = false, Motivo = "sem modo no teste" };
        Assert.Contains("sem modo no teste", Assert.Single(Conferir(sem, c => c.PlacaDeVideo.Modo = "eficiencia", comAnterior: true)));
    }

    [Fact]
    public void Recusa_de_clock_diz_desvio_quando_a_faixa_e_de_desvio()
    {
        var f = ComPlaca();
        f.Campos["placaDeVideo.clockMax"] = new Faixa { Min = -500, Max = 1000, Passo = 1, Unidade = "MHz" };
        Assert.StartsWith("Desvio do clock máximo", Assert.Single(Conferir(f, c => c.PlacaDeVideo.ClockMax = 1001, comAnterior: true)));
        f.Campos["placaDeVideo.clockMax"] = new Faixa { Min = 500, Max = 3000, Passo = 1, Unidade = "MHz" };
        Assert.StartsWith("Clock máximo", Assert.Single(Conferir(f, c => c.PlacaDeVideo.ClockMax = 3001, comAnterior: true)));
    }

    [Theory]
    [InlineData(99.0, 95.0, false)]
    [InlineData(100.0, 80.0, true)]
    [InlineData(null, 89.0, false)]
    [InlineData(null, 90.0, true)]
    [InlineData(null, null, false)]
    public void Teste_de_carga_para_pela_temperatura_que_a_placa_informa(double? quente, double? nucleo, bool para) =>
        Assert.Equal(para, new LeituraGpu { TempQuente = quente, Temp = nucleo }.QuenteDemaisParaTeste);

    [Fact]
    public void Fim_do_assistente_diz_o_que_foi_aprovado_e_por_que_parou()
    {
        Assert.Equal("Tensão gravada: -30 mV. Aprovada até -40 mV, com uma etapa de margem.", new ResultadoAssistente { Tensao = -30, Aprovada = -40 }.Texto());
        Assert.Equal("Nenhuma redução aprovada: a tensão continua em 0 mV. O teste parou porque a placa chegou a 100 °C.", new ResultadoAssistente { ParouEm = 100.2 }.Texto());
    }

    // Os valores de fábrica dos perfis até a versão 1.64.
    static Config Antiga(Faixas f)
    {
        var c = Padrao(f);
        foreach (var p in c.Perfis)
        {
            bool forte = p.Nome == "Desempenho";
            p.PlacaDeVideo = new ConfigPlacaDeVideo { LimiteEnergia = forte ? 10 : null };
            p.Graficos = forte ? new Ajustes3D { AntiLag = true } : null;
            if (!forte) p.Areas.Remove("graficos");
        }
        return c;
    }

    [Fact]
    public void Perfis_prontos_antigos_recebem_os_valores_novos_uma_vez()
    {
        var f = ComPlaca();
        var c = Antiga(f); c.Jogos.Global.AntiLag = true;
        Assert.True(Padroes.AtualizarPerfisProntos(c, f));
        foreach (var novo in Padroes.PerfisProntos(c))
        {
            var p = c.Perfis.First(x => x.Nome == novo.Nome);
            Assert.Equal(Json.Texto(novo.Graficos), Json.Texto(p.Graficos));
            Assert.Equal(Json.Texto(novo.PlacaDeVideo), Json.Texto(p.PlacaDeVideo));
            Assert.Contains("graficos", p.Areas);
        }
        Assert.False(DiferencaPerfil.Area(c.Perfis.First(p => p.Nome == c.PerfilAtivo), c, "graficos", f));
        Assert.Empty(Validacao.Conferir(c, f, Maquina, Antiga(f)));
        Assert.False(Padroes.AtualizarPerfisProntos(c, f));
    }

    [Fact]
    public void Perfil_pronto_mudado_a_mao_fica_como_esta()
    {
        var f = ComPlaca();
        var c = Antiga(f);
        c.Perfis[0].PlacaDeVideo!.LimiteEnergia = -20;
        c.Perfis[2].Graficos!.Nitidez = true;
        var antes = Json.Copia(c);
        Assert.True(Padroes.AtualizarPerfisProntos(c, f));
        Assert.Equal(Json.Texto(antes.Perfis[0]), Json.Texto(c.Perfis[0]));
        Assert.Equal(Json.Texto(antes.Perfis[2]), Json.Texto(c.Perfis[2]));
        var global = Antiga(f); global.Jogos.Global.Nitidez = true;
        antes = Json.Copia(global);
        Padroes.AtualizarPerfisProntos(global, f);
        Assert.Equal(Json.Texto(antes.Perfis), Json.Texto(global.Perfis));
        Assert.Equal(Json.Texto(antes.Jogos), Json.Texto(global.Jogos));
    }

    [Fact]
    public void Ajuste_que_a_placa_nao_aceita_nao_conta_como_perfil_alterado()
    {
        var f = ComPlaca();
        var c = Padrao(f);
        var p = c.Perfis.First(x => x.Nome == c.PerfilAtivo);
        c.Jogos.Global = Json.Copia(p.Graficos!); c.Jogos.Global.Fsr = null;
        Assert.True(DiferencaPerfil.Area(p, c, "graficos", f));
        f.Campos["graficos.fsr"] = new Faixa { Disponivel = false, Motivo = "sem suporte" };
        Assert.False(DiferencaPerfil.Area(p, c, "graficos", f));
        f.AreasLidas.Remove("graficos"); c.Jogos.Global = new Ajustes3D();
        Assert.False(DiferencaPerfil.Area(p, c, "graficos", f));
    }

    [Fact]
    public void Ruido_minimo_que_a_placa_nao_aceita_e_recusado()
    {
        Assert.Contains("ruído", Assert.Single(Conferir(ComVideo(), c => c.Ventoinhas.Gpu.RuidoMinimo = 1000, comAnterior: true)));
        var g = new VentoinhaGpu { RuidoMinimo = 1000, ParadaEmRepouso = true };
        Validacao.TirarDaVentoinhaOQueNaoAceita(g, ComVideo());
        Assert.Null(g.RuidoMinimo);
        Assert.True(g.ParadaEmRepouso);
    }

    [Fact]
    public void Escala_inteira_precisa_da_escala_pela_placa()
    {
        static Action<Config> Tela(bool? gpu) => c => c.Telas.Lista.Add(new AjusteTela { Id = "1", EscalaGpu = gpu, EscalaInteira = true });
        Assert.Contains("requer a escala", Assert.Single(Conferir(ComVideo(), Tela(null), comAnterior: true)));
        Assert.Empty(Conferir(ComVideo(), Tela(true), comAnterior: true));
        var anterior = Padrao(ComVideo()); Tela(null)(anterior);
        var novo = Json.Copia(anterior); novo.Jogos.Global.Fsr = true;
        Assert.Empty(Validacao.Conferir(novo, ComVideo(), Maquina, anterior));
    }
}
