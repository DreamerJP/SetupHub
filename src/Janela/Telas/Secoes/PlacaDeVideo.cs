using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class PlacaDeVideo : Tela
{
    protected override string Id => "placaDeVideo";
    Medidor medidor = null!;
    Run quente = null!;
    TextBlock notaQuente = null!;
    readonly Dictionary<string, (Run v, Run refer, Barra b)> leituras = new();
    readonly Dictionary<string, FrameworkElement> colunas = new();
    FrameworkElement leituraClock = null!;
    IconeVentoinha fan = null!;
    TextBlock fanTxt = null!;
    Segmentado modo = null!;
    readonly List<(string campo, string nome, string un, Deslizante d, TextBlock valor, TextBlock rot, Border linha)> campos = new();
    TextBlock tituloMemoria = null!, tituloClock = null!;
    Chave rapidaMem = null!;
    Border linhaRapida = null!;
    StackPanel camposPainel = null!;
    Botao aplicar = null!;
    ConfigPlacaDeVideo rascunho = new();
    bool manual;
    string? ajusteGuardado;
    Chave zero = null!;
    GraficoCurva curva = null!;
    Segmentado curvaModo = null!;
    TextBlock notaCurva = null!, notaDesempenho = null!;
    Border fundoCurva = null!;
    readonly List<(CampoNum t, CampoNum p)> pontos = new();
    Grid gradePontos = null!;
    TextBlock assistTxt = null!;
    Botao assistBotao = null!;
    Fluxo ajustes = null!;
    TextBlock soLeitura = null!;
    Border linhaZero = null!, cartaoVentoinhas = null!, cartaoAssistente = null!, cartaoImagem = null!;
    Chave nitidezForaDosJogos = null!;
    Deslizante ampliacao = null!;
    TextBlock ampliacaoTxt = null!, nitidezMotivo = null!;
    Botao limparCache = null!;

    static readonly (string Campo, string Nome, string Un)[] Campos =
    {
        ("limiteEnergia", "Limite de energia", "%"), ("tensao", "Desvio de tensão", "mV"), ("clockMax", "Desvio do clock máximo", "MHz"),
        ("clockMin", "Clock mínimo", "MHz"), ("clockMemoria", "Clock da memória", "MHz"),
        ("temperaturaAlvo", "Temperatura alvo do núcleo", "°C"),
    };

    const string NotaFabricante = "Se o programa do fabricante da placa também alterar estes ajustes, prevalece a última gravação.";

    protected override FrameworkElement Montar()
    {
        Cabecalho("Placa de vídeo", () => Fx?.Gpu is { } g ? $"{NomeCurto(g.Nome)}, {Math.Round(g.VramMb / 1024.0):0} GB" : "");
        var agora = MontarAgora();
        var desempenho = MontarDesempenho();
        var direita = K.Col(12, MontarVentoinhas(), MontarAssistente());
        ajustes = new Fluxo();
        ajustes.Children.Add(Fluxo.Item(desempenho, 520, 3));
        ajustes.Children.Add(Fluxo.Item(direita, 320, 2));
        ajustes.EsticarAltura = false;
        soLeitura = K.Nota("");
        var raiz = K.Col(12, agora, ajustes, MontarImagem(), soLeitura);
        raiz.Margin = new Thickness(20, 12, 20, 20);
        MostrarAjustes();
        return raiz;
    }

    void MostrarAjustes() =>
        ajustes.Visibility = SoLeitura(soLeitura, Fx?.Campos.GetValueOrDefault("placaDeVideo.ajustes")) ? Visibility.Collapsed : Visibility.Visible;

    Border MontarAgora()
    {
        medidor = new Medidor(P.Gpu) { Width = 148, Height = 139 };
        var med = K.Mostrador(medidor, 44, P.Gpu, out quente, out notaQuente, "");
        var grade = new Fluxo { Espaco = 22, EsticarAltura = false, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (id, nome) in new[] { ("nucleo", "Núcleo"), ("consumo", "Consumo da placa"), ("clock", "Clock"), ("vram", "Memória de vídeo"), ("memoria", "Memória") })
        {
            var tx = new TextBlock();
            var v = new Run("–") { FontFamily = P.Numero, FontSize = 25, FontWeight = FontWeights.SemiBold };
            var r = new Run("") { FontSize = 12.5, Foreground = P.Apagado };
            tx.Inlines.Add(v); tx.Inlines.Add(r);
            var b = new Barra(P.Gpu, 3);
            leituras[id] = (v, r, b);
            var coluna = K.Col(4, K.T(nome, 12.5, P.Apagado), tx, b);
            if (id == "clock") leituraClock = coluna;
            colunas[id] = coluna;
            grade.Children.Add(Fluxo.Item(coluna, 120));
        }
        fan = new IconeVentoinha(40);
        fanTxt = K.T("–", 22, P.Texto, FontWeights.SemiBold, P.Numero);
        var caixaFan = new Border { Background = P.Poco, CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 10, 12, 10), Child = K.Grade("40 auto", 10, fan, K.Col(0, K.T("Ventoinhas", 12.5, P.Apagado), fanTxt)), VerticalAlignment = VerticalAlignment.Center };
        var f = new Fluxo { Espaco = 22 };
        f.Children.Add(Fluxo.Item(med, 148, 0));
        f.Children.Add(Fluxo.Item(grade, 520, 1));
        f.Children.Add(Fluxo.Item(caixaFan, 170, 0));
        return K.Cartao(f);
    }

    Border MontarDesempenho()
    {
        modo = new Segmentado(new[] { ("auto", "Automático"), ("eficiencia", "Eficiência"), ("manual", "Manual") }, 32, 100);
        modo.Escolheu += v => _ = Modo(v);
        camposPainel = new StackPanel();
        foreach (var (campo, nome, un) in Campos)
        {
            var rot = K.T("", 12, P.Apagado);
            var d = new Deslizante(0, 100, 1, 0);
            var valor = K.T("–", 20, P.Texto, FontWeights.SemiBold, P.Numero);
            valor.HorizontalAlignment = HorizontalAlignment.Right;
            var nomeCampo = campo;
            d.Movendo += v => valor.Text = Texto(nomeCampo, v) + " " + un;
            d.Mudou += v => { Definir(nomeCampo, (int)v); Atualizar(); };
            var titulo = K.T(nome);
            if (campo == "clockMemoria") tituloMemoria = titulo;
            if (campo == "clockMax") tituloClock = titulo;
            var g = K.Grade("1* 1.3* 96", 12, K.Col(0, titulo, rot), d, valor);
            var linha = new Border { MinHeight = 40, Child = g, Margin = new Thickness(0, 0, 0, 6) };
            campos.Add((campo, nome, un, d, valor, rot, linha));
            camposPainel.Children.Add(linha);
        }
        rapidaMem = new Chave();
        rapidaMem.Mudou += on => { rascunho.MemoriaRapida = on; Atualizar(); };
        linhaRapida = K.LinhaAjuste(K.Col(0, K.T("Tempos rápidos da memória"), K.T("temporizações reduzidas da memória de vídeo", 12, P.Apagado)), rapidaMem, 40, 44);
        camposPainel.Children.Add(linhaRapida);
        aplicar = Botao.Cheio("Aplicar", () => _ = Aplicar(), 36);
        aplicar.IsEnabled = false;
        var rodape = new Border { BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 10, 0, 0), Child = K.Grade("200 *", 12, aplicar, notaDesempenho = K.Nota(NotaFabricante)) };
        return K.Cartao(K.Col(10, K.Grade("* auto", 10, K.Titulo("Desempenho"), modo), camposPainel, rodape));
    }

    Border MontarImagem()
    {
        nitidezForaDosJogos = new Chave();
        nitidezForaDosJogos.Mudou += on => _ = AcoesJogos.Alternar(default, "nitidezAreaTrabalho", on, $"Nitidez na área de trabalho: {(on ? "ligada" : "desligada")}.");
        nitidezMotivo = K.T("", 12, P.Apagado);
        ampliacao = new Deslizante(0, 100, 1, 0);
        ampliacaoTxt = K.T("", 12, P.Apagado);
        ampliacao.Movendo += v => ampliacaoTxt.Text = Jogos.Porcento(v);
        ampliacao.Mudou += v => _ = AcoesJogos.Graficos(default, g => { g.AmpliacaoVideo = v >= 1; if (v >= 1) g.AmpliacaoVideoNivel = (int)v; }, v < 1 ? "Ampliação de vídeo desligada." : $"Ampliação de vídeo em {v:0}%.");
        limparCache = Botao.Contorno("Limpar", () => _ = Fazer("jogos.limparCache", null, "Cache de sombreadores limpo. Os jogos recompilam o cache na próxima abertura."), 32);
        Grid Item(UIElement rotulo, string largura, UIElement controle) { var g = K.Grade("* " + largura, 10, rotulo, controle); g.MinHeight = P.E(40); return g; }
        var itens = new Fluxo { Espaco = 28, EsticarAltura = false };
        itens.Children.Add(Fluxo.Item(Item(K.Col(0, K.T("Nitidez na área de trabalho"), nitidezMotivo), "40", nitidezForaDosJogos), 280));
        itens.Children.Add(Fluxo.Item(Item(K.Col(0, K.T("Ampliação de vídeo"), ampliacaoTxt), "120", ampliacao), 280));
        itens.Children.Add(Fluxo.Item(Item(K.T("Cache de sombreadores"), "100", limparCache), 280));
        return cartaoImagem = K.Cartao(K.Col(6, K.Titulo("Área de trabalho e vídeos"), itens));
    }

    void PintarImagem(Config c)
    {
        cartaoImagem.Visibility = Fx is { AjustesDeVideo: true, Pecas.PlacaDeVideo.Fabricante: Fabricante.Amd } ? Visibility.Visible : Visibility.Collapsed;
        var g = AcoesJogos.Efetivos(c, default(AlvoGrafico), Fx);
        Faixa? Lida(string campo) => Fx?.Campos.GetValueOrDefault("graficos." + campo);
        bool aceita = AcoesJogos.Disponivel(Fx, "nitidezAreaTrabalho");
        nitidezForaDosJogos.Ligada = AcoesJogos.Ligado(g, "nitidezAreaTrabalho", Fx);
        nitidezForaDosJogos.IsEnabled = aceita;
        nitidezMotivo.Text = aceita ? "" : Lida("nitidezAreaTrabalho")?.Motivo ?? "o driver não aceita";
        nitidezMotivo.Visibility = aceita ? Visibility.Collapsed : Visibility.Visible;
        var nivel = Lida("ampliacaoVideoNivel");
        if (nivel is { Disponivel: true }) { ampliacao.Max = nivel.Max; ampliacao.Passo = Math.Max(1, nivel.Passo); }
        double v = g.AmpliacaoVideo ?? Lida("ampliacaoVideo")?.Atual == 1 ? g.AmpliacaoVideoNivel ?? nivel?.Atual ?? 0 : 0;
        ampliacao.Valor = v;
        ampliacaoTxt.Text = Jogos.Porcento(v);
        ampliacao.IsEnabled = AcoesJogos.Disponivel(Fx, "ampliacaoVideo");
        limparCache.IsEnabled = AcoesJogos.Disponivel(Fx, "limparCache");
    }

    string Texto(string campo, double v) => campo switch
    {
        "limiteEnergia" or "tensao" => (v > 0 ? "+" : "") + v.ToString("N0", K.Br),
        "clockMax" or "clockMemoria" when PorDesvio(campo) => (v > 0 ? "+" : "") + v.ToString("N0", K.Br),
        _ => v.ToString("N0", K.Br),
    };

    bool PorDesvio(string campo) => Fx?.Campos.GetValueOrDefault("placaDeVideo." + campo) is { Disponivel: true, Min: < 0 };

    bool DeFabrica(ConfigPlacaDeVideo g) => g.Modo is null && g.MemoriaRapida is null or false
        && Campos.All(x => Valor(g, x.Campo) is not int v || v == (x.Campo == "limiteEnergia" ? 0 : Fx?.Campos.GetValueOrDefault("placaDeVideo." + x.Campo)?.Padrao));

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

    int? Valor(ConfigPlacaDeVideo g, string campo) => campo switch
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
            if (Cfg?.PlacaDeVideo is { } g && !DeFabrica(g))
                await Fazer("placaDeVideo.padrao", null, "Placa de vídeo em modo automático, padrão de fábrica.");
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
        var c = Cfg;
        if (c is not null) PintarImagem(c);
        tituloMemoria.Text = PorDesvio("clockMemoria") ? "Desvio do clock da memória" : "Clock da memória";
        tituloClock.Text = PorDesvio("clockMax") ? "Desvio do clock máximo" : "Clock máximo";
        foreach (var (campo, nome, un, d, valor, rot, linha) in campos)
        {
            var f = Fx?.Campos.GetValueOrDefault("placaDeVideo." + campo);
            linha.Visibility = f is { Disponivel: true } ? Visibility.Visible : Visibility.Collapsed;
            if (f is not { Disponivel: true }) continue;
            d.Min = f.Min; d.Max = f.Max; d.Passo = Math.Max(1, f.Passo);
            double v = Valor(rascunho, campo) ?? f.Atual ?? f.Padrao ?? 0;
            d.Valor = v;
            valor.Text = Texto(campo, v) + " " + un;
            rot.Text = $"padrão {Validacao.Numero(f.Padrao ?? 0)}, de {Validacao.Numero(f.Min)} a {Validacao.Numero(f.Max)} {un}";
            d.IsEnabled = manual;
            linha.Opacity = manual ? 1 : 0.55;
        }
        var fr = Fx?.Campos.GetValueOrDefault("placaDeVideo.memoriaRapida");
        linhaRapida.Visibility = fr is { Disponivel: true } ? Visibility.Visible : Visibility.Collapsed;
        rapidaMem.Ligada = rascunho.MemoriaRapida ?? fr?.Atual == 1;
        rapidaMem.IsEnabled = manual;
        modo.Selecionar(manual ? "manual" : c?.PlacaDeVideo.Modo ?? "auto");
        modo.Mostrar("eficiencia", Fx?.Campos.GetValueOrDefault("placaDeVideo.modo") is { Disponivel: true });
        curvaModo.IsEnabled = c?.PlacaDeVideo.Modo is null;
        bool nvidia = Fx?.Pecas.PlacaDeVideo.Fabricante == Fabricante.Nvidia, propria = c?.Ventoinhas.Gpu.Modo == "curva";
        MostrarCurva(Est?.Gpu);
        var menor = Fx?.Campos.GetValueOrDefault("ventoinhas.gpu.velocidade")?.Min ?? 0;
        notaCurva.Text = c?.PlacaDeVideo.Modo is not null ? "No modo de eficiência, a curva é a do fabricante."
            : nvidia && propria && menor > 0 ? $"A placa não gira abaixo de {menor:0}%: pontos menores ficam nesse valor." : "";
        notaCurva.Visibility = notaCurva.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        notaDesempenho.Text = NotaFabricante + (PorDesvio("clockMemoria") ? " O desvio da memória usa a escala do driver: o clock exibido pode mudar só a metade do número." : "");
        aplicar.IsEnabled = manual && c is not null && Json.Texto(rascunho) != Json.Texto(c.PlacaDeVideo);
        bool Vale(string k) => Fx?.Campos.GetValueOrDefault(k) is { Disponivel: true };
        linhaZero.Visibility = Vale("ventoinhas.gpu.paradaEmRepouso") ? Visibility.Visible : Visibility.Collapsed;
        cartaoVentoinhas.Visibility = Vale("ventoinhas.gpu.velocidade") ? Visibility.Visible : Visibility.Collapsed;
        cartaoAssistente.Visibility = Vale("placaDeVideo.tensao") ? Visibility.Visible : Visibility.Collapsed;
    }

    Border MontarVentoinhas()
    {
        zero = new Chave();
        zero.Mudou += on => _ = Gravar(c => c.Ventoinhas.Gpu.ParadaEmRepouso = on, on ? "Ventoinhas da placa param em repouso." : "Ventoinhas da placa em rotação contínua.");
        curva = new GraficoCurva(30, 100, false, P.Gpu) { Height = 110 };
        fundoCurva = new Border { Background = P.PocoEscuro, CornerRadius = new CornerRadius(8), Child = curva, Padding = new Thickness(0, 4, 0, 0) };
        curvaModo = new Segmentado(new[] { ("auto", "Do driver"), ("curva", "Própria") }, 30);
        curvaModo.Escolheu += v => _ = ModoCurva(v);
        gradePontos = new Grid();
        var cols = new List<UIElement>();
        for (int i = 0; i < 5; i++)
        {
            var t = new CampoNum(null, "°C", double.NaN, 30) { Width = double.NaN, AceitaVazio = false };
            var p = new CampoNum(null, "%", double.NaN, 30) { Width = double.NaN, AceitaVazio = false };
            int k = i;
            t.Confirmou += v => _ = Ponto(k, v, null);
            p.Confirmou += v => _ = Ponto(k, null, v);
            pontos.Add((t, p));
            cols.Add(K.Col(4, t, p));
        }
        gradePontos.Children.Add(K.Iguais(5, 6, cols));
        linhaZero = K.LinhaAjuste("Parar em repouso", zero, 40, 40);
        return cartaoVentoinhas = K.Cartao(K.Col(10, K.Titulo("Ventoinhas da placa"),
            linhaZero,
            K.LinhaAjuste("Curva", curvaModo, 196, 40),
            fundoCurva, gradePontos, notaCurva = K.Nota("")));
    }

    async Task ModoCurva(string v)
    {
        await Gravar(c =>
        {
            c.Ventoinhas.Gpu.Modo = v;
            if (v == "curva" && c.Ventoinhas.Gpu.Curva.Count != 5) c.Ventoinhas.Gpu.Curva = Padroes.CurvaGpu("equilibrado");
        }, v == "curva" ? "Curva personalizada nas ventoinhas da placa." : "Ventoinhas da placa com a curva do driver.");
    }

    async Task Ponto(int i, double? t, double? p)
    {
        await Gravar(c =>
        {
            var cv = c.Ventoinhas.Gpu.Curva;
            if (cv.Count != 5) cv = c.Ventoinhas.Gpu.Curva = Padroes.CurvaGpu("equilibrado");
            if (t is double tt) cv[i].T = tt;
            if (p is double pp) cv[i].P = pp;
            c.Ventoinhas.Gpu.Curva = cv.OrderBy(x => x.T).ToList();
            c.Ventoinhas.Gpu.Modo = "curva";
        });
    }

    Border MontarAssistente()
    {
        assistTxt = new TextBlock { Text = "Clock mais alto sustentado, com menos calor e ruído no mesmo consumo. Reduz a tensão em etapas de 10 mV, testa a estabilidade em cada uma e grava uma etapa acima da última aprovada, como margem de segurança.", Foreground = P.Secundario, TextWrapping = TextWrapping.Wrap, FontSize = P.F(14), LineHeight = P.F(19.6) };
        assistBotao = Botao.Cheio("Começar", () => _ = Assistente(), 36);
        assistBotao.Width = 200; assistBotao.HorizontalAlignment = HorizontalAlignment.Left;
        return cartaoAssistente = K.Cartao(K.Col(8, K.Titulo("Assistente de redução de tensão"), assistTxt, assistBotao));
    }

    async Task Assistente()
    {
        if (Est?.Tarefa is { Rodando: true }) { await Fazer("tarefa.cancelar", null, "Cancelamento pedido."); return; }
        await Fazer("placaDeVideo.assistente", null, "Assistente de tensão iniciado. A placa permanece em carga total por alguns minutos.");
    }

    protected override void Config(Config c)
    {
        rascunho = Json.Copia(c.PlacaDeVideo);
        var ajuste = Json.Texto(c.PlacaDeVideo);
        manual = c.PlacaDeVideo.Modo is null && (manual && ajuste == ajusteGuardado || !DeFabrica(c.PlacaDeVideo));
        ajusteGuardado = ajuste;
        Atualizar();
        zero.Ligada = c.Ventoinhas.Gpu.ParadaEmRepouso ?? Fx?.Campos.GetValueOrDefault("ventoinhas.gpu.paradaEmRepouso")?.Atual == 1;
        bool propria = c.PlacaDeVideo.Modo is null && c.Ventoinhas.Gpu.Modo == "curva";
        curvaModo.Selecionar(propria ? "curva" : "auto");
        var pts = propria && c.Ventoinhas.Gpu.Curva.Count == 5 ? c.Ventoinhas.Gpu.Curva : null;
        for (int i = 0; i < 5; i++)
        {
            pontos[i].t.Definir(pts?[i].T); pontos[i].p.Definir(pts?[i].P);
            pontos[i].t.IsEnabled = pontos[i].p.IsEnabled = pts is not null;
        }
        gradePontos.Visibility = pts is null ? Visibility.Collapsed : Visibility.Visible;
        MostrarCurva(Est?.Gpu);
    }

    void MostrarCurva(LeituraGpu? g)
    {
        // Na NVIDIA a ventoinha segue a temperatura do núcleo.
        var temperatura = Fx?.Pecas.PlacaDeVideo.Fabricante == Fabricante.Nvidia ? g?.Temp : g?.TempMaisQuente;
        var menor = Fx?.Campos.GetValueOrDefault("ventoinhas.gpu.velocidade")?.Min ?? 0;
        var emUso = Cfg is { PlacaDeVideo.Modo: null, Ventoinhas.Gpu: { Modo: "curva", Curva: { Count: 5 } propria } }
            ? propria.Select(p => new Ponto(p.T, Math.Max(p.P, menor))).ToList() : Fx?.Gpu?.CurvaVentoinha;
        fundoCurva.Visibility = emUso is null ? Visibility.Collapsed : Visibility.Visible;
        if (emUso is not null) curva.Mostrar(emUso, temperatura, P.Gpu);
    }

    public override void NovasFaixas(Faixas f) { MostrarAjustes(); Atualizar(); }

    public override void Estado(Estado e)
    {
        var g = e.Gpu;
        var cor = CorGpu(g.TempMaisQuente);
        quente.Text = K.N(g.TempMaisQuente); quente.Foreground = cor;
        notaQuente.Text = NotaGpu(g);
        medidor.Valor(null, cor);
        var lim = ConsumoMaximoGpu;
        var vramTotal = VramTotalGpu(g);
        void L(string id, double? v, string refer, double? fracao, int casas = 0) { var x = leituras[id]; x.v.Text = K.N(v, casas); x.refer.Text = " " + refer; x.b.Valor(fracao); }
        L("nucleo", g.Temp, "°C", null);
        L("consumo", g.ConsumoTotal ?? g.Consumo, lim is double limiteConsumo ? $"W de {limiteConsumo:0}" : "W", Proporcao(g.ConsumoTotal ?? g.Consumo, lim));
        // O driver não informa o clock máximo real: a faixa do desvio e o teto da leitura não são o boost da placa.
        L("clock", g.Clock, g.ClockMaiorMedido is double maior ? $"MHz/{K.N(maior)}" : "MHz", Proporcao(g.Clock, g.ClockMaiorMedido));
        leituraClock.ToolTip = g.ClockMaiorMedido is double m ? $"{K.N(m)} MHz é o maior clock já medido nesta placa" : null;
        L("vram", g.VramUsada, $"GB de {K.N(vramTotal)}", Proporcao(g.VramUsada, vramTotal), 1);
        L("memoria", g.TempMemoria, "°C", null);
        colunas["consumo"].Visibility = SemLeitura(g.ConsumoTotal ?? g.Consumo) ? Visibility.Collapsed : Visibility.Visible;
        colunas["memoria"].Visibility = SemLeitura(g.TempMemoria) ? Visibility.Collapsed : Visibility.Visible;
        fan.Rpm(g.FanRpm);
        fanTxt.Text = g.FanRpm is < 60 ? "paradas" : $"{K.N(g.FanRpm)} rpm";
        MostrarCurva(g);
        if (e.Tarefa is { } t && t.Nome.Contains("tensão"))
        {
            assistBotao.TextoBotao = t.Rodando ? "Cancelar" : "Começar";
            if (t.Rodando) assistTxt.Text = $"{t.Progresso * 100:0}%. {t.Etapa}";
            else if (t.Resultado is not null) assistTxt.Text = t.Resultado;
        }
    }
}
