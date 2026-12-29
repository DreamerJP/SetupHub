using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Jogos : Tela
{
    protected override string Id => "jogos";
    protected override bool RolagemPropria => true;
    string? exe;
    StackPanel lista = null!;
    readonly ContentControl todos = new() { Focusable = false };
    ScrollViewer ajustes = null!;
    readonly Dictionary<string, ImageSource?> icones = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> iconesEmLeitura = new(StringComparer.OrdinalIgnoreCase);
    bool pinturaIconesPendente;
    TextBlock tituloAbrir = null!;
    Botao tirar = null!;
    Escolha perfil = null!, ventoinhas = null!, luzPlano = null!;
    CorEscolha corJogo = null!;
    CampoNum limite = null!;
    UIElement colVentoinhas = null!, colLuz = null!, linhaLimite = null!;
    TextBlock notaLimite = null!, tituloGraficos = null!;
    Escolha perfilEditado = null!;
    Botao voltarTudo = null!;
    readonly Border vagaAtalhos = new();
    string? editando;
    Segmentado? atalhosLimite;
    List<string> presetsLimite = new();
    double hzAtalhos = -1;
    readonly Dictionary<string, (Chave c, TextBlock desc)> chaves = new();
    readonly List<(string Recurso, Botao Voltar)> marcas = new();
    Deslizante nitidez = null!;
    TextBlock nitidezTxt = null!, vsyncTxt = null!;
    Escolha vsync = null!, texturas = null!, suavizacao = null!, metodo = null!, tesselacao = null!;
    Border linhaMetodo = null!;
    readonly List<(string Recurso, Border Linha, Action<Ajustes3D, Faixas?> Pintar)> niveis = new();
    Border cartaoAmd = null!, cartaoNvidia = null!, cartaoWindows = null!, cartaoSobreposicao = null!;
    Chave latencia = null!;
    Escolha energiaNvidia = null!, vsyncNvidia = null!, texturasNvidia = null!;
    Chave sobreLigada = null!;
    readonly Dictionary<string, Chave> sobreItens = new();
    Border linhaConsumo = null!;
    Grid previa = null!;
    TextBlock previaTexto = null!;
    readonly List<(string pos, Botao b)> cantos = new();
    CampoAtalho atalho = null!;
    Escolha fonte = null!;
    CorEscolha corSobre = null!;
    Chave fundo = null!;
    TextBlock notaSobre = null!;
    readonly Dictionary<string, Chave> windows = new();
    readonly Dictionary<string, Border> linhasWindows = new();
    ConfigWindows windowsLido = new();

    protected override FrameworkElement Montar()
    {
        windowsLido = AcoesJogos.WindowsAgora();
        Cabecalho("Jogos", () => "perfil aplicado ao abrir o jogo e desfeito ao fechar");
        var direita = K.Col(12, MontarAbrir(), MontarGraficos(), MontarMeio());
        direita.Margin = new Thickness(0, 12, 20, 20);
        ajustes = Rolagem(direita);
        var jogos = MontarLista();
        jogos.Margin = new Thickness(0, 12, 0, 20);
        var raiz = K.Grade("240 *", 12, jogos, ajustes);
        raiz.Margin = new Thickness(20, 0, 0, 0);
        return raiz;
    }

    Border MontarLista()
    {
        lista = new StackPanel();
        var traco = new Rectangle { Stroke = P.BordaForte, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 3 }, RadiusX = P.RaioBotao, RadiusY = P.RaioBotao };
        var txt = K.T("Adicionar jogo", 14, P.Secundario); txt.HorizontalAlignment = HorizontalAlignment.Center; txt.VerticalAlignment = VerticalAlignment.Center;
        var adicionar = new Botao { Height = P.E(40), Child = new Grid { Children = { traco, txt } }, Margin = new Thickness(0, 4, 0, 0), CornerRadius = new CornerRadius(P.RaioBotao) };
        adicionar.FundoNormal = Brushes.Transparent; adicionar.Background = Brushes.Transparent; adicionar.FundoSobre = P.Poco;
        adicionar.Clique += (_, _) => App.Janela?.Sobrepor(new AdicionarJogo(Escolher, () => App.Janela?.Sobrepor(null)).Raiz);
        var rolagem = Rolagem(lista);
        var corpo = new Grid();
        foreach (var altura in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) corpo.RowDefinitions.Add(new RowDefinition { Height = altura });
        Grid.SetRow(rolagem, 1); Grid.SetRow(adicionar, 2);
        corpo.Children.Add(todos); corpo.Children.Add(rolagem); corpo.Children.Add(adicionar);
        return K.Cartao(corpo, new Thickness(8));
    }

    void Escolher(string? e)
    {
        exe = e;
        Atualizar();
        ajustes.ScrollToTop();
        lista.Children.OfType<Botao>().FirstOrDefault(b => b.Tag as string == e)?.BringIntoView();
    }

    void PintarLista()
    {
        lista.Children.Clear();
        var c = Cfg;
        if (c is null) return;
        var itens = c.Jogos.Lista.Select(j => (Executavel: (string?)j.Executavel, j.Nome, Est?.Jogo == j.Nome ? "aberto agora" : Resumo(c.Jogos.PerfilDe(j), Personalizado(j)))).ToList();
        itens.Insert(0, (null, "Todos os jogos", Resumo(c.Jogos.Perfil, false)));
        foreach (var (e, nome, sub) in itens)
        {
            bool on = e == exe;
            var tn = K.T(nome, 14, on ? P.TextoSelecao : P.Texto, FontWeights.SemiBold);
            var ts = K.T(sub, 12, on ? P.SubSel : P.Apagado);
            tn.TextWrapping = ts.TextWrapping = TextWrapping.NoWrap;
            tn.TextTrimming = ts.TextTrimming = TextTrimming.CharacterEllipsis;
            var texto = new Grid { VerticalAlignment = VerticalAlignment.Center };
            texto.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            texto.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(tn, 0); Grid.SetRow(ts, 1);
            texto.Children.Add(tn); texto.Children.Add(ts);
            var icone = e is null ? null : Icone(e);
            UIElement conteudo = icone is null ? texto : K.Grade("* auto", P.E(10), texto, new Image { Source = icone, Width = P.E(28), Height = P.E(28), Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center });
            var b = new Botao { Height = P.E(54), CornerRadius = new CornerRadius(P.RaioBotao), Padding = new Thickness(12, 0, 12, 0), Child = conteudo, Margin = new Thickness(0, 0, 0, 4), ToolTip = nome, Tag = e };
            b.Fundo(on ? P.Selecao : Brushes.Transparent); b.FundoSobre = on ? P.Selecao : P.Poco;
            b.Clique += (_, _) => Escolher(e);
            if (e is null) todos.Content = b; else lista.Children.Add(b);
        }
    }

    static bool Personalizado(PerfilJogo j) => j.Perfil is not null || j.Ventoinhas is not null || j.Luz is not null || j.LimiteQuadros is not null || AjustesGraficos.Proprios(j.Graficos) > 0;

    static string Resumo(string? perfil, bool personalizado) =>
        perfil is not { Length: > 0 } ? personalizado ? "personalizado" : "sem perfil" : personalizado ? perfil + ", personalizado" : "perfil " + perfil;

    ImageSource? Icone(string arquivo)
    {
        if (icones.TryGetValue(arquivo, out var imagem)) return imagem;
        if (iconesEmLeitura.Add(arquivo)) _ = LerIcone(arquivo);
        return null;
    }

    async Task LerIcone(string arquivo)
    {
        ImageSource? imagem = null;
        try { imagem = await IconeArquivo.Ler(arquivo); }
        catch { }
        icones[arquivo] = imagem;
        iconesEmLeitura.Remove(arquivo);
        if (Cfg?.Jogos.Lista.Any(j => string.Equals(j.Executavel, arquivo, StringComparison.OrdinalIgnoreCase)) == true) AgendarPinturaIcones();
    }

    void AgendarPinturaIcones()
    {
        if (pinturaIconesPendente) return;
        pinturaIconesPendente = true;
        _ = PintarIconesDepois();
    }

    async Task PintarIconesDepois()
    {
        await Task.Yield();
        pinturaIconesPendente = false;
        if (Cfg is not null) PintarLista();
    }

    static readonly (string, string)[] Niveis = { ("", "Do perfil"), ("silencioso", "Silencioso"), ("equilibrado", "Equilibrado"), ("forte", "Forte"), ("maximo", "Máximo") };

    // Na página de um jogo, a escolha de seguir o padrão dos jogos.
    const string Padrao = "*";

    Border MontarAbrir()
    {
        tituloAbrir = K.Titulo("");
        tituloAbrir.VerticalAlignment = VerticalAlignment.Center;
        tirar = Botao.Contorno("Remover da lista", () => { if (exe is string e) _ = Tirar(e); }, 30);
        tirar.Width = 120;
        Escolha Campo(string nome, Action<PerfilJogo, string?> noJogo, Action<ConfigJogos, string?> emTodos)
        {
            var e = new Escolha(Array.Empty<(string, string)>(), null, 36);
            e.Escolheu += v => _ = exe is null
                ? Gravar(c => emTodos(c.Jogos, v == "" ? null : v), $"{nome} de todos os jogos atualizado.")
                : Jogo(j => noJogo(j, v == Padrao ? null : v), $"{nome} do jogo atualizado.");
            return e;
        }
        perfil = Campo("Perfil do PC", (j, v) => j.Perfil = v, (j, v) => j.Perfil = v);
        ventoinhas = Campo("Nível das ventoinhas", (j, v) => j.Ventoinhas = v, (j, v) => j.Ventoinhas = v);
        luzPlano = Campo("Plano de luz", (j, v) => j.Luz = v, (j, v) => j.Luz = v);
        corJogo = new CorEscolha("#6FC3E8", 36);
        corJogo.Escolheu += v => _ = Jogo(j => j.Cor = v, "Cor do jogo atualizada.");
        UIElement Coluna(string rotulo, UIElement controle) => K.Col(5, K.T(rotulo, 12.5, P.Apagado), controle);
        colVentoinhas = Coluna("Ventoinhas", ventoinhas);
        colLuz = Coluna("Luz", K.Grade("* auto", 6, luzPlano, corJogo));
        return K.Cartao(K.Col(10, K.Grade("* auto", 10, tituloAbrir, tirar), K.Iguais(3, 12, new[] { Coluna("Perfil do PC", perfil), colVentoinhas, colLuz })));
    }

    // Os gráficos são de cada perfil: em "Todos os jogos" escolhe-se qual, e o jogo muda só o que for dele.
    AlvoGrafico Alvo => exe is null ? new(null, editando) : new(exe);

    Border MontarGraficos()
    {
        tituloGraficos = K.Titulo("");
        tituloGraficos.VerticalAlignment = VerticalAlignment.Center;
        perfilEditado = new Escolha(Array.Empty<(string, string)>(), null, 32) { Width = 200 };
        perfilEditado.Escolheu += v => { editando = v == "" ? null : v; Atualizar(); };
        voltarTudo = Botao.Contorno("Voltar tudo ao perfil", () => { if (exe is string e) _ = AcoesJogos.VoltarAoPerfil(e, null, "Gráficos e limite do jogo iguais aos do perfil."); }, 30);
        voltarTudo.Width = 160;
        limite = new CampoNum(null, "por segundo", 170, 36);
        limite.Confirmou += v => _ = Limite(v is double d ? (int)Math.Round(d) : exe is null ? 0 : null);
        limite.VerticalAlignment = VerticalAlignment.Top;
        var ou = K.T("ou", 13, P.Apagado);
        ou.VerticalAlignment = VerticalAlignment.Top;
        ou.Margin = new Thickness(12, 8, 12, 0);
        var rotulo = K.T("Limite de quadros", 12.5, P.Apagado);
        var marca = Marca(() => { if (exe is not null) _ = Limite(null); });
        marcaLimite = marca;
        var cabecalho = K.Lin(0, rotulo, marca);
        cabecalho.MinHeight = 24;
        linhaLimite = K.Col(4, cabecalho, new WrapPanel { Children = { vagaAtalhos, new StackPanel { Orientation = Orientation.Horizontal, Children = { ou, limite } } } });
        notaLimite = K.Nota("Limite de quadros indisponível: RivaTuner não instalado.");
        return K.Cartao(K.Col(10, K.Grade("* auto", 10, tituloGraficos, new Grid { Children = { perfilEditado, voltarTudo } }), linhaLimite, notaLimite));
    }

    Botao marcaLimite = null!;

    static Botao Marca(Action voltar)
    {
        var b = new Botao
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(6), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Próprio deste jogo. Voltar ao do perfil", Child = K.IconeCaixa("M9 14L4 9l5-5M4 9h10.5a5.5 5.5 0 0 1 0 11H11", 14, P.Texto, 2), Visibility = Visibility.Collapsed,
        };
        b.Fundo(P.Poco); b.FundoSobre = P.BordaForte;
        b.Clique += (_, _) => voltar();
        return b;
    }

    Grid ComMarca(UIElement rotulo, string recurso, string nome)
    {
        var b = Marca(() => { if (exe is string e) _ = AcoesJogos.VoltarAoPerfil(e, recurso, $"{nome}: igual ao perfil."); });
        marcas.Add((recurso, b));
        return K.Grade("* auto", 0, rotulo, b);
    }

    // Os atalhos dependem da taxa da tela: refeitos só quando ela muda.
    void MontarAtalhos(double hz)
    {
        if (hz == hzAtalhos) return;
        hzAtalhos = hz;
        int tela = (int)Math.Round(hz), abaixo = Math.Max(30, tela - 3);
        var ops = new List<(string Valor, string Texto, string Desc)> { ("", "Sem limite", "desempenho máximo"), ("60", "60", "menor consumo e ruído") };
        if (tela > 63)
        {
            var sincronia = Fx?.Pecas.PlacaDeVideo.Fabricante switch { Fabricante.Amd => "FreeSync", Fabricante.Nvidia => "G-SYNC", _ => "sincronia variável" };
            ops.Add((abaixo.ToString(), abaixo.ToString(), $"abaixo da taxa da tela, recomendado com {sincronia}"));
            ops.Add((tela.ToString(), tela.ToString(), $"igual à taxa da tela, {tela} Hz"));
        }
        presetsLimite = ops.Select(o => o.Valor).ToList();
        const double largura = 118;
        atalhosLimite = new Segmentado(ops.Select(o => (o.Valor, o.Texto)), 34, largura);
        atalhosLimite.Escolheu += v => _ = Limite(v.Length == 0 ? 0 : int.Parse(v));
        var desc = new Grid { Margin = new Thickness(3, 0, 3, 0) };
        for (int i = 0; i < ops.Count; i++)
        {
            desc.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(largura) });
            if (i < ops.Count - 1) desc.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2) });
            var t = K.T(ops[i].Desc, 12, P.Apagado); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(4, 0, 4, 0);
            Grid.SetColumn(t, i * 2); desc.Children.Add(t);
        }
        vagaAtalhos.Child = K.Col(6, atalhosLimite, desc);
    }

    async Task Tirar(string e)
    {
        if (await AcoesJogos.Remover(e)) { exe = null; Atualizar(); }
    }

    Task<bool> Jogo(Action<PerfilJogo> mudar, string ok) => exe is string e ? AcoesJogos.Jogo(e, mudar, ok) : Task.FromResult(false);

    // No jogo, nulo ou igual ao do perfil segue o perfil.
    async Task Limite(int? l)
    {
        if (Cfg is not { } c) return;
        bool chill = AcoesJogos.Ligado(AcoesJogos.Efetivos(c, Alvo, Fx), "chill", Fx), continua = chill;
        bool foi = exe is null
            ? await AcoesJogos.Graficos(Alvo, g =>
            {
                if (chill) g.Chill = true;
                AjustesGraficos.DefinirLimite(g, l);
                continua = g.Chill == true;
            })
            : await AcoesJogos.Jogo(exe, j =>
            {
                var p = AcoesJogos.SemProprios(c, j);
                AjustesGraficos.DefinirLimiteDoJogo(j, p, LimiteEmUso(p), l);
                continua = AcoesJogos.Ligado(AjustesGraficos.Efetivos(p, j), "chill", Fx);
            });
        if (!foi) return;
        App.Janela?.Aviso((l is null ? "Limite igual ao do perfil." : l == 0 ? "Sem limite de quadros." : $"Limite de {l} quadros por segundo.") + (chill && !continua ? " Chill: desligado junto." : ""));
    }

    int? LimiteEmUso(Ajustes3D g)
    {
        var a = Json.Copia(g);
        double? Lida(string campo) => Fx?.Campos.GetValueOrDefault("graficos." + campo) is { Disponivel: true } f ? f.Atual : null;
        a.Chill ??= Lida("chill") == 1;
        a.ChillMax ??= (int?)Lida("chillMax");
        // Na AMD, perfil sem limite escolhido desliga o do driver; na NVIDIA ele continua valendo.
        if (a.LimiteQuadros is null && Fx?.Pecas.PlacaDeVideo.Fabricante == Fabricante.Nvidia && Lida("frtc") == 1) a.LimiteQuadros = (int?)Lida("frtcFps");
        return AjustesGraficos.Limite(a);
    }

    UIElement MontarMeio()
    {
        // 500 e 360: as menores larguras em que os rótulos dos dois quadros não quebram; abaixo disso o segundo vai para a linha seguinte.
        var g = new Fluxo { EsticarAltura = false };
        g.Children.Add(Fluxo.Item(K.Col(12, MontarAmd(), MontarNvidia(), cartaoWindows = MontarWindows()), 500, 1.5));
        g.Children.Add(Fluxo.Item(cartaoSobreposicao = MontarSobreposicao(), 360, 1));
        return g;
    }

    static Border Linha(UIElement conteudo, double altura = 50) => new() { MinHeight = P.E(altura), BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Child = conteudo };

    Border MontarAmd()
    {
        var esq = new StackPanel();
        var dir = new StackPanel();
        foreach (var (chave, nome, desc) in AcoesJogos.Chaves)
        {
            var c = new Chave();
            var d = K.T(desc, 12, P.Apagado);
            var k = chave;
            c.Mudou += on => _ = Alternar(k, on);
            chaves[chave] = (c, d);
            var g = K.Grade("* 40", 10, ComMarca(K.Col(0, K.T(nome), d), chave, nome), c);
            g.VerticalAlignment = VerticalAlignment.Center;
            var coluna = chave is "morfologica" ? dir : esq;
            if (chave == "morfologica") MontarNitidez(dir);
            coluna.Children.Add(Linha(g));
            switch (chave)
            {
                case "boost":
                    Nivel(esq, chave, "Resolução mínima", "boostResolucaoMin", "%", a => a.BoostResolucaoMin, (a, v) => a.BoostResolucaoMin = v);
                    break;
                case "chill":
                    Nivel(esq, chave, "Mínimo", "chillFps", " fps", a => a.ChillMin, (a, v) => { a.ChillMin = v; if (a.ChillMax < v) a.ChillMax = v; }, LimiteEmUso);
                    break;
                case "rsr":
                    Nivel(esq, chave, "Nitidez da ampliação", "rsrNitidez", "%", a => a.RsrNitidez, (a, v) => a.RsrNitidez = v);
                    break;
                case "afmf":
                    Opcoes(esq, "Busca de movimento", "afmfBusca", Validacao.BuscasAfmf, new[] { "Automática", "Normal", "Alta" }, a => a.AfmfBusca, (a, v) => a.AfmfBusca = v);
                    Opcoes(esq, "Prioridade", "afmfDesempenho", Validacao.DesempenhosAfmf, new[] { "Automática", "Qualidade", "Desempenho" }, a => a.AfmfDesempenho, (a, v) => a.AfmfDesempenho = v);
                    Opcoes(esq, "Em movimento rápido", "afmfResposta", Validacao.RespostasAfmf, new[] { "Repetir", "Misturar" }, a => a.AfmfResposta, (a, v) => a.AfmfResposta = v);
                    break;
            }
        }
        vsync = Lista("Sincronia vertical", "vsync", dir, new[] { ("desligado-salvo-app", "Do jogo"), ("ligado-salvo-app", "Do jogo ou ligada"), ("sempre-desligado", "Sempre desligada"), ("sempre-ligado", "Sempre ligada") },
            v => g => g.Vsync = v, vsyncTxt = K.T("substituída pelo Enhanced Sync", 12, P.Apagado));
        texturas = Lista("Filtro de texturas", "anisotropica", dir, new[] { ("", "Do jogo"), ("2", "2x"), ("4", "4x"), ("8", "8x"), ("16", "16x") },
            v => g => { g.Anisotropica = v != ""; if (v != "") g.AnisotropicaNivel = int.Parse(v); });
        suavizacao = Lista("Suavização de bordas", "suavizacao", dir, new[] { ("app", "Do jogo"), ("melhorar", "Do jogo, reforçada"), ("substituir 2", "2x"), ("substituir 4", "4x"), ("substituir 8", "8x") },
            v => g => { var p = v.Split(' '); g.Suavizacao = p[0]; if (p.Length > 1) g.SuavizacaoNivel = p[1]; });
        metodo = Lista("Método da suavização", null, dir, new[] { ("multiamostragem", "Múltipla"), ("adaptativa", "Adaptativa"), ("superamostragem", "Super") },
            v => g => g.SuavizacaoMetodo = v);
        linhaMetodo = (Border)dir.Children[^1];
        tesselacao = Lista("Tesselação", "tesselacao", dir, new[] { ("amd", "Pela AMD"), ("app", "Do jogo"), ("1", "Desligada"), ("2", "Até 2x"), ("4", "Até 4x"), ("6", "Até 6x"), ("8", "Até 8x"), ("16", "Até 16x"), ("32", "Até 32x"), ("64", "Até 64x") },
            v => g => { bool nivel = int.TryParse(v, out int n); g.Tesselacao = nivel ? "substituir" : v; if (nivel) g.TesselacaoNivel = n; });
        var colunas = K.Grade("* *", 24, esq, dir);
        foreach (UIElement x in colunas.Children) if (x is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Top;
        return cartaoAmd = K.Cartao(K.Col(6, K.Titulo("Ajustes gráficos da AMD"), colunas), new Thickness(16, 14, 16, 6));
    }

    Border MontarNvidia()
    {
        var linhas = new StackPanel();
        latencia = new Chave();
        latencia.Mudou += on => _ = AcoesJogos.Graficos(Alvo, g => g.AntiLag = on, $"Baixa latência: {(on ? "ligada" : "desligada")}.");
        linhas.Children.Add(Linha(Centro(K.Grade("* 40", 10, ComMarca(K.Col(0, K.T("Baixa latência"), K.T("no máximo um quadro na fila da placa", 12, P.Apagado)), "antiLag", "Baixa latência"), latencia))));
        energiaNvidia = Lista("Gerenciamento de energia", "modoEnergia", linhas, new[] { ("normal", "Normal"), ("adaptativo", "Adaptativo"), ("maximo", "Máximo") }, v => g => g.ModoEnergia = v,
            K.T("Máximo mantém o clock alto durante o jogo", 12, P.Apagado));
        vsyncNvidia = Lista("Sincronia vertical", "vsync", linhas, new[] { ("desligado-salvo-app", "Do jogo"), ("sempre-desligado", "Sempre desligada"), ("sempre-ligado", "Sempre ligada") }, v => g => g.Vsync = v);
        texturasNvidia = Lista("Filtro de texturas", "anisotropica", linhas, new[] { ("", "Do jogo"), ("2", "2x"), ("4", "4x"), ("8", "8x"), ("16", "16x") },
            v => g => { g.Anisotropica = v != ""; g.AnisotropicaNivel = v == "" ? null : int.Parse(v); });
        return cartaoNvidia = K.Cartao(K.Col(6, K.Titulo("Ajustes gráficos da NVIDIA"), linhas, K.Nota("O driver lê estes ajustes ao abrir o jogo: um jogo já aberto só muda ao ser reaberto.")), new Thickness(16, 14, 16, 10));
    }

    void PintarNvidia(Ajustes3D g, Faixas? f)
    {
        Faixa? Lida(string campo) => f?.Campos.GetValueOrDefault("graficos." + campo);
        bool Aceita(string campo) => Lida(campo) is { Disponivel: true };
        latencia.Ligada = g.AntiLag ?? Lida("antiLag")?.Atual == 1;
        latencia.IsEnabled = Aceita("antiLag");
        string? Atual(string campo, string[] nomes) => Lida(campo)?.Atual is double i ? nomes.ElementAtOrDefault((int)i) : null;
        energiaNvidia.Selecionar(g.ModoEnergia ?? Atual("modoEnergia", Validacao.ModosEnergia));
        energiaNvidia.IsEnabled = Aceita("modoEnergia");
        vsyncNvidia.Selecionar(g.Vsync ?? Atual("vsync", Validacao.ModosVsync));
        vsyncNvidia.IsEnabled = Aceita("vsync");
        texturasNvidia.Selecionar(g.Anisotropica ?? Lida("anisotropica")?.Atual == 1 ? (g.AnisotropicaNivel ?? (int?)Lida("anisotropicaNivel")?.Atual)?.ToString() : "");
        texturasNvidia.IsEnabled = Aceita("anisotropica");
    }

    internal static string Porcento(double v) => v < 1 ? "desligada" : $"{v:0}%";

    void MontarNitidez(Panel destino)
    {
        nitidez = new Deslizante(0, 100, 1, 0);
        nitidezTxt = K.T("", 12, P.Apagado);
        nitidez.Movendo += v => nitidezTxt.Text = Porcento(v);
        nitidez.Mudou += v => _ = Nitidez(v);
        destino.Children.Add(Linha(Centro(K.Grade("* 120", 10, ComMarca(K.Col(0, Rotulo("Nitidez de imagem"), nitidezTxt), "nitidez", "Nitidez de imagem"), nitidez))));
    }

    static Border LinhaDeNivel(UIElement rotulo, UIElement controle) => new() { MinHeight = P.E(42), Padding = new Thickness(14, 0, 0, 0), Child = Centro(K.Grade("* 120", 10, rotulo, controle)) };

    void Nivel(Panel destino, string recurso, string nome, string faixa, string unidade, Func<Ajustes3D, int?> ler, Action<Ajustes3D, int> gravar, Func<Ajustes3D, int?>? teto = null)
    {
        var d = new Deslizante(0, 100, 1, 0);
        var valor = K.T("", 12, P.Apagado);
        d.Movendo += v => valor.Text = $"{v:0}{unidade}";
        d.Mudou += v => _ = AcoesJogos.Graficos(Alvo, g => gravar(g, (int)v), $"{AjustesGraficos.Recurso(recurso).Nome}, {nome.ToLowerInvariant()}: {v:0}{unidade}.");
        var linha = LinhaDeNivel(K.Col(0, Rotulo(nome), valor), d);
        destino.Children.Add(linha);
        niveis.Add((recurso, linha, (a, f) =>
        {
            var fx = f?.Campos.GetValueOrDefault("graficos." + faixa);
            if (fx is { Disponivel: true }) { d.Min = fx.Min; d.Max = teto?.Invoke(a) is int t && t > fx.Min ? Math.Min(t, fx.Max) : fx.Max; d.Passo = Math.Max(1, fx.Passo); }
            d.IsEnabled = fx is { Disponivel: true };
            d.Valor = Math.Min(ler(a) ?? fx?.Atual ?? d.Min, d.Max);
            valor.Text = $"{d.Valor:0}{unidade}";
        }));
    }

    void Opcoes(Panel destino, string nome, string campo, string[] valores, string[] textos, Func<Ajustes3D, string?> ler, Action<Ajustes3D, string> gravar)
    {
        var e = new Escolha(valores.Zip(textos), null, 32);
        e.Escolheu += v => _ = AcoesJogos.Graficos(Alvo, g => gravar(g, v), $"{nome}: {textos[Array.IndexOf(valores, v)].ToLowerInvariant()}.");
        var linha = LinhaDeNivel(Rotulo(nome), e);
        destino.Children.Add(linha);
        niveis.Add(("afmf", linha, (a, f) =>
        {
            var fx = f?.Campos.GetValueOrDefault("graficos." + campo);
            e.IsEnabled = fx is { Disponivel: true };
            e.Selecionar(ler(a) ?? valores.ElementAtOrDefault((int)(fx?.Atual ?? 0)));
        }));
    }

    static Grid Centro(Grid g) { g.VerticalAlignment = VerticalAlignment.Center; return g; }

    static TextBlock Rotulo(string s) { var t = K.T(s); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; t.VerticalAlignment = VerticalAlignment.Center; return t; }

    Escolha Lista(string nome, string? recurso, Panel destino, (string, string)[] ops, Func<string, Action<Ajustes3D>> mudar, TextBlock? nota = null)
    {
        FrameworkElement rotulo = nota is null ? Rotulo(nome) : K.Col(0, Rotulo(nome), nota);
        rotulo.VerticalAlignment = VerticalAlignment.Center;
        var e = new Escolha(ops, null, 32);
        e.Escolheu += v => _ = AcoesJogos.Graficos(Alvo, mudar(v), $"{nome}: {ops.First(o => o.Item1 == v).Item2.ToLowerInvariant()}.");
        destino.Children.Add(Linha(Centro(K.Grade("* 120", 10, recurso is null ? rotulo : ComMarca(rotulo, recurso, nome), e))));
        return e;
    }

    Task<bool> Alternar(string chave, bool on) => AcoesJogos.Alternar(Alvo, chave, on, $"{AcoesJogos.Chaves.First(x => x.Chave == chave).Nome}: {(on ? "ligado" : "desligado")}.");

    Task<bool> Nitidez(double v)
    {
        var f = Fx?.Campos.GetValueOrDefault("graficos.nitidezNivel");
        int nivel = (int)Math.Round(Math.Max(v, f?.Min ?? 0));
        return AcoesJogos.Alternar(Alvo, "nitidez", v >= 1, v < 1 ? "Nitidez desligada." : $"Nitidez em {nivel}%.", g => { if (v >= 1) g.NitidezNivel = nivel; });
    }

    Border MontarSobreposicao()
    {
        sobreLigada = new Chave();
        sobreLigada.Mudou += on => _ = Gravar(c => c.Jogos.Sobreposicao.Ligada = on, on ? "Sobreposição ligada." : "Sobreposição desligada.");
        var cab = K.Grade("* 40", 10, K.Titulo("Sobreposição no jogo"), sobreLigada);
        var paisagem = new Path { Data = Geometry.Parse("M0 120 L80 96 L150 110 L230 84 L320 100 L320 180 L0 180 Z"), Fill = P.Poco, Stretch = Stretch.Fill };
        previaTexto = new TextBlock { FontFamily = new FontFamily("Consolas"), FontSize = 11.5, Foreground = Brushes.White, LineHeight = 15 };
        var caixa = new Border { Background = new SolidColorBrush(Color.FromArgb(200, 6, 8, 10)), CornerRadius = new CornerRadius(4), Padding = new Thickness(9, 6, 9, 6), Child = previaTexto };
        previa = new Grid { ClipToBounds = true, Children = { new Border { Child = paisagem, VerticalAlignment = VerticalAlignment.Bottom, Height = double.NaN }, caixa } };
        var moldura = new Border { Background = P.Profundo, BorderBrush = P.Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = previa, ClipToBounds = true };
        moldura.SizeChanged += (_, e) => { if (Math.Abs(moldura.Height - e.NewSize.Width * 9 / 16) > 1) moldura.Height = e.NewSize.Width * 9 / 16; };
        paisagem.Height = double.NaN;
        previa.SizeChanged += (_, e) => paisagem.Height = e.NewSize.Height * 0.45;
        var itens = new List<UIElement>();
        foreach (var (leitura, nome) in AcoesJogos.Sobreposicao)
        {
            var c = new Chave();
            var l = leitura;
            c.Mudou += on => _ = Gravar(cf =>
            {
                var s = cf.Jogos.Sobreposicao.Leituras;
                if (on && !s.Contains(l)) s.Add(l); else if (!on) s.Remove(l);
                var ordem = AcoesJogos.Sobreposicao.Select(x => x.Leitura).ToList();
                cf.Jogos.Sobreposicao.Leituras = s.OrderBy(x => ordem.IndexOf(x) is int i && i >= 0 ? i : 99).ToList();
            });
            sobreItens[leitura] = c;
            var g = K.Grade("* 40", 8, Rotulo(nome), c); g.VerticalAlignment = VerticalAlignment.Center;
            var linhaLeitura = Linha(g, 40);
            if (leitura == "gpu.consumo") linhaConsumo = linhaLeitura;
            itens.Add(linhaLeitura);
        }
        var gradeItens = K.DuasColunas(itens, 18);
        var posicoes = new Grid { Width = 96, Height = 54 };
        var quadro = new Border { BorderBrush = P.BordaForte, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(3), Child = posicoes };
        posicoes.ColumnDefinitions.Add(new ColumnDefinition()); posicoes.ColumnDefinitions.Add(new ColumnDefinition());
        posicoes.RowDefinitions.Add(new RowDefinition()); posicoes.RowDefinitions.Add(new RowDefinition());
        var nomes = new[] { ("superior-esquerda", "em cima à esquerda"), ("superior-direita", "em cima à direita"), ("inferior-esquerda", "embaixo à esquerda"), ("inferior-direita", "embaixo à direita") };
        for (int i = 0; i < 4; i++)
        {
            var (pos, rot) = nomes[i];
            var b = new Botao { CornerRadius = new CornerRadius(2), Margin = new Thickness(1.5), ToolTip = "Sobreposição " + rot };
            Grid.SetColumn(b, i % 2); Grid.SetRow(b, i / 2);
            b.Clique += (_, _) => _ = Gravar(c => c.Jogos.Sobreposicao.Posicao = pos, "Sobreposição " + rot + ".");
            cantos.Add((pos, b));
            posicoes.Children.Add(b);
        }
        quadro.Width = 96; quadro.HorizontalAlignment = HorizontalAlignment.Right;
        atalho = new CampoAtalho(30) { AceitaVazio = true };
        atalho.Gravou += a => _ = Gravar(c => c.Jogos.Sobreposicao.Atalho = a ?? "", a is null ? "Sobreposição sem atalho." : $"Atalho da sobreposição: {a.Replace("+", " ")}.");
        fonte = new Escolha(AcoesJogos.Fontes, null, 30);
        fonte.Escolheu += v => _ = Gravar(c => c.Jogos.Sobreposicao.Fonte = v, $"Fonte da sobreposição: {v}.");
        corSobre = new CorEscolha("#FF8000", P.E(30)) { Width = P.E(30) };
        corSobre.Escolheu += v => _ = Gravar(c => c.Jogos.Sobreposicao.Cor = v, "Cor da sobreposição atualizada.");
        fundo = new Chave();
        fundo.Mudou += on => _ = Gravar(c => c.Jogos.Sobreposicao.Fundo = on, on ? "Sobreposição com sombra no texto." : "Sobreposição sem sombra.");
        var rivaTuner = Botao.Contorno("Abrir", () => _ = AcoesJogos.TelaRivaTuner(), 30);
        rivaTuner.Width = 96;
        notaSobre = K.Nota("");
        return K.Cartao(K.Col(10, cab, moldura, gradeItens,
            Linha(Centro(K.Grade("* 96", 10, K.T("Posição na tela"), quadro)), 46),
            Linha(Centro(K.Grade("* 96", 10, K.T("Atalho para mostrar e esconder"), atalho)), 46),
            Linha(Centro(K.Grade("* 120 auto", 8, K.T("Letra"), fonte, corSobre)), 46),
            Linha(Centro(K.Grade("* 40", 10, K.T("Sombra no texto"), fundo)), 46),
            Linha(Centro(K.Grade("* 96", 10, K.T("Configurações do RivaTuner"), rivaTuner)), 46),
            notaSobre), new Thickness(16, 14, 16, 10));
    }

    Border MontarWindows()
    {
        var itens = new List<UIElement>();
        foreach (var (campo, nome, desc) in AcoesJogos.Windows)
        {
            var c = new Chave();
            var cp = campo;
            c.Mudou += on => _ = Gravar(cf => DefinirWindows(cf.Windows, cp, on), $"{nome}: {(on ? "ligado" : "desligado")}.");
            windows[campo] = c;
            var g = K.Grade("* 40", 10, K.Col(0, K.T(nome), K.T(desc, 12, P.Apagado)), c);
            g.VerticalAlignment = VerticalAlignment.Center;
            var linha = Linha(g);
            linhasWindows[campo] = linha;
            itens.Add(linha);
        }
        return K.Cartao(K.Col(6, itens.Prepend(K.Titulo("Windows para jogos")).ToArray()), new Thickness(16, 14, 16, 6));
    }

    static void DefinirWindows(ConfigWindows w, string campo, bool v)
    {
        switch (campo)
        {
            case "modoJogo": w.ModoJogo = v; break;
            case "agendamentoGpu": w.AgendamentoGpu = v; break;
            case "otimizacaoJanela": w.OtimizacaoJanela = v; break;
            case "vrrJanela": w.VrrJanela = v; break;
            case "gravacaoFundo": w.GravacaoFundo = v; break;
            case "precisaoPonteiro": w.PrecisaoPonteiro = v; break;
            case "naoPerturbeEmJogo": w.NaoPerturbeEmJogo = v; break;
        }
    }

    protected override void Config(Config c)
    {
        if (exe is not null && c.Jogos.Lista.All(j => j.Executavel != exe)) exe = null;
        Atualizar();
    }

    public override void NovasFaixas(Faixas f) => Atualizar();

    public override void Mostrada()
    {
        windowsLido = AcoesJogos.WindowsAgora();
        if (Cfg is not null) Atualizar();
        _ = App.Lig.RelerFaixas();
        base.Mostrada();
    }

    void Atualizar()
    {
        var c = Cfg;
        if (c is null) return;
        PintarLista();
        var j = exe is null ? null : c.Jogos.Lista.FirstOrDefault(x => x.Executavel == exe);
        bool todos = j is null;
        PintarEscolhas(c, j);
        PintarPerfilEditado(c, todos);
        var g = AcoesJogos.Efetivos(c, Alvo, Fx);
        bool nvidia = Fx?.Pecas.PlacaDeVideo.Fabricante == Fabricante.Nvidia;
        colVentoinhas.Visibility = Fx is null || NiveisVentoinhas ? Visibility.Visible : Visibility.Collapsed;
        colLuz.Visibility = QuadroExiste("luz") ? Visibility.Visible : Visibility.Collapsed;
        cartaoAmd.Visibility = Fx is null || Fx.AjustesDeVideo && Fx.Pecas.PlacaDeVideo.Fabricante == Fabricante.Amd ? Visibility.Visible : Visibility.Collapsed;
        cartaoNvidia.Visibility = nvidia && Fx is { AjustesDeVideo: true } && Fx.AreasLidas.Contains("graficos") && (todos || AcoesJogos.Disponivel(Fx, "jogosNoDriver")) ? Visibility.Visible : Visibility.Collapsed;
        cartaoWindows.Visibility = cartaoSobreposicao.Visibility = todos ? Visibility.Visible : Visibility.Collapsed;

        bool comLimite = Fx is null || Fx.RivaTuner || Fx.AjustesDeVideo;
        linhaLimite.Visibility = comLimite ? Visibility.Visible : Visibility.Collapsed;
        notaLimite.Visibility = comLimite ? Visibility.Collapsed : Visibility.Visible;
        MontarAtalhos(Fx?.Telas.FirstOrDefault()?.Hz ?? 0);
        var emUso = LimiteEmUso(g);
        var atual = emUso?.ToString() ?? "";
        atalhosLimite?.Selecionar(atual);
        // Valor de atalho já aparece marcado nele; o campo fica para o valor fora dos atalhos.
        limite.Definir(presetsLimite.Contains(atual) ? null : emUso);
        marcaLimite.Visibility = j?.LimiteQuadros is not null ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (recurso, voltar) in marcas) voltar.Visibility = AjustesGraficos.Proprio(j?.Graficos, recurso) ? Visibility.Visible : Visibility.Collapsed;
        voltarTudo.IsEnabled = j is not null && (j.LimiteQuadros is not null || AjustesGraficos.Proprios(j.Graficos) > 0);

        var f = Fx;
        foreach (var (chave, nome, desc) in AcoesJogos.Chaves)
        {
            var (ch, d) = chaves[chave];
            bool disp = AcoesJogos.Disponivel(f, chave);
            ch.Ligada = AcoesJogos.Ligado(g, chave, f);
            ch.IsEnabled = disp;
            d.Text = disp || f is null ? desc : f.Campos.GetValueOrDefault("graficos." + chave)?.Motivo ?? "o driver não aceita";
        }
        Faixa? Lida(string campo) => f?.Campos.GetValueOrDefault("graficos." + campo);
        bool Aceita(string campo) => Lida(campo) is { Disponivel: true };
        void ComDesligado(Deslizante d, TextBlock t, string campo, bool? ligado, int? nivel)
        {
            var fx = Lida(campo + "Nivel");
            d.Max = fx is { Disponivel: true } ? fx.Max : 100;
            d.Passo = fx is { Disponivel: true } ? Math.Max(1, fx.Passo) : 1;
            double v = ligado ?? Lida(campo)?.Atual == 1 ? nivel ?? fx?.Atual ?? 0 : 0;
            d.Valor = v;
            t.Text = Porcento(v);
            d.IsEnabled = Aceita(campo);
        }
        PintarNvidia(g, f);
        ComDesligado(nitidez, nitidezTxt, "nitidez", g.Nitidez, g.NitidezNivel);
        foreach (var (recurso, linha, pintar) in niveis)
        {
            pintar(g, f);
            linha.Visibility = Aceita(recurso) && AcoesJogos.Ligado(g, recurso, f) ? Visibility.Visible : Visibility.Collapsed;
        }
        bool enhanced = Aceita("enhancedSync") && AcoesJogos.Ligado(g, "enhancedSync", f);
        vsync.Selecionar(g.Vsync ?? Validacao.ModosVsync.ElementAtOrDefault((int)(Lida("vsync")?.Atual ?? 1)));
        vsync.IsEnabled = Aceita("vsync") && !enhanced;
        vsyncTxt.Visibility = enhanced ? Visibility.Visible : Visibility.Collapsed;
        bool af = g.Anisotropica ?? Lida("anisotropica")?.Atual == 1;
        texturas.Selecionar(af ? (g.AnisotropicaNivel ?? (int?)Lida("anisotropicaNivel")?.Atual ?? 16).ToString() : "");
        texturas.IsEnabled = Aceita("anisotropica");
        var aa = g.Suavizacao ?? Validacao.ModosSuavizacao.ElementAtOrDefault((int)(Lida("suavizacao")?.Atual ?? 0)) ?? "app";
        suavizacao.Selecionar(aa != "substituir" ? aa : $"{aa} {g.SuavizacaoNivel ?? Lida("suavizacaoNivel")?.Atual?.ToString("0") ?? "4"}");
        suavizacao.IsEnabled = Aceita("suavizacao");
        linhaMetodo.Visibility = aa == "app" ? Visibility.Collapsed : Visibility.Visible;
        metodo.Selecionar(g.SuavizacaoMetodo ?? Validacao.MetodosSuavizacao.ElementAtOrDefault((int)(Lida("suavizacaoMetodo")?.Atual ?? 0)));
        metodo.IsEnabled = Aceita("suavizacaoMetodo");
        var te = g.Tesselacao ?? Validacao.ModosTesselacao.ElementAtOrDefault((int)(Lida("tesselacao")?.Atual ?? 0)) ?? "amd";
        tesselacao.Selecionar(te == "substituir" ? (g.TesselacaoNivel ?? Lida("tesselacaoNivel")?.Atual ?? 64).ToString() : te);
        tesselacao.IsEnabled = Aceita("tesselacao");

        PintarSobre();
        foreach (var (campo, _, _) in AcoesJogos.Windows)
            windows[campo].Ligada = AcoesJogos.ValorWindows(c.Windows, campo) ?? AcoesJogos.ValorWindows(windowsLido, campo) ?? false;
        // O Windows só oferece a taxa variável em janela com uma tela de taxa variável ligada.
        linhasWindows["vrrJanela"].Visibility = f?.Telas.Any(t => t.Suporta.Contains("freesync")) == true ? Visibility.Visible : Visibility.Collapsed;
    }

    void PintarEscolhas(Config c, PerfilJogo? j)
    {
        tituloAbrir.Text = j is null ? "Ao abrir um jogo" : "Ao abrir " + j.Nome;
        tirar.Visibility = j is null ? Visibility.Collapsed : Visibility.Visible;
        void Pintar(Escolha e, List<(string Valor, string Texto)> ops, string? doJogo, string? padrao)
        {
            if (j is null) { e.Opcoes(ops, padrao ?? ""); return; }
            var texto = ops.FirstOrDefault(o => o.Valor == (padrao ?? "")).Texto ?? padrao;
            e.Opcoes(ops.Prepend((Padrao, "Padrão: " + texto)), doJogo ?? Padrao);
        }
        Pintar(perfil, c.Perfis.Select(p => (p.Nome, p.Nome)).Append(("", "Não muda")).ToList(), j?.Perfil, c.Jogos.Perfil);
        Pintar(ventoinhas, Niveis.ToList(), j?.Ventoinhas, c.Jogos.Ventoinhas);
        Pintar(luzPlano, c.Luz.Planos.Select(p => (p.Nome, p.Nome)).Prepend(("", "Não muda")).ToList(), j?.Luz, c.Jogos.Luz);
        corJogo.Visibility = j is not null && c.Jogos.LuzDe(j) == "Jogo" ? Visibility.Visible : Visibility.Collapsed;
        corJogo.Definir(j?.Cor ?? c.Luz.Planos.FirstOrDefault(p => p.Nome == "Jogo")?.Efeito.Cores.FirstOrDefault() ?? "#6FC3E8");
    }

    void PintarPerfilEditado(Config c, bool todos)
    {
        tituloGraficos.Text = todos ? "Gráficos do perfil" : "Gráficos do jogo";
        perfilEditado.Visibility = todos ? Visibility.Visible : Visibility.Collapsed;
        voltarTudo.Visibility = todos ? Visibility.Collapsed : Visibility.Visible;
        // Perfil sem a área de gráficos usa os que estiverem valendo, e só dá para editá-los sem nome.
        var nomes = c.Perfis.Where(p => p.Areas.Contains("graficos")).Select(p => p.Nome).ToList();
        bool ativoGuarda = c.PerfilAtivo is { } a && nomes.Contains(a);
        if (editando is null ? ativoGuarda : !nomes.Contains(editando))
            editando = c.Jogos.Perfil is { } p && nomes.Contains(p) ? p : ativoGuarda ? c.PerfilAtivo : null;
        var ops = nomes.Select(n => (n, n)).ToList();
        if (!ativoGuarda) ops.Add(("", "Em uso agora"));
        perfilEditado.Opcoes(ops, editando ?? "");
    }

    void PintarSobre()
    {
        var c = Cfg;
        if (c is null) return;
        var s = c.Jogos.Sobreposicao;
        sobreLigada.Ligada = s.Ligada;
        foreach (var (l, ch) in sobreItens) ch.Ligada = s.Leituras.Contains(l);
        foreach (var (pos, b) in cantos) b.Fundo(pos == s.Posicao ? P.Texto : P.Borda);
        atalho.Definir(s.Atalho);
        fonte.Selecionar(s.Fonte);
        corSobre.Definir(s.Cor);
        fundo.Ligada = s.Fundo;
        var caixa = (Border)previa.Children[1];
        AcoesJogos.PintarPrevia(s, previaTexto, caixa);
        caixa.Visibility = s.Ligada ? Visibility.Visible : Visibility.Hidden;
        caixa.HorizontalAlignment = s.Posicao.EndsWith("direita") ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        caixa.VerticalAlignment = s.Posicao.StartsWith("inferior") ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        caixa.Margin = new Thickness(12, 10, 12, 10);
        notaSobre.Text = Fx?.RivaTuner == false ? "Sobreposição indisponível: RivaTuner não instalado." : "";
        notaSobre.Visibility = notaSobre.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        MontarPrevia(s);
    }

    void MontarPrevia(Sobreposicao s) => Previa(Est);

    void Previa(Estado? e)
    {
        if (Cfg?.Jogos.Sobreposicao is { } s) previaTexto.Text = AcoesJogos.TextoPrevia(s, e);
    }

    string? jogoAberto;
    public override void Estado(Estado e)
    {
        Previa(e);
        linhaConsumo.Visibility = SemLeitura(e.Gpu.ConsumoTotal ?? e.Gpu.Consumo) ? Visibility.Collapsed : Visibility.Visible;
        if (e.Jogo != jogoAberto) { jogoAberto = e.Jogo; PintarLista(); }
    }
}
