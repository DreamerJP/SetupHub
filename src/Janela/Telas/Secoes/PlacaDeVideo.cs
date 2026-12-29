using System.Windows;
using System.Windows.Controls;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class PlacaDeVideo : Tela
{
    static readonly (string Campo, string Nome, string Un)[] Campos =
    {
        ("limiteEnergia", "Limite de energia", "%"), ("tensao", "Tensão", "mV"), ("clockMax", "Clock máximo", "MHz"),
        ("clockMin", "Clock mínimo", "MHz"), ("clockMemoria", "Clock da memória", "MHz"), ("temperaturaAlvo", "Temperatura alvo do núcleo", "°C"),
    };

    Leituras leituras = null!;
    TextBlock soLeitura = null!;
    Segmentado modo = null!, modoCurva = null!;
    Cartao cartaoDesempenho = null!, cartaoVentoinhas = null!, cartaoImagem = null!;
    Pilha ajustes = null!;
    Lado graficos = null!;
    Grafico temperatura = null!, consumo = null!;
    FrameworkElement blocoConsumo = null!;
    readonly List<(string campo, Deslizante d, Linha linha)> campos = new();
    Chave memoriaRapida = null!, parada = null!, nitidez = null!;
    Linha linhaRapida = null!, linhaParada = null!, linhaNitidez = null!;
    Botao aplicar = null!, restaurar = null!, limparCache = null!;
    ConfigPlacaDeVideo rascunho = new();
    bool manual;
    string? ajusteGuardado;
    EditorCurva curva = null!;
    TextBlock notaCurva = null!;
    Assistente assistente = null!;
    Deslizante ampliacao = null!;

    public override string Subtitulo => Fx?.Gpu is { } g ? $"{NomeCurto(g.Nome)}, {Math.Round(g.VramMb / 1024.0):0} GB" : "";

    protected override FrameworkElement Montar()
    {
        leituras = new Leituras(("quente", "Ponto mais quente", P.Gpu), ("nucleo", "Núcleo", P.Gpu), ("memoria", "Memória", P.Gpu), ("consumo", "Consumo", P.Texto),
            ("clock", "Clock", P.Texto), ("vram", "Memória de vídeo", P.Texto), ("fan", "Ventoinhas", P.Texto));
        soLeitura = K.Nota("", 14);
        cartaoDesempenho = MontarDesempenho();
        cartaoVentoinhas = MontarVentoinhas();
        assistente = new Assistente("Ajuste automático", "Reduz a tensão em etapas de 10 mV, com teste em cada uma, para mais clock e menos calor. Alguns minutos em carga total.", "tensão",
            () => Fazer("placaDeVideo.assistente", null, "Ajuste automático iniciado."));
        cartaoImagem = MontarImagem();
        return new Pilha(Paleta.Vao, leituras, soLeitura, Pilha.Cresce(new Lado(Paleta.Vao, cartaoDesempenho, cartaoVentoinhas)), assistente.Cartao, cartaoImagem);
    }

    Cartao MontarDesempenho()
    {
        modo = new Segmentado(new[] { ("auto", "Automático"), ("eficiencia", "Eficiência"), ("manual", "Manual") });
        modo.Escolheu += v => _ = Modo(v);
        ajustes = new Pilha(0);
        foreach (var (campo, nome, un) in Campos)
        {
            var d = new Deslizante(0, 100, 1, v => (ComSinal(campo) && v > 0 ? "+" : "") + v.ToString("N0", K.Br) + " " + un, null, 84);
            d.Mudou += v => { Definir(campo, (int)v); Atualizar(); };
            var linha = new Linha(nome, "", d);
            campos.Add((campo, d, linha));
            ajustes.Children.Add(linha);
        }
        memoriaRapida = new Chave();
        memoriaRapida.Mudou += on => { rascunho.MemoriaRapida = on; Atualizar(); };
        ajustes.Children.Add(linhaRapida = new Linha("Tempos rápidos da memória", null, memoriaRapida));
        restaurar = Botao.Contorno("Restaurar padrão", () => _ = Modo("auto"));
        aplicar = Botao.Cheio("Aplicar", () => _ = Aplicar());
        var pe = K.Lin(8, restaurar, aplicar);
        pe.HorizontalAlignment = HorizontalAlignment.Right; pe.Margin = new Thickness(0, 8, 0, 6);
        ajustes.Children.Add(pe);

        temperatura = new Grafico(20, 100, " °C", ("gpu.quente", P.Gpu));
        consumo = new Grafico(0, 100, " W", ("gpu.consumo", P.Secundario));
        static Pilha Bloco(string nome, Grafico g)
        {
            var t = K.T(nome, 14, P.Secundario);
            t.Margin = new Thickness(0, 0, 0, 6);
            return new Pilha(0, t, Pilha.Cresce(g));
        }
        blocoConsumo = Bloco("Consumo", consumo);
        graficos = new Lado(8, 1, Bloco("Temperatura", temperatura), blocoConsumo);
        return new Cartao("Desempenho", modo, ajustes, Pilha.Cresce(graficos));
    }

    Cartao MontarVentoinhas()
    {
        parada = new Chave();
        parada.Mudou += on => _ = Gravar(c => c.Ventoinhas.Gpu.ParadaEmRepouso = on, on ? "Ventoinhas da placa param em repouso." : "Ventoinhas da placa em rotação contínua.");
        linhaParada = new Linha("Parar em repouso", null, parada);
        modoCurva = new Segmentado(new[] { ("auto", "Do driver"), ("curva", "Própria") });
        modoCurva.Escolheu += v => _ = Gravar(c =>
        {
            c.Ventoinhas.Gpu.Modo = v;
            if (v == "curva" && c.Ventoinhas.Gpu.Curva.Count != 5) c.Ventoinhas.Gpu.Curva = Padroes.CurvaGpu("equilibrado");
        }, v == "curva" ? "Curva própria nas ventoinhas da placa." : "Ventoinhas da placa com a curva do driver.");
        curva = new EditorCurva(P.Gpu);
        curva.Mudou += pontos => _ = Gravar(c => { c.Ventoinhas.Gpu.Curva = pontos; c.Ventoinhas.Gpu.Modo = "curva"; });
        var corpo = new Border { BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 10, 0, 0), Child = curva.Raiz };
        return new Cartao("Ventoinhas da placa", modoCurva, linhaParada, Pilha.Cresce(corpo), notaCurva = K.Nota(""));
    }

    Cartao MontarImagem()
    {
        nitidez = new Chave();
        nitidez.Mudou += on => _ = AcoesJogos.Alternar(default, "nitidezAreaTrabalho", on, $"Nitidez na área de trabalho: {(on ? "ligada" : "desligada")}.");
        ampliacao = new Deslizante(0, 100, 1, v => $"{v:0}%", P.Medio);
        ampliacao.Mudou += v => _ = AcoesJogos.Graficos(default, g => { g.AmpliacaoVideo = v >= 1; if (v >= 1) g.AmpliacaoVideoNivel = (int)v; }, v < 1 ? "Ampliação de vídeos desligada." : $"Ampliação de vídeos em {v:0}%.");
        limparCache = Botao.Contorno("Limpar", () => _ = Fazer("jogos.limparCache", null, "Cache de sombreadores limpo. Os jogos recompilam o cache na próxima abertura."));
        return new Cartao("Área de trabalho e vídeos", null, new Lado(28,
            linhaNitidez = new Linha("Nitidez na área de trabalho", null, nitidez, traco: false),
            new Linha("Ampliar vídeos", null, ampliacao, traco: false),
            new Linha("Cache de sombreadores", null, limparCache, traco: false)));
    }

    static bool PorDesvio(string campo) => Campo("placaDeVideo." + campo) is { Disponivel: true, Min: < 0 };
    static bool ComSinal(string campo) => campo is "limiteEnergia" or "tensao" || PorDesvio(campo);

    static bool DeFabrica(ConfigPlacaDeVideo g) => g.Modo is null && g.MemoriaRapida is null or false
        && Campos.All(x => Valor(g, x.Campo) is not int v || v == (x.Campo == "limiteEnergia" ? 0 : Campo("placaDeVideo." + x.Campo)?.Padrao));

    void Definir(string campo, int v)
    {
        switch (campo)
        {
            case "limiteEnergia": rascunho.LimiteEnergia = v; break;
            case "tensao": rascunho.Tensao = v; break;
            case "clockMax": rascunho.ClockMax = v; break;
            case "clockMin": rascunho.ClockMin = v; break;
            case "clockMemoria": rascunho.ClockMemoria = v; break;
            case "temperaturaAlvo": rascunho.TemperaturaAlvo = v; break;
        }
    }

    static int? Valor(ConfigPlacaDeVideo g, string campo) => campo switch
    {
        "limiteEnergia" => g.LimiteEnergia, "tensao" => g.Tensao, "clockMax" => g.ClockMax, "clockMin" => g.ClockMin, "temperaturaAlvo" => g.TemperaturaAlvo, _ => g.ClockMemoria,
    };

    async Task Modo(string v)
    {
        manual = v == "manual";
        if (manual && Cfg?.PlacaDeVideo.Modo is not null) rascunho = new ConfigPlacaDeVideo { LimiteEnergia = 0 };
        else if (v == "eficiencia")
        {
            if (Cfg?.PlacaDeVideo.Modo is null) await Gravar(c => c.PlacaDeVideo = new ConfigPlacaDeVideo { Modo = v }, "Placa de vídeo no modo de eficiência do fabricante.");
        }
        else if (!manual)
        {
            if (Cfg?.PlacaDeVideo is { } g && !DeFabrica(g)) await Fazer("placaDeVideo.padrao", null, "Placa de vídeo em modo automático, padrão de fábrica.");
        }
        Atualizar();
    }

    async Task Aplicar()
    {
        var r = Json.Copia(rascunho);
        if (await Gravar(c => c.PlacaDeVideo = r, "Placa de vídeo ajustada e conferida.")) aplicar.IsEnabled = false;
    }

    void Atualizar()
    {
        if (Cfg is not { } c) return;
        bool recusado = Recusado("placaDeVideo.ajustes"), eficiencia = c.PlacaDeVideo.Modo is not null && !manual;
        soLeitura.Text = recusado ? $"Só leitura: {Campo("placaDeVideo.ajustes")!.Motivo}." : "";
        soLeitura.Visivel(recusado);
        modo.Visivel(!recusado);
        modo.Mostrar("eficiencia", Vale("placaDeVideo.modo"));
        modo.Selecionar(manual ? "manual" : c.PlacaDeVideo.Modo ?? "auto");
        foreach (var (campo, d, linha) in campos)
        {
            linha.Visivel(Vale("placaDeVideo." + campo));
            if (Campo("placaDeVideo." + campo) is not { Disponivel: true } f) continue;
            d.Faixa(f.Min, f.Max, Math.Max(1, f.Passo));
            d.Valor = Valor(rascunho, campo) ?? f.Atual ?? f.Padrao ?? 0;
            linha.Sub = $"padrão {Validacao.Numero(f.Padrao ?? 0)}, de {Validacao.Numero(f.Min)} a {Validacao.Numero(f.Max)}";
        }
        linhaRapida.Visivel(Vale("placaDeVideo.memoriaRapida"));
        memoriaRapida.Ligada = rascunho.MemoriaRapida ?? Campo("placaDeVideo.memoriaRapida")?.Atual == 1;
        aplicar.IsEnabled = Json.Texto(rascunho) != Json.Texto(c.PlacaDeVideo);
        restaurar.IsEnabled = !DeFabrica(c.PlacaDeVideo);

        bool comVentoinhas = Vale("ventoinhas.gpu.velocidade");
        cartaoVentoinhas.Visivel(comVentoinhas && !recusado);
        ajustes.Visivel(manual && !recusado);
        graficos.Visivel(!manual || recusado || !comVentoinhas);
        graficos.Colunas = comVentoinhas && !recusado ? 1 : 2;
        assistente.Cartao.Visivel(Vale("placaDeVideo.tensao") && !recusado);

        linhaParada.Visivel(Vale("ventoinhas.gpu.paradaEmRepouso"));
        parada.Ligada = c.Ventoinhas.Gpu.ParadaEmRepouso ?? Campo("ventoinhas.gpu.paradaEmRepouso")?.Atual == 1;
        modoCurva.IsEnabled = !eficiencia;
        bool propria = CurvaPropria(c) is not null;
        modoCurva.Selecionar(propria ? "curva" : "auto");
        var menor = Campo("ventoinhas.gpu.velocidade")?.Min ?? 0;
        notaCurva.Text = eficiencia ? "No modo de eficiência, a curva é a do fabricante."
            : propria && ComNvidia && menor > 0 ? $"Rotação mínima da placa: {menor:0}%." : "";
        notaCurva.Visivel(notaCurva.Text.Length > 0);
        curva.Mostrar(CurvaPropria(c) ?? Fx?.Gpu?.CurvaVentoinha, TemperaturaDaCurva(Est?.Gpu), propria);
        curva.Raiz.Visivel((CurvaPropria(c) ?? Fx?.Gpu?.CurvaVentoinha) is not null);
        PintarImagem(c);
    }

    static List<Ponto>? CurvaPropria(Config c) => c is { PlacaDeVideo.Modo: null, Ventoinhas.Gpu: { Modo: "curva", Curva: { Count: 5 } p } } ? p : null;

    // Na NVIDIA a ventoinha segue a temperatura do núcleo.
    static double? TemperaturaDaCurva(LeituraGpu? g) => ComNvidia ? g?.Temp : g?.TempMaisQuente;

    void PintarImagem(Config c)
    {
        cartaoImagem.Visivel(ComAmd && Fx is { AjustesDeVideo: true });
        var g = AcoesJogos.Efetivos(c, default(AlvoGrafico), Fx);
        bool aceita = AcoesJogos.Disponivel(Fx, "nitidezAreaTrabalho");
        nitidez.Ligada = AcoesJogos.Ligado(g, "nitidezAreaTrabalho", Fx);
        linhaNitidez.Ligada = aceita;
        linhaNitidez.Sub = aceita ? null : Campo("graficos.nitidezAreaTrabalho")?.Motivo ?? "não aceita pelo driver";
        var nivel = Campo("graficos.ampliacaoVideoNivel");
        if (nivel is { Disponivel: true }) ampliacao.Faixa(0, nivel.Max, Math.Max(1, nivel.Passo));
        ampliacao.Valor = g.AmpliacaoVideo ?? Campo("graficos.ampliacaoVideo")?.Atual == 1 ? g.AmpliacaoVideoNivel ?? nivel?.Atual ?? 0 : 0;
        ampliacao.IsEnabled = AcoesJogos.Disponivel(Fx, "ampliacaoVideo");
        limparCache.IsEnabled = AcoesJogos.Disponivel(Fx, "limparCache");
    }

    public override void NovaConfig(Config c)
    {
        rascunho = Json.Copia(c.PlacaDeVideo);
        var ajuste = Json.Texto(c.PlacaDeVideo);
        manual = c.PlacaDeVideo.Modo is null && (manual && ajuste == ajusteGuardado || !DeFabrica(c.PlacaDeVideo));
        ajusteGuardado = ajuste;
        Atualizar();
    }

    public override void NovasFaixas(Faixas f) => Atualizar();

    public override void Estado(Estado e)
    {
        var g = e.Gpu;
        var cor = CorGpu(g.TempMaisQuente);
        var (_, limite, noNucleo) = g.ComLimite(Fx);
        double? limiteQuente = noNucleo ? null : limite, limiteNucleo = noNucleo ? limite : null;
        leituras.Mostrar("quente", g.TempQuente is not null);
        leituras.Definir("quente", K.N(g.TempQuente), De("°C", limiteQuente), Proporcao(g.TempQuente, limiteQuente ?? 110), cor);
        leituras.Nome("nucleo", g.TempQuente is null ? "Temperatura" : "Núcleo");
        leituras.Definir("nucleo", K.N(g.Temp), De("°C", limiteNucleo), Proporcao(g.Temp, limiteNucleo ?? 110), g.TempQuente is null ? cor : null);
        leituras.Mostrar("memoria", !SemLeitura(g.TempMemoria));
        leituras.Definir("memoria", K.N(g.TempMemoria), "°C", Proporcao(g.TempMemoria, 110));
        var watts = g.ConsumoTotal ?? g.Consumo;
        leituras.Mostrar("consumo", !SemLeitura(watts));
        leituras.Definir("consumo", K.N(watts), De("W", ConsumoMaximoGpu), Proporcao(watts, ConsumoMaximoGpu));
        // O driver não informa o clock máximo real: a referência é o maior já medido nesta placa.
        leituras.Definir("clock", K.N(g.Clock), De("MHz", g.ClockMaiorMedido), Proporcao(g.Clock, g.ClockMaiorMedido));
        leituras.Coluna("clock").ToolTip = g.ClockMaiorMedido is double m ? $"{K.N(m)} MHz é o maior clock já medido nesta placa" : null;
        leituras.Definir("vram", K.N(g.VramUsada, 1), De("GB", VramTotalGpu(g)), Proporcao(g.VramUsada, VramTotalGpu(g)));
        leituras.Mostrar("fan", g.FanRpm is not null);
        leituras.Definir("fan", K.N(g.FanRpm), "rpm", Proporcao(g.FanPorcentagem, 100));
        blocoConsumo.Visivel(!SemLeitura(watts));
        temperatura.Atualizar();
        consumo.Atualizar(ConsumoMaximoGpu ?? 0);
        curva.Agora = TemperaturaDaCurva(g);
        assistente.Estado(e.Tarefa);
    }
}
