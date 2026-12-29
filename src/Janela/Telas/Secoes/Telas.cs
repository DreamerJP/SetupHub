using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

// Valor mostrado: o guardado no SetupHub ou, sem ele, o que o driver tem agora.
sealed class Telas : Tela
{
    protected override string Id => "telas";
    string? telaId;
    StackPanel cartoesTelas = null!;
    readonly List<AjusteTela> lidas = new();
    Escolha hz = null!;
    Border linhaHz = null!;
    readonly Dictionary<string, (Chave c, Border linha)> chaves = new();
    Escolha escala = null!, profundidade = null!, formato = null!;
    Border linhaEscala = null!, linhaProfundidade = null!, linhaFormato = null!;
    Border linhaVariNivel = null!;
    Deslizante variNivel = null!;
    readonly Dictionary<string, (Deslizante d, TextBlock valor, TextBlock padrao)> cores = new();
    readonly List<(Color baseCor, Border b)> barras = new();
    Border gradiente = null!;
    Botao zerar = null!;
    StackPanel corpoCor = null!;
    TextBlock semCor = null!;
    Border cartaoCor = null!, cartaoResolucoes = null!;
    CampoNum largura = null!, altura = null!, taxa = null!;
    Botao criar = null!;
    StackPanel listaResolucoes = null!;
    TextBlock limitesResolucoes = null!;
    readonly Dictionary<string, TextBlock> descricoes = new();
    Grid gradeAjustes = null!;
    bool ComDriver => Fx?.AjustesDeVideo == true;
    readonly Dictionary<string, TextBlock> rotulos = new();
    string NomeSincronia => Fx?.NomeSincronia() ?? "FreeSync";
    bool CartaoCor(bool temCor) => ComDriver && (temCor || Fx?.Pecas.PlacaDeVideo.Fabricante != Fabricante.Nvidia);

    static readonly (string Chave, string Nome, string Desc)[] Chaves =
    {
        ("freesync", "FreeSync", "taxa variável; elimina o rasgo de imagem"),
        ("vsr", "Resolução virtual", "renderiza acima da resolução da tela e reduz"),
        ("escalaGpu", "Escala pela placa de vídeo", "dimensionamento feito pela placa, não pela tela"),
        ("escalaInteira", "Escala inteira", "ampliação por múltiplos inteiros, sem borrão"),
        ("atualizacaoDinamica", "Atualização dinâmica", "o Windows reduz a taxa com imagem estática"),
        ("variBright", "Vari-Bright", "brilho adaptativo ao conteúdo, para economia de energia"),
    };

    static readonly (string Chave, string Nome, double Padrao, string Un)[] Cores =
    {
        ("brilho", "Brilho", 0, ""), ("contraste", "Contraste", 100, ""), ("saturacao", "Saturação", 100, ""), ("matiz", "Matiz", 0, "°"), ("temperatura", "Temperatura da cor", 6500, " K"),
    };

    static readonly (string Valor, string Texto)[] Profundidades = { ("6", "6 bits"), ("8", "8 bits"), ("10", "10 bits"), ("12", "12 bits") };
    static readonly (string Valor, string Texto)[] Formatos = { ("rgb-completo", "RGB completo"), ("rgb-limitado", "RGB limitado"), ("ycbcr444", "YCbCr 4:4:4"), ("ycbcr422", "YCbCr 4:2:2"), ("ycbcr420", "YCbCr 4:2:0") };

    // Sem a lista do driver, mostra todas: o aviso de falha diz qual a tela recusou.
    static IEnumerable<(string, string)> Aceitas((string Valor, string Texto)[] todas, IEnumerable<string>? aceitas)
    {
        var l = aceitas?.ToList() ?? new();
        return todas.Where(o => l.Count == 0 || l.Contains(o.Valor)).Select(o => (o.Valor, o.Texto));
    }

