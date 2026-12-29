using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Monitores : Tela
{
    static readonly (string Chave, string Nome, string Desc)[] Chaves =
    {
        ("freesync", "FreeSync", "elimina o rasgo de imagem"),
        ("vsr", "Resolução virtual", "renderiza acima da resolução e reduz"),
        ("escalaGpu", "Escala pela placa de vídeo", "no lugar da escala do monitor"),
        ("escalaInteira", "Escala inteira", "múltiplos inteiros, sem borrão"),
        ("atualizacaoDinamica", "Atualização dinâmica", "taxa reduzida com imagem estática"),
        ("variBright", "Vari-Bright", "brilho adaptado ao conteúdo"),
    };

    static readonly (string Chave, string Nome, double Padrao, double Min, double Max, double Passo, string Un)[] Cores =
    {
        ("brilho", "Brilho", 0, -100, 100, 1, ""), ("contraste", "Contraste", 100, 0, 200, 1, ""), ("saturacao", "Saturação", 100, 0, 200, 1, ""),
        ("matiz", "Matiz", 0, -30, 30, 1, "°"), ("temperatura", "Temperatura da cor", 6500, 4000, 10000, 100, " K"),
    };

    static readonly (string Valor, string Texto)[] Profundidades = { ("6", "6 bits"), ("8", "8 bits"), ("10", "10 bits"), ("12", "12 bits") };
    static readonly (string Valor, string Texto)[] Formatos = { ("rgb-completo", "RGB completo"), ("rgb-limitado", "RGB limitado"), ("ycbcr444", "YCbCr 4:4:4"), ("ycbcr422", "YCbCr 4:2:2"), ("ycbcr420", "YCbCr 4:2:0") };

    string? telaId;
    List<AjusteTela> lidas = new();
    Leituras resumo = null!;
    Escolha monitor = null!, hz = null!, escala = null!, profundidade = null!, formato = null!;
    Cartao cartaoImagem = null!, cartaoCor = null!, cartaoResolucoes = null!;
    Linha linhaHz = null!, linhaEscala = null!, linhaVariNivel = null!, linhaProfundidade = null!, linhaFormato = null!, linhaNova = null!;
    readonly Dictionary<string, (Chave c, Linha linha)> chaves = new();
    readonly Dictionary<string, (Deslizante d, Linha linha)> cores = new();
    readonly List<(Color cor, Border b)> amostras = new();
    Deslizante variNivel = null!;
    Border gradiente = null!;
    Botao zerar = null!, criar = null!;
    CampoNum largura = null!, altura = null!, taxa = null!;
    Pilha criadas = null!;

    static string NomeSincronia => Fx?.NomeSincronia() ?? "FreeSync";

    protected override FrameworkElement Montar() => Blocos();

    internal Pilha Blocos()
    {
        monitor = new Escolha(P.Longo) { HorizontalAlignment = HorizontalAlignment.Left };
        monitor.Escolheu += id => { telaId = id; Atualizar(); };
        resumo = new Leituras(("monitor", "Monitor", null), ("resolucao", "Resolução", null), ("hz", "Atualização", null), ("sincronia", "FreeSync", null));
        cartaoImagem = MontarImagem();
        cartaoCor = MontarCor();
        cartaoResolucoes = MontarResolucoes();
        return new Pilha(Paleta.Vao, monitor, resumo, new Lado(Paleta.Vao, cartaoImagem, cartaoCor), cartaoResolucoes);
    }

    Cartao MontarImagem()
    {
        var cartao = new Cartao("Imagem", null);
        hz = new Escolha(P.Medio);
        hz.Escolheu += v => _ = Mudar(a => a.Hz = double.Parse(v, CultureInfo.InvariantCulture), $"Monitor em {v.Replace('.', ',')} Hz.");
        cartao.Com(linhaHz = new Linha("Taxa de atualização", null, hz));
        foreach (var (chave, nome, desc) in Chaves)
        {
            var c = new Chave();
            c.Mudou += on => _ = Mudar(a => Definir(a, chave, on), $"{(chave == "freesync" ? NomeSincronia : nome)}: {(on ? "ligado" : "desligado")}.");
            var linha = new Linha(nome, desc, c);
            chaves[chave] = (c, linha);
            cartao.Com(linha);
            if (chave == "escalaGpu")
            {
                escala = new Escolha(P.Medio, new[] { ("preservar", "Manter proporção"), ("tela-cheia", "Tela cheia"), ("centralizado", "Centralizada") });
                escala.Escolheu += v => _ = Mudar(a => a.ModoEscala = v, "Modo de escala atualizado.");
                cartao.Com(linhaEscala = new Linha("Modo de escala", "requer a escala pela placa", escala));
            }
            if (chave == "variBright")
            {
                variNivel = new Deslizante(1, 5, 1, v => $"{v:0} de 5", P.Medio);
                variNivel.Mudou += v => _ = Mudar(a => a.VariBrightNivel = (int)v - 1, $"Vari-Bright no nível {v:0} de 5.");
                cartao.Com(linhaVariNivel = new Linha("Intensidade do Vari-Bright", "5 é a maior economia", variNivel));
            }
        }
        profundidade = new Escolha(P.Medio, Profundidades) { SemValor = "–" };
        profundidade.Escolheu += v => _ = Mudar(a => a.ProfundidadeCor = int.Parse(v), $"Profundidade de cor em {v} bits.");
        formato = new Escolha(P.Medio, Formatos) { SemValor = "–" };
        formato.Escolheu += v => _ = Mudar(a => a.FormatoPixel = v, "Formato de cor atualizado.");
        return cartao.Com(linhaProfundidade = new Linha("Profundidade de cor", null, profundidade), linhaFormato = new Linha("Formato de cor", null, formato));
    }

    Cartao MontarCor()
    {
        zerar = Botao.Contorno("Restaurar padrão", () => _ = Mudar(a => { foreach (var c in Cores) Cor(a, c.Chave, (int)Padrao(c.Chave, c.Padrao)); }, "Cor do monitor restaurada ao padrão."));
        Grid Amostras(params string[] hex)
        {
            var g = new Grid();
            foreach (var h in hex)
            {
                var b = new Border();
                Grid.SetColumn(b, g.ColumnDefinitions.Count);
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.Children.Add(b);
                amostras.Add((Paleta.Cor(h).Color, b));
            }
            return g;
        }
        gradiente = new Border();
        var previa = new Grid { MinHeight = 88, Margin = new Thickness(0, 0, 0, 10), ToolTip = "Prévia aproximada" };
        foreach (var (e, parte) in new (UIElement, double)[] { (Amostras("#BFBFBF", "#BFBF00", "#00BFBF", "#00BF00", "#BF00BF", "#BF0000", "#0000BF"), 3), (gradiente, 1), (Amostras("#E8B088", "#3A6F3A", "#6A8FC8"), 1) })
        {
            Grid.SetRow(e, previa.RowDefinitions.Count);
            previa.RowDefinitions.Add(new RowDefinition { Height = new GridLength(parte, GridUnitType.Star) });
            previa.Children.Add(e);
        }
        previa.SizeChanged += (_, e) => previa.Clip = new RectangleGeometry(new Rect(e.NewSize), Paleta.Raio, Paleta.Raio);
        var cartao = new Cartao("Cor", zerar, Pilha.Cresce(previa));
        foreach (var (chave, nome, _, min, max, passo, un) in Cores)
        {
            string Texto(double v) => v.ToString("N0", K.Br) + un;
            var d = new Deslizante(min, max, passo, Texto, P.Longo);
            d.Movendo += _ => PintarPrevia();
            d.Mudou += v => _ = Mudar(a => Cor(a, chave, (int)v), $"{nome}: {Texto(v)}.");
            var linha = new Linha(nome, null, d);
            cores[chave] = (d, linha);
            cartao.Com(linha);
        }
        return cartao;
    }

    Cartao MontarResolucoes()
    {
        CampoNum Campo(string un) { var c = new CampoNum(un); c.Digitou += () => criar.IsEnabled = Pedida() is not null; return c; }
        criar = Botao.Contorno("Criar", () => { if (Pedida() is { } r) _ = Resolucao("criar", r); });
        criar.IsEnabled = false;
        largura = Campo("px"); altura = Campo("px"); taxa = Campo("Hz");
        criadas = new Pilha(0);
        return new Cartao("Resoluções criadas", null, linhaNova = new Linha("Nova resolução", null, K.Lin(8, largura, K.T("×", 15, P.Apagado), altura, taxa, criar)), criadas);
    }

    ResolucaoPropria? Pedida() => largura.Escrito is double l && altura.Escrito is double a && taxa.Escrito is double t && l > 0 && a > 0 && t > 0
        ? new ResolucaoPropria { Largura = (int)l, Altura = (int)a, Hz = (int)t } : null;

    async Task Resolucao(string acao, ResolucaoPropria r)
    {
        var resposta = await App.Lig.Pedir("tela.resolucao", Ligacao.Args(("acao", acao), ("largura", r.Largura), ("altura", r.Altura), ("hz", r.Hz), ("tela", telaId)));
        App.Janela?.Aviso(resposta.Ok ? Json.Ler<string>(resposta.Dados) ?? "" : resposta.Erro ?? "Resolução recusada.", !resposta.Ok);
        if (!resposta.Ok || acao != "criar") return;
        foreach (var c in new[] { largura, altura, taxa }) c.Definir(null);
        criar.IsEnabled = false;
    }

    static void Definir(AjusteTela a, string chave, bool v)
    {
        switch (chave)
        {
            case "freesync": a.FreeSync = v; break;
            case "vsr": a.Vsr = v; break;
            case "escalaGpu": a.EscalaGpu = v; if (!v) a.EscalaInteira = null; break;
            case "escalaInteira": a.EscalaInteira = v; break;
            case "atualizacaoDinamica": a.AtualizacaoDinamica = v; break;
            case "variBright": a.VariBright = v; break;
        }
    }

    static bool? Valor(AjusteTela? a, string chave) => a is null ? null : chave switch
    {
        "freesync" => a.FreeSync, "vsr" => a.Vsr, "escalaGpu" => a.EscalaGpu, "escalaInteira" => a.EscalaInteira,
        "atualizacaoDinamica" => a.AtualizacaoDinamica, "variBright" => a.VariBright, _ => null,
    };

    static int? Cor(AjusteTela? a, string chave) => a is null ? null : chave switch
    {
        "brilho" => a.Brilho, "contraste" => a.Contraste, "saturacao" => a.Saturacao, "matiz" => a.Matiz, "temperatura" => a.Temperatura, _ => null,
    };

    static void Cor(AjusteTela a, string chave, int v)
    {
        switch (chave)
        {
            case "brilho": a.Brilho = v; break;
            case "contraste": a.Contraste = v; break;
            case "saturacao": a.Saturacao = v; break;
            case "matiz": a.Matiz = v; break;
            case "temperatura": a.Temperatura = v; break;
        }
    }

    InfoTela? Info => Fx?.Telas.FirstOrDefault(t => t.Id == telaId);
    static AjusteTela? Ajuste(Config? c, string? id) => c?.Telas.Lista.FirstOrDefault(x => x.Id == id);

    Task<bool> Mudar(Action<AjusteTela> mudar, string ok)
    {
        if (Info is not { } info) return Task.FromResult(false);
        return Gravar(c =>
        {
            var a = Ajuste(c, info.Id);
            if (a is null) c.Telas.Lista.Add(a = new AjusteTela { Id = info.Id, Nome = info.Nome });
            mudar(a);
        }, ok, "telas");
    }

    // Aproximação: brilho multiplica, contraste afasta do meio, saturação afasta do cinza, matiz gira em torno do cinza, temperatura puxa para vermelho ou azul.
    static Color Transformar(Color c, double bri, double con, double sat, double mat, double tem)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double f = 1 + bri / 200; r *= f; g *= f; b *= f;
        double k = con / 100; r = (r - 0.5) * k + 0.5; g = (g - 0.5) * k + 0.5; b = (b - 0.5) * k + 0.5;
        double l = 0.2126 * r + 0.7152 * g + 0.0722 * b, s = sat / 100;
        r = l + (r - l) * s; g = l + (g - l) * s; b = l + (b - l) * s;
        double cos = Math.Cos(mat * Math.PI / 180), sen = Math.Sin(mat * Math.PI / 180) / Math.Sqrt(3), m = (r + g + b) / 3 * (1 - cos);
        (r, g, b) = (r * cos + m + (b - g) * sen, g * cos + m + (r - b) * sen, b * cos + m + (g - r) * sen);
        double q = (6500 - tem) / 2500;
        r *= 1 + 0.10 * q; g *= 1 - 0.02 * q; b *= 1 - 0.22 * q;
        static byte B(double x) => (byte)Math.Round(Math.Clamp(x, 0, 1) * 255);
        return Color.FromRgb(B(r), B(g), B(b));
    }

    double Padrao(string chave, double deFabrica) => Campo($"telas.{telaId}.{chave}")?.Padrao ?? deFabrica;

    void PintarPrevia()
    {
        double bri = cores["brilho"].d.Valor, con = cores["contraste"].d.Valor, sat = cores["saturacao"].d.Valor, mat = cores["matiz"].d.Valor, tem = cores["temperatura"].d.Valor;
        Color T(Color c) => Transformar(c, bri, con, sat, mat, tem);
        foreach (var (c, b) in amostras) b.Background = new SolidColorBrush(T(c));
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 8; i++) { byte v = (byte)(i * 255 / 8); g.GradientStops.Add(new GradientStop(T(Color.FromRgb(v, v, v)), i / 8.0)); }
        gradiente.Background = g;
    }

    public override void NovaConfig(Config c) => Atualizar();
    public override void NovasFaixas(Faixas f) { Atualizar(); _ = LerDoDriver(); }

    public override void Mostrada()
    {
        base.Mostrada();
        _ = App.Lig.RelerFaixas();
        _ = LerDoDriver();
    }

    async Task LerDoDriver()
    {
        try { lidas = await App.Agente.LerTelas(); Atualizar(); }
        catch (Exception x) { RegistroJanela.Erro("Tela Monitores: leitura das telas", x); }
    }

    void Atualizar()
    {
        var telas = Fx?.Telas ?? new();
        if (telas.All(t => t.Id != telaId)) telaId = telas.FirstOrDefault()?.Id;
        monitor.Visivel(telas.Count > 1);
        monitor.Opcoes(telas.Select((t, i) => (t.Id, $"{i + 1}: {t.Nome}", (string?)(i == 0 ? "principal" : null))));
        monitor.Selecionar(telaId);
        var info = Info;
        var a = Ajuste(Cfg, telaId);
        var lida = lidas.FirstOrDefault(x => x.Id == telaId);
        bool S(string chave) => info?.Suporta.Contains(chave) == true;

        resumo.Definir("monitor", info?.Nome ?? "–", "");
        resumo.Definir("resolucao", info is null ? "–" : $"{info.Largura} × {info.Altura}", "");
        resumo.Definir("hz", K.N(a?.Hz ?? info?.Hz), "Hz");
        resumo.Nome("sincronia", NomeSincronia);
        resumo.Mostrar("sincronia", Fx?.AjustesDeVideo == true);
        resumo.Definir("sincronia", info is null ? "–" : S("freesync") ? (a?.FreeSync ?? lida?.FreeSync) switch { true => "ligado", false => "desligado", _ => "–" }
            : info.InformaSincronia ? "desligado" : "não detectado", "");

        linhaHz.Visivel(info is { Taxas.Count: > 1 });
        if (info is not null)
        {
            var atual = a?.Hz ?? info.Hz;
            hz.Opcoes(info.Taxas.OrderByDescending(x => x).Select(x => (x.ToString(CultureInfo.InvariantCulture), $"{K.N(x)} Hz")));
            hz.Selecionar(info.Taxas.Append(atual).OrderBy(x => Math.Abs(x - atual)).First().ToString(CultureInfo.InvariantCulture));
        }
        chaves["freesync"].linha.Nome = NomeSincronia;
        bool peloRsr = S("escalaGpu") && Cfg?.Jogos.Global.Rsr == true;
        foreach (var (chave, _, desc) in Chaves)
        {
            var (c, linha) = chaves[chave];
            var falta = Campo($"telas.{telaId}.{chave}")?.Motivo;
            bool travada = chave == "escalaGpu" && peloRsr;
            linha.Visivel(S(chave) || falta is not null);
            linha.Sub = travada ? "ligada pelo Radeon Super Resolution" : falta ?? desc;
            var v = travada ? true : Valor(a, chave) ?? Valor(lida, chave);
            c.Ligada = v == true;
            c.IsEnabled = !travada && S(chave) && v is not null;
        }
        linhaEscala.Visivel(S("modoEscala"));
        linhaEscala.Ligada = peloRsr || (a?.EscalaGpu ?? lida?.EscalaGpu) == true;
        escala.Selecionar(a?.ModoEscala ?? lida?.ModoEscala ?? "preservar");
        linhaVariNivel.Visivel(S("variBright") && (a?.VariBright ?? lida?.VariBright) == true);
        variNivel.Valor = (a?.VariBrightNivel ?? lida?.VariBrightNivel ?? Campo($"telas.{telaId}.variBrightNivel")?.Atual ?? 2) + 1;
        // Sem a lista do driver, mostra todas: o aviso de falha diz qual o monitor recusou.
        static IEnumerable<(string, string)> Aceitas((string Valor, string Texto)[] todas, List<string> aceitas) => todas.Where(o => aceitas.Count == 0 || aceitas.Contains(o.Valor));
        linhaProfundidade.Visivel(S("profundidadeCor"));
        profundidade.Opcoes(Aceitas(Profundidades, info?.Profundidades.Select(x => x.ToString()).ToList() ?? new()));
        profundidade.Selecionar((a?.ProfundidadeCor ?? lida?.ProfundidadeCor)?.ToString());
        linhaFormato.Visivel(S("formatoPixel"));
        formato.Opcoes(Aceitas(Formatos, info?.Formatos ?? new()));
        formato.Selecionar(a?.FormatoPixel ?? lida?.FormatoPixel);
        cartaoImagem.Visivel(cartaoImagem.Corpo.Children.OfType<Linha>().Any(l => l.Visibility == Visibility.Visible));

        cartaoResolucoes.Visivel(S("resolucoes"));
        linhaNova.Sub = info?.Limites is { Maior: { } maior } limites ? $"até {maior.Largura} × {maior.Altura} a {limites.TaxaMaxima(maior.Largura, maior.Altura)} Hz neste monitor" : null;
        criadas.Children.Clear();
        foreach (var r in info?.Resolucoes ?? new())
            criadas.Children.Add(new Linha($"{r.Largura} × {r.Altura} a {r.Hz} Hz", null, Botao.Contorno("Excluir", () => _ = Resolucao("excluir", r))));

        cartaoCor.Visivel(S("cor"));
        bool padrao = true;
        foreach (var (chave, _, deFabrica, min, max, passo, un) in Cores)
        {
            var (d, linha) = cores[chave];
            var f = Campo($"telas.{telaId}.{chave}");
            double p = f?.Padrao ?? deFabrica, v = Cor(a, chave) ?? Cor(lida, chave) ?? f?.Atual ?? p;
            if (f is { Disponivel: true }) d.Faixa(f.Min, f.Max, Math.Max(1, f.Passo)); else d.Faixa(min, max, passo);
            d.Valor = v;
            d.IsEnabled = f is { Disponivel: true };
            d.ToolTip = $"Padrão: {p.ToString("N0", K.Br)}{un}";
            linha.Sub = f is { Disponivel: false } ? f.Motivo : null;
            padrao &= v == p;
        }
        zerar.IsEnabled = !padrao;
        PintarPrevia();
    }
}
