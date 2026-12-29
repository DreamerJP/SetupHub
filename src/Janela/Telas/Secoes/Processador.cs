using System.Windows;
using System.Windows.Controls;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Processador : Tela
{
    static readonly (string Campo, string Nome, string Unidade)[] Limites =
    {
        ("ppt", "Consumo (PPT)", "W"), ("tdc", "Corrente contínua (TDC)", "A"), ("edc", "Corrente de pico (EDC)", "A"),
        ("limiteTemperatura", "Temperatura máxima", "°C"), ("fmaxDeslocamento", "Aumento do clock máximo", "MHz"),
    };

    Leituras leituras = null!;
    Abas abas = null!;
    Pilha desempenho = null!, manual = null!;
    TextBlock soLeitura = null!;
    Cartao cartaoModo = null!, cartaoNucleos = null!, cartaoLimites = null!, cartaoCo = null!, cartaoAjustes = null!;
    Opcoes modo = null!;
    Colunas clocks = null!;
    Lado clocksTexto = null!, clocksNumero = null!;
    readonly List<TextBlock> ghz = new();
    Assistente assistente = null!;
    Grafico temperatura = null!, consumo = null!;
    ConfigProcessador rascunho = new();
    readonly List<(string campo, CampoNum c, Linha linha)> campos = new();
    readonly List<CampoNum> coNucleos = new();
    Border hostCo = null!;
    TextBlock faixaCo = null!;
    CampoNum coTodos = null!;
    Chave pbo = null!, smt = null!, x3d = null!;
    Linha linhaPbo = null!, linhaSmt = null!, linhaX3d = null!, linhaEstacionados = null!;
    TextBlock estacionados = null!;
    Botao aplicar = null!, restaurar = null!;

    public override string Subtitulo => Est is { } e ? $"{NomeCurto(e.Cpu.Nome)}, {e.Cpu.Nucleos.Count} núcleos, {Environment.ProcessorCount} linhas" : "";

    protected override FrameworkElement Montar()
    {
        leituras = new Leituras(("temp", "Temperatura", P.Cpu), ("ccd", "Temperatura do CCD", P.Cpu), ("consumo", "Consumo", P.Texto), ("clock", "Clock mais alto", P.Texto), ("uso", "Uso", P.Texto), ("tensao", "Tensão", null));
        abas = new Abas(("desempenho", "Desempenho"), ("manual", "Ajuste manual"));
        restaurar = Botao.Contorno("Restaurar padrão", () => _ = Fazer("processador.padrao", null, "Processador restaurado ao padrão de fábrica."));
        aplicar = Botao.Cheio("Aplicar", () => _ = Aplicar());
        aplicar.Margin = new Thickness(8, 0, 0, 0);
        abas.Direita.Children.Add(restaurar);
        abas.Direita.Children.Add(aplicar);
        desempenho = MontarDesempenho();
        manual = MontarManual();
        soLeitura = K.Nota("", 14);
        abas.Escolheu += a =>
        {
            desempenho.Visivel(a == "desempenho");
            manual.Visivel(a == "manual");
            abas.Direita.Visivel(a == "manual");
        };
        abas.Ir("desempenho");
        return new Pilha(Paleta.Vao, leituras, abas, soLeitura, Pilha.Cresce(desempenho), manual);
    }

    public override void AbrirAba(string aba) => abas.Ir(aba);

    Pilha MontarDesempenho()
    {
        modo = new Opcoes(AcoesProcessador.Modos.Select(m => (m.Id, m.Nome, m.Efeito)));
        modo.Escolheu += m => _ = AcoesProcessador.Aplicar(m);
        cartaoModo = new Cartao("Modo de consumo", null, modo);
        clocks = new Colunas(P.Cpu, 8, true) { MinHeight = 70, Margin = new Thickness(0, 4, 0, 4) };
        clocksTexto = new Lado(8);
        clocksNumero = new Lado(8) { Margin = new Thickness(0, 0, 0, 4) };
        cartaoNucleos = new Cartao("Clock por núcleo", K.T("GHz", 14, P.Apagado), clocksTexto, Pilha.Cresce(clocks), clocksNumero);
        assistente = new Assistente("Ajuste automático", "Reduz a tensão de cada núcleo, para mais clock e menos calor. Cada etapa é testada com o Prime95 por cerca de 2 minutos.", "Curve",
            () => Fazer("processador.assistente", Ligacao.Args(("piso", -30), ("segundos", 120)), "Ajuste automático iniciado."));
        temperatura = new Grafico(20, 100, " °C", ("cpu.temp", P.Cpu));
        consumo = new Grafico(0, 100, " W", ("cpu.consumo", P.Secundario));
        return new Pilha(Paleta.Vao, new Lado(Paleta.Vao, cartaoModo, cartaoNucleos), assistente.Cartao,
            Pilha.Cresce(new Lado(Paleta.Vao, new Cartao("Temperatura", null, Pilha.Cresce(temperatura)), new Cartao("Consumo", null, Pilha.Cresce(consumo)))));
    }

    Pilha MontarManual()
    {
        cartaoLimites = new Cartao("Limites de consumo e clock", null);
        foreach (var (campo, nome, un) in Limites)
        {
            var c = new CampoNum(un);
            c.Confirmou += v => Mudar(campo, nome, v);
            var linha = new Linha(nome, "", c);
            campos.Add((campo, c, linha));
            cartaoLimites.Com(linha);
        }
        pbo = new Chave();
        pbo.Mudou += on => { rascunho.PboEscala = on; Atualizar(); };
        cartaoLimites.Com(linhaPbo = new Linha("Escala do PBO", "mantém o clock alto por mais tempo", pbo));

        coTodos = new CampoNum { AceitaVazio = false };
        coTodos.Confirmou += v => { if (v is double d && Dentro("coTodos", d, "Curve Optimizer")) { rascunho.CoTodos = (int)d; rascunho.CoNucleos = new(); } Atualizar(); };
        hostCo = new Border { BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 8, 0, 6) };
        faixaCo = K.T("", 13, P.Apagado);
        cartaoCo = new Cartao("Curve Optimizer", faixaCo, new Linha("Todos os núcleos", null, coTodos), hostCo);

        smt = new Chave();
        smt.Mudou += on => _ = Gravar(c => c.Processador.Smt = on, $"SMT {(on ? "ligado" : "desligado")} a partir do próximo reinício.");
        x3d = new Chave();
        x3d.Mudou += on => _ = Gravar(c => c.Processador.X3dJogo = on, $"X3D Gaming Mode {(on ? "ligado" : "desligado")}.");
        estacionados = K.T("");
        cartaoAjustes = new Cartao("Núcleos", null, new Lado(28,
            linhaSmt = new Linha("SMT", "", smt, traco: false),
            linhaX3d = new Linha("X3D Gaming Mode", null, x3d, traco: false),
            linhaEstacionados = new Linha("Núcleos estacionados", "agora", estacionados, traco: false)));
        return new Pilha(Paleta.Vao, new Lado(Paleta.Vao, cartaoLimites, cartaoCo), cartaoAjustes);
    }

    static bool Dentro(string campo, double v, string nome)
    {
        var f = Campo("processador." + campo);
        if (f is not { Disponivel: true }) { App.Janela?.Aviso($"{nome}: campo travado ({f?.Motivo ?? "faixa não lida"}).", true); return false; }
        if (v < f.Min || v > f.Max) { App.Janela?.Aviso($"{nome}: {Validacao.Numero(v)} {f.Unidade} fora da faixa ({Validacao.Numero(f.Min)} a {Validacao.Numero(f.Max)} {f.Unidade}). Valor recusado.".Replace("  ", " ").Replace(" )", ")"), true); return false; }
        return true;
    }

    void Mudar(string campo, string nome, double? v)
    {
        if (v is double d && !Dentro(campo, d, nome)) { Atualizar(); return; }
        int? i = v is double x ? (int)Math.Round(x) : null;
        switch (campo)
        {
            case "ppt": rascunho.Ppt = i; break;
            case "tdc": rascunho.Tdc = i; break;
            case "edc": rascunho.Edc = i; break;
            case "limiteTemperatura": rascunho.LimiteTemperatura = i; break;
            case "fmaxDeslocamento": rascunho.FmaxDeslocamento = i; break;
        }
        Atualizar();
    }

    void MudarCo(int nucleo, double? v)
    {
        if (v is double d && Dentro("coTodos", d, $"Curve Optimizer do núcleo {nucleo}"))
        {
            while (rascunho.CoNucleos.Count < coNucleos.Count) rascunho.CoNucleos.Add(rascunho.CoTodos);
            rascunho.CoNucleos[nucleo] = (int)d;
        }
        Atualizar();
    }

    async Task Aplicar()
    {
        var r = Json.Copia(rascunho);
        if (await Gravar(c => c.Processador = r, "Processador ajustado. Reaplicado ao ligar o PC depois de confirmada a estabilidade.")) aplicar.IsEnabled = false;
    }

    static string FaixaTexto(Faixa f) => $"padrão {(f.Padrao is double p ? Validacao.Numero(p) : "não informado")}, de {Validacao.Numero(f.Min)} a {Validacao.Numero(f.Max)}";

    void Atualizar()
    {
        if (Cfg is not { } c) return;
        aplicar.IsEnabled = Json.Texto(rascunho) != Json.Texto(c.Processador);
        restaurar.IsEnabled = Json.Texto(c.Processador) != Json.Texto(new ConfigProcessador());
        foreach (var (campo, cn, linha) in campos)
        {
            var f = Campo("processador." + campo);
            int? v = campo switch { "ppt" => rascunho.Ppt, "tdc" => rascunho.Tdc, "edc" => rascunho.Edc, "limiteTemperatura" => rascunho.LimiteTemperatura, _ => rascunho.FmaxDeslocamento };
            cn.Definir(v is int vi ? vi : f?.Atual is double a ? Math.Round(a) : null);
            cn.IsEnabled = f is { Disponivel: true };
            cn.Destaque = v is not null && v != f?.Padrao;
            // Ainda sem leitura fica à vista e travado; recusado pelo processador some.
            linha.Sub = f is { Disponivel: true } ? FaixaTexto(f) : "faixa não lida";
            linha.Visivel(f is not { Disponivel: false });
        }
        linhaPbo.Visivel(Vale("processador.pboEscala"));
        pbo.Ligada = rascunho.PboEscala ?? Campo("processador.pboEscala")?.Atual == 1;
        cartaoLimites.Visivel(linhaPbo.Visibility == Visibility.Visible || campos.Any(x => x.linha.Visibility == Visibility.Visible));

        var fco = Campo("processador.coTodos");
        cartaoCo.Visivel(fco is not { Disponivel: false });
        for (int i = 0; i < coNucleos.Count; i++)
        {
            int? v = (i < rascunho.CoNucleos.Count ? rascunho.CoNucleos[i] : null) ?? rascunho.CoTodos;
            coNucleos[i].Definir(v is int x ? x : fco?.Atual);
            coNucleos[i].IsEnabled = fco is { Disponivel: true };
            coNucleos[i].Destaque = v is not null and not 0;
        }
        // Só há um valor de todos quando nenhum núcleo tem o próprio diferente.
        bool iguais = rascunho.CoNucleos.All(x => (x ?? rascunho.CoTodos) == rascunho.CoTodos);
        coTodos.Definir(iguais ? rascunho.CoTodos ?? fco?.Atual : null);
        coTodos.IsEnabled = fco is { Disponivel: true };
    }

    void MontarCo(int n)
    {
        if (n <= 0 || coNucleos.Count == n) return;
        coNucleos.Clear();
        var itens = new List<UIElement?>();
        for (int i = 0; i < n; i++)
        {
            var c = new CampoNum("", double.NaN) { AceitaVazio = false };
            int k = i;
            c.Confirmou += v => MudarCo(k, v);
            coNucleos.Add(c);
            itens.Add(K.Col(3, K.T($"Núcleo {i}", 13, P.Apagado), c));
        }
        hostCo.Child = new Lado(8, 4, itens.ToArray());
    }

    void MontarClocks(int n)
    {
        if (ghz.Count == n) return;
        ghz.Clear(); clocksTexto.Children.Clear(); clocksNumero.Children.Clear();
        for (int i = 0; i < n; i++)
        {
            var t = K.Num("–", n > 12 ? 15 : 18);
            var id = K.T(i.ToString(), 13, P.Apagado);
            t.HorizontalAlignment = id.HorizontalAlignment = HorizontalAlignment.Center;
            ghz.Add(t);
            clocksTexto.Children.Add(t);
            clocksNumero.Children.Add(id);
        }
    }

    public override void NovaConfig(Config c)
    {
        rascunho = Json.Copia(c.Processador);
        modo.Selecionar(AcoesProcessador.Ativo());
        Atualizar();
    }

    public override void NovasFaixas(Faixas f)
    {
        bool recusado = Recusado("processador.ajustes");
        soLeitura.Text = recusado ? $"Só leitura: {Campo("processador.ajustes")!.Motivo}." : "";
        soLeitura.Visivel(recusado);
        abas.Visivel(!recusado);
        if (recusado) abas.Ir("desempenho");
        cartaoModo.Visivel(!recusado && AcoesProcessador.TemEscolha(f));
        foreach (var m in AcoesProcessador.Modos) modo.Definir(m.Id, AcoesProcessador.Limite(m.Id, f) is double w ? $"{w:0} W" : "", AcoesProcessador.Limite(m.Id, f) is not null);
        modo.Selecionar(AcoesProcessador.Ativo());
        assistente.Cartao.Visivel(!recusado && !Recusado("processador.coTodos"));
        MontarCo(f.Nucleos);
        faixaCo.Text = Campo("processador.coTodos") is { Disponivel: true } co ? $"padrão 0, de {Validacao.Numero(co.Min)} a {Validacao.Numero(co.Max)}" : "faixa não lida";

        var fs = Campo("processador.smt");
        linhaSmt.Visivel(fs?.Atual is not null);
        smt.Ligada = (fs?.AoReiniciar ?? fs?.Atual) == 1;
        smt.IsEnabled = fs is { Disponivel: true, AoReiniciar: null };
        linhaSmt.Sub = fs?.AoReiniciar is double novo ? $"{(novo == 1 ? "ligado" : "desligado")} ao reiniciar" : fs?.Disponivel == true ? "muda ao reiniciar" : "alteração só na BIOS";
        linhaX3d.Visivel(Vale("processador.x3dJogo"));
        x3d.Ligada = Campo("processador.x3dJogo")?.Atual == 1;
        var pk = Campo("processador.nucleosEstacionados");
        linhaEstacionados.Visivel(pk is { Disponivel: true });
        estacionados.Text = $"{pk?.Atual ?? 0:0} de {Math.Max(1, f.Nucleos)}";
        cartaoAjustes.Visivel(new UIElement[] { linhaSmt, linhaX3d, linhaEstacionados }.Any(l => l.Visibility == Visibility.Visible));
        Atualizar();
    }

    public override void Estado(Estado e)
    {
        var c = e.Cpu;
        var cor = CorCpu(c.TempMaisQuente);
        bool doisSensores = c.Temp is not null && c.TempCcd is not null;
        leituras.Definir("temp", K.N(c.Temp ?? c.TempCcd), De("°C", LimiteTemperaturaCpu), Proporcao(c.Temp ?? c.TempCcd, LimiteTemperaturaCpu), cor);
        leituras.Mostrar("ccd", doisSensores);
        leituras.Definir("ccd", K.N(c.TempCcd), "°C", Proporcao(c.TempCcd, LimiteTemperaturaCpu));
        leituras.Definir("consumo", K.N(c.Consumo), De("W", ConsumoMaximoCpu), Proporcao(c.Consumo, ConsumoMaximoCpu));
        leituras.Definir("clock", K.N(c.ClockMax / 1000, 2), De("GHz", ClockMaximoCpu / 1000, 2), Proporcao(c.ClockMax, ClockMaximoCpu));
        leituras.Definir("uso", K.N(c.Uso), "%", Proporcao(c.Uso, 100));
        leituras.Mostrar("tensao", c.Tensao is not null);
        leituras.Definir("tensao", K.N(c.Tensao, 2), "V");
        MontarClocks(c.Nucleos.Count);
        cartaoNucleos.Visivel(c.Nucleos.Count > 0);
        for (int i = 0; i < ghz.Count; i++) ghz[i].Text = K.N(c.Nucleos[i].Clock / 1000, 1);
        // Sem o clock máximo informado, a barra compara os núcleos entre si.
        double topo = ClockMaximoCpu ?? c.Nucleos.Max(n => n.Clock) ?? 1;
        clocks.Mostrar(c.Nucleos.Select(n => (n.Clock ?? 0) / topo).ToArray());
        temperatura.Atualizar();
        consumo.Atualizar(ConsumoMaximoCpu ?? 0);
        assistente.Estado(e.Tarefa);
    }
}