    protected override FrameworkElement Montar()
    {
        Cabecalho("Telas", () => { int n = Fx?.Telas.Count ?? 0; return n == 1 ? "1 tela ligada" : $"{n} telas ligadas"; });
        cartoesTelas = new StackPanel();
        cartaoCor = MontarCor();
        var g = gradeAjustes = K.Grade("1* 1.4*", 12, K.Col(12, MontarImagem(), cartaoResolucoes = MontarResolucoes()), cartaoCor);
        foreach (UIElement x in g.Children) if (x is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Top;
        var raiz = K.Col(12, cartoesTelas, g);
        raiz.Margin = new Thickness(20, 12, 20, 20);
        return raiz;
    }

    void PintarTelas()
    {
        cartoesTelas.Children.Clear();
        var telas = Fx?.Telas ?? new();
        if (telas.Count == 0)
        {
            cartoesTelas.Children.Add(K.Cartao(K.Nota("Lendo as telas…")));
            return;
        }
        if (telaId is null || telas.All(t => t.Id != telaId)) telaId = telas[0].Id;
        for (int i = 0; i < telas.Count; i++)
        {
            var t = telas[i];
            bool on = t.Id == telaId;
            var icone = new Canvas { Width = 74, Height = 56 };
            icone.Children.Add(new Rectangle { Width = 70, Height = 42, RadiusX = 3, RadiusY = 3, Fill = P.PocoEscuro, Stroke = on && telas.Count > 1 ? P.Texto : P.BordaForte, StrokeThickness = 1.5, Margin = new Thickness(2, 2, 0, 0) });
            icone.Children.Add(new Path { Data = Geometry.Parse("M30 44v6h14v-6M24 52h26"), Stroke = P.BordaForte, StrokeThickness = 1.5 });
            var nome = K.Col(0, K.T(t.Nome, 17, P.Texto, FontWeights.SemiBold), K.T(i == 0 ? "tela principal, conectada à placa de vídeo" : "tela secundária, conectada à placa de vídeo", 12.5, P.Apagado));
            UIElement Dado(string rotulo, string valor) => K.Col(0, K.T(rotulo, 12.5, P.Apagado), K.T(valor, 24, P.Texto, P.PesoNumero, P.Numero));
            var ajuste = Ajuste(Cfg, t.Id);
            var lida = lidas.FirstOrDefault(x => x.Id == t.Id);
            bool? fs = ajuste?.FreeSync ?? lida?.FreeSync;
            var dados = new List<UIElement> { icone, nome, Dado("Resolução", $"{t.Largura} × {t.Altura}"), Dado("Atualização", $"{K.N(ajuste?.Hz ?? t.Hz)} Hz") };
            if (ComDriver)
                dados.Add(t.Suporta.Contains("freesync") ? Dado(NomeSincronia, fs is null ? "–" : fs.Value ? "ligado" : "desligado")
                    : Dado($"{NomeSincronia} no monitor", t.InformaSincronia ? "desligado" : "não detectado"));
            var grade = K.Grade(ComDriver ? "74 * 140 130 180" : "74 * 150 150", 18, dados.ToArray());
            grade.VerticalAlignment = VerticalAlignment.Center;
            var cartao = K.Cartao(grade, new Thickness(16, 14, 16, 14));
            cartao.Margin = new Thickness(0, 0, 0, i < telas.Count - 1 ? 12 : 0);
            if (telas.Count > 1)
            {
                var id = t.Id;
                cartao.Cursor = K.Mao;
                if (on) cartao.BorderBrush = P.Texto;
                cartao.MouseLeftButtonUp += (_, _) => { telaId = id; Atualizar(); };
            }
            cartoesTelas.Children.Add(cartao);
        }
    }

    static Border Linha(UIElement rotulo, UIElement controle, double largura) => K.LinhaAjuste(rotulo, controle, largura, 46);

    Border MontarImagem()
    {
        var corpo = new StackPanel();
        hz = new Escolha(Array.Empty<(string, string)>(), null);
        hz.Escolheu += v => _ = Mudar(a => a.Hz = double.Parse(v, System.Globalization.CultureInfo.InvariantCulture), $"Tela em {v.Replace('.', ',')} Hz.");
        linhaHz = Linha(K.T("Taxa de atualização"), hz, 150);
        corpo.Children.Add(linhaHz);
        foreach (var (chave, nome, desc) in Chaves)
        {
            var c = new Chave();
            var k = chave;
            c.Mudou += on => _ = Mudar(a => Definir(a, k, on), $"{(k == "freesync" ? NomeSincronia : nome)} {(on ? "ligado" : "desligado")}.");
            var rotulo = rotulos[chave] = K.T(nome);
            var linha = Linha(K.Col(0, rotulo, descricoes[chave] = K.T(desc, 12, P.Apagado)), c, 40);
            chaves[chave] = (c, linha);
            corpo.Children.Add(linha);
            if (chave == "escalaGpu")
            {
                escala = new Escolha(new[] { ("preservar", "Manter proporção"), ("tela-cheia", "Tela cheia"), ("centralizado", "Centralizada") }, null);
                escala.Escolheu += v => _ = Mudar(a => a.ModoEscala = v, "Modo de escala atualizado.");
                linhaEscala = Linha(K.Col(0, K.T("Modo de escala"), K.T("ajuste de imagens em resolução menor", 12, P.Apagado)), escala, 150);
                corpo.Children.Add(linhaEscala);
            }
            if (chave == "variBright")
            {
                variNivel = new Deslizante(0, 4, 1, 2);
                variNivel.Mudou += v => _ = Mudar(a => a.VariBrightNivel = (int)v, $"Vari-Bright no nível {v + 1:0} de 5.");
                linhaVariNivel = Linha(K.Col(0, K.T("Intensidade do Vari-Bright"), K.T("da maior fidelidade à maior economia", 12, P.Apagado)), variNivel, 150);
                corpo.Children.Add(linhaVariNivel);
            }
        }
        profundidade = new Escolha(Profundidades, null);
        profundidade.Escolheu += v => _ = Mudar(a => a.ProfundidadeCor = int.Parse(v), $"Profundidade de cor em {v} bits.");
        linhaProfundidade = Linha(K.T("Profundidade de cor"), profundidade, 150);
        formato = new Escolha(Formatos, null);
        formato.Escolheu += v => _ = Mudar(a => a.FormatoPixel = v, "Formato de cor atualizado.");
        linhaFormato = Linha(K.T("Formato de cor"), formato, 150);
        corpo.Children.Add(linhaProfundidade);
        corpo.Children.Add(linhaFormato);
        var titulo = K.Titulo("Imagem"); titulo.MinHeight = 34; titulo.VerticalAlignment = VerticalAlignment.Center;
        var tit = new Border { Height = 34, Child = titulo };
        titulo.Padding = new Thickness(0, 7, 0, 0);
        return K.Cartao(K.Col(0, tit, corpo), new Thickness(16, 12, 16, 6));
    }

    Border MontarResolucoes()
    {
        CampoNum Campo() { var c = new CampoNum(null, "", 66); c.Digitou += () => criar.IsEnabled = Pedida() is not null; return c; }
        criar = Botao.Contorno("Criar", () => { if (Pedida() is { } r) _ = Resolucao("criar", r); }, 32);
        criar.Width = 74; criar.IsEnabled = false;
        largura = Campo(); altura = Campo(); taxa = Campo();
        TextBlock Entre(string s) { var t = K.T(s, 14, P.Apagado); t.Margin = new Thickness(7, 0, 7, 0); t.VerticalAlignment = VerticalAlignment.Center; return t; }
        var pedido = new WrapPanel { Children = { criar, Entre(""), largura, Entre("×"), altura, Entre("a"), taxa, Entre("Hz") } };
        listaResolucoes = new StackPanel();
        limitesResolucoes = K.Nota("");
        return K.Cartao(K.Col(10, K.Titulo("Resoluções criadas"), pedido, listaResolucoes, limitesResolucoes), new Thickness(16, 12, 16, 14));
    }

    ResolucaoPropria? Pedida() => largura?.Escrito is double l && altura?.Escrito is double a && taxa?.Escrito is double t && l > 0 && a > 0 && t > 0
        ? new ResolucaoPropria { Largura = (int)l, Altura = (int)a, Hz = (int)t } : null;

    async Task Resolucao(string acao, ResolucaoPropria r)
    {
        var resposta = await App.Lig.Pedir("tela.resolucao", Ligacao.Args(("acao", acao), ("largura", r.Largura), ("altura", r.Altura), ("hz", r.Hz), ("tela", telaId)));
        App.Janela?.Aviso(resposta.Ok ? Json.Ler<string>(resposta.Dados) ?? "" : resposta.Erro ?? "Recusado.", !resposta.Ok);
        if (resposta.Ok && acao == "criar") foreach (var c in new[] { largura, altura, taxa }) c.Definir(null);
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

    static AjusteTela? Ajuste(Config? c, string? id) => c?.Telas.Lista.FirstOrDefault(x => x.Id == id);

    async Task<bool> Mudar(Action<AjusteTela> mudar, string ok)
    {
        var info = Fx?.Telas.FirstOrDefault(t => t.Id == telaId);
        var c = Cfg;
        if (info is null || c is null) return false;
        var n = Json.Copia(c);
        var a = n.Telas.Lista.FirstOrDefault(x => x.Id == info.Id);
        if (a is null) n.Telas.Lista.Add(a = new AjusteTela { Id = info.Id, Nome = info.Nome });
        mudar(a);
        var r = await App.Lig.Pedir("config.gravar", Ligacao.Args(("config", Json.Elemento(n)), ("origem", "telas")));
        if (!r.Ok) { App.Janela?.Aviso(r.Erro ?? "Recusado.", true); return false; }
        var res = Json.Ler<ResultadoAplicar>(r.Dados);
        if (res is { Falhas.Count: > 0 }) App.Janela?.Aviso("Falhou: " + string.Join("; ", res.Falhas), true);
        else App.Janela?.Aviso(ok);
        return true;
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

    static LinearGradientBrush Gradiente(Func<Color, Color> t)
    {
        var gr = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 8; i++) { byte v = (byte)(i * 255 / 8); gr.GradientStops.Add(new GradientStop(t(Color.FromRgb(v, v, v)), i / 8.0)); }
        return gr;
    }

    Border MontarCor()
    {
        zerar = Botao.Contorno("Voltar ao padrão", () => _ = Mudar(a => { foreach (var (k, _, p, _) in Cores) Cor(a, k, (int)(Padrao(k) ?? p)); }, "Cor da tela de volta ao padrão."), 32);
        var cab = K.Grade("* 150", 10, K.Titulo("Cor personalizada"), zerar);
        cab.MinHeight = 34;
        var barrasGrade = new Grid { Height = 64 };
        foreach (var hex in new[] { "#C0C0C0", "#C0C000", "#00C0C0", "#00C000", "#C000C0", "#C00000", "#0000C0" })
        {
            barrasGrade.ColumnDefinitions.Add(new ColumnDefinition());
            var b = new Border();
            Grid.SetColumn(b, barrasGrade.ColumnDefinitions.Count - 1);
            barrasGrade.Children.Add(b);
            barras.Add(((Color)ColorConverter.ConvertFromString(hex), b));
        }
        gradiente = new Border { Height = 22 };
        var amostras = new Grid { Height = 30 };
        foreach (var hex in new[] { "#E8B28A", "#3A6E3A", "#6A8FC7" })
        {
            amostras.ColumnDefinitions.Add(new ColumnDefinition());
            var b = new Border();
            Grid.SetColumn(b, amostras.ColumnDefinitions.Count - 1);
            amostras.Children.Add(b);
            barras.Add(((Color)ColorConverter.ConvertFromString(hex), b));
        }
        var previa = new Border { CornerRadius = new CornerRadius(8), BorderBrush = P.BordaForte, BorderThickness = new Thickness(1), ClipToBounds = true, Child = K.Col(0, barrasGrade, gradiente, amostras) };
        previa.Clip = null;
        var linhas = new StackPanel();
        foreach (var (chave, nome, padrao, un) in Cores)
        {
            var d = new Deslizante(0, 100, 1, 0);
            var v = K.T("", 19, P.Texto, P.PesoNumero, P.Numero); v.HorizontalAlignment = HorizontalAlignment.Right;
            var pd = K.T("", 11.5, P.Apagado);
            var k = chave; var u = un;
            d.Movendo += x => { v.Text = x.ToString("N0", K.Br) + u; PintarPrevia(); };
            d.Mudou += x => _ = Mudar(a => Cor(a, k, (int)x), $"{nome}: {x.ToString("N0", K.Br)}{u}.");
            cores[chave] = (d, v, pd);
            var g = K.Grade("150 * 70", 12, K.Col(0, K.T(nome), pd), d, v);
            g.VerticalAlignment = VerticalAlignment.Center;
            linhas.Children.Add(new Border { MinHeight = P.E(44), BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Child = g });
        }
        semCor = K.Nota("Ajuste de cor não suportado pelo driver nesta tela.");
        corpoCor = K.Col(10, previa, linhas, K.Nota("Prévia aproximada. O resultado real é exibido na tela ao aplicar."));
        return K.Cartao(K.Col(10, cab, corpoCor, semCor), new Thickness(16, 12, 16, 14));
    }

    double? Padrao(string chave) => Fx?.Campos.GetValueOrDefault($"telas.{telaId}.{chave}")?.Padrao;

    void PintarPrevia()
    {
        double bri = cores["brilho"].d.Valor, con = cores["contraste"].d.Valor, sat = cores["saturacao"].d.Valor, mat = cores["matiz"].d.Valor, tem = cores["temperatura"].d.Valor;
        Color T(Color c) => Transformar(c, bri, con, sat, mat, tem);
        foreach (var (c, b) in barras) b.Background = new SolidColorBrush(T(c));
        gradiente.Background = Gradiente(T);
    }

    protected override void Config(Config c) => Atualizar();
    public override void NovasFaixas(Faixas f) { Atualizar(); LerDoDriver(); }

    public override void Mostrada()
    {
        base.Mostrada();
        _ = App.Lig.RelerFaixas();
        LerDoDriver();
    }

    async void LerDoDriver()
    {
        try
        {
            var l = await App.Agente.LerTelas();
            lidas.Clear(); lidas.AddRange(l);
            Atualizar();
        }
        catch (Exception x) { RegistroJanela.Erro("Tela Telas: leitura das telas", x); }
    }

    void Atualizar()
    {
        PintarTelas();
        var info = Fx?.Telas.FirstOrDefault(t => t.Id == telaId);
        var a = Ajuste(Cfg, telaId);
        var lida = lidas.FirstOrDefault(x => x.Id == telaId);
        bool S(string chave) => info?.Suporta.Contains(chave) == true;
        Visibility V(bool sim) => sim ? Visibility.Visible : Visibility.Collapsed;

        linhaHz.Visibility = V(info is { Taxas.Count: > 1 });
        if (info is not null)
        {
            var atual = a?.Hz ?? info.Hz;
            var taxas = info.Taxas.OrderByDescending(x => x).ToList();
            hz.Opcoes(taxas.Select(x => (x.ToString(System.Globalization.CultureInfo.InvariantCulture), $"{K.N(x)} Hz")),
                taxas.OrderBy(x => Math.Abs(x - atual)).Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture)).FirstOrDefault());
        }
        rotulos["freesync"].Text = NomeSincronia;
        foreach (var (chave, _, desc) in Chaves)
        {
            var (c, linha) = chaves[chave];
            var falta = Fx?.Campos.GetValueOrDefault($"telas.{telaId}.{chave}")?.Motivo;
            linha.Visibility = V(S(chave) || falta is not null);
            bool peloRsr = chave == "escalaGpu" && S(chave) && Cfg?.Jogos.Global.Rsr == true;
            descricoes[chave].Text = peloRsr ? "ligada enquanto o Radeon Super Resolution estiver ligado" : falta ?? desc;
            var v = peloRsr ? true : Valor(a, chave) ?? Valor(lida, chave);
            c.Ligada = v == true;
            c.IsEnabled = !peloRsr && S(chave) && (v is not null || a is not null);
        }
        bool escalaGpu = Cfg?.Jogos.Global.Rsr == true || (a?.EscalaGpu ?? lida?.EscalaGpu) == true;
        linhaEscala.Visibility = V(S("modoEscala"));
        escala.Selecionar(a?.ModoEscala ?? lida?.ModoEscala ?? "preservar");
        escala.IsEnabled = escalaGpu;
        linhaVariNivel.Visibility = V(S("variBright") && (a?.VariBright ?? lida?.VariBright) == true);
        variNivel.Valor = a?.VariBrightNivel ?? lida?.VariBrightNivel ?? Fx?.Campos.GetValueOrDefault($"telas.{telaId}.variBrightNivel")?.Atual ?? 2;
        linhaProfundidade.Visibility = V(S("profundidadeCor"));
        profundidade.Opcoes(Aceitas(Profundidades, info?.Profundidades.Select(x => x.ToString())), (a?.ProfundidadeCor ?? lida?.ProfundidadeCor)?.ToString());
        linhaFormato.Visibility = V(S("formatoPixel"));
        formato.Opcoes(Aceitas(Formatos, info?.Formatos), a?.FormatoPixel ?? lida?.FormatoPixel);

        cartaoResolucoes.Visibility = V(S("resolucoes"));
        limitesResolucoes.Text = (info?.Limites is { Maior: { } maior } limites ? $"Este monitor aceita até {maior.Largura} × {maior.Altura} a {limites.TaxaMaxima(maior.Largura, maior.Altura)} Hz. " : "")
            + "A resolução criada aparece nos jogos e nas configurações de vídeo do Windows.";
        listaResolucoes.Children.Clear();
        foreach (var r in info?.Resolucoes ?? new())
        {
            var excluir = Botao.Contorno("Excluir", () => _ = Resolucao("excluir", r), 30);
            listaResolucoes.Children.Add(Linha(K.T($"{r.Largura} × {r.Altura} a {r.Hz} Hz"), excluir, 90));
        }

        bool temCor = S("cor");
        bool cartao = CartaoCor(temCor);
        cartaoCor.Visibility = V(cartao);
        gradeAjustes.ColumnDefinitions[1].Width = new GridLength(cartao ? 12 : 0);
        gradeAjustes.ColumnDefinitions[2].Width = cartao ? new GridLength(1.4, GridUnitType.Star) : new GridLength(0);
        corpoCor.Visibility = zerar.Visibility = V(temCor);
        semCor.Visibility = V(!temCor && info is not null);
        foreach (var (chave, nome, padrao, un) in Cores)
        {
            var (d, valor, pd) = cores[chave];
            var f = Fx?.Campos.GetValueOrDefault($"telas.{telaId}.{chave}");
            double p = f?.Padrao ?? padrao;
            if (f is { Disponivel: true }) { d.Min = f.Min; d.Max = f.Max; d.Passo = Math.Max(1, f.Passo); }
            else if (chave == "temperatura") { d.Min = 4000; d.Max = 10000; d.Passo = 100; }
            else if (chave == "matiz") { d.Min = -30; d.Max = 30; }
            else { d.Min = chave == "brilho" ? -100 : 0; d.Max = chave == "brilho" ? 100 : 200; }
            double v = Cor(a, chave) ?? Cor(lida, chave) ?? f?.Atual ?? p;
            d.Valor = v;
            d.IsEnabled = f is { Disponivel: true };
            valor.Text = v.ToString("N0", K.Br) + un;
            pd.Text = f is { Disponivel: false } ? f.Motivo ?? "travado" : "padrão " + p.ToString("N0", K.Br) + un;
        }
        PintarPrevia();
    }
}
