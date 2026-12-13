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
}
