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
    UIElement colPerfil = null!, colVentoinhas = null!, colLuz = null!, colLimite = null!;
    TextBlock notaLimite = null!;
    UIElement blocoLimite = null!, linhaTodos = null!;
    Grid gradeAbrir = null!;
    readonly Border vagaCab = new(), vagaGrade = new(), vagaAtalhos = new();
    Segmentado? atalhosLimite;
    List<string> presetsLimite = new();
    double hzAtalhos = -1;
    readonly Dictionary<string, (Chave c, TextBlock desc)> chaves = new();
    Deslizante nitidez = null!, ampliacao = null!;
    TextBlock nitidezTxt = null!, ampliacaoTxt = null!, vsyncTxt = null!;
    Escolha vsync = null!, texturas = null!, suavizacao = null!, metodo = null!, tesselacao = null!;
    Border linhaMetodo = null!;
    readonly List<(string Recurso, Border Linha, Action<Ajustes3D, Faixas?> Pintar)> niveis = new();
    Botao limpar = null!;
    Border cartaoAmd = null!, cartaoNvidia = null!, linhaLimiteDriver = null!;
    Chave latencia = null!;
    Escolha energiaNvidia = null!, vsyncNvidia = null!, texturasNvidia = null!;
    CampoNum limiteDriver = null!;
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
        var direita = K.Col(12, MontarAbrir(), MontarMeio());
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
        var itens = c.Jogos.Lista.Select(j => (Executavel: (string?)j.Executavel, j.Nome, Est?.Jogo == j.Nome ? "aberto agora" : j.Perfil is null ? "sem perfil" : "perfil " + j.Perfil)).ToList();
        itens.Insert(0, (null, "Todos os jogos", "jogos sem perfil próprio"));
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

    Border MontarAbrir()
    {
        tituloAbrir = K.Titulo("");
        tirar = Botao.Contorno("Remover da lista", () => { if (exe is string e) _ = Tirar(e); }, 30);
        tirar.Width = 120;
        perfil = new Escolha(Array.Empty<(string, string)>(), null, 36);
        perfil.Escolheu += v => _ = Jogo(j => j.Perfil = v == "" ? null : v, "Perfil do jogo atualizado.");
        ventoinhas = new Escolha(new[] { ("", "Do perfil"), ("silencioso", "Silencioso"), ("equilibrado", "Equilibrado"), ("forte", "Forte"), ("maximo", "Máximo") }, "", 36);
        ventoinhas.Escolheu += v => _ = Jogo(j => j.Ventoinhas = v == "" ? null : v, "Ventoinhas do jogo atualizadas.");
        luzPlano = new Escolha(Array.Empty<(string, string)>(), null, 36);
        luzPlano.Escolheu += v => _ = Jogo(j => j.Luz = v == "" ? null : v, "Luz do jogo atualizada.");
        corJogo = new CorEscolha("#6FC3E8", 36);
        corJogo.Escolheu += v => _ = Jogo(j => j.Cor = v, "Cor do jogo atualizada.");
        limite = new CampoNum(null, "", double.NaN, 36) { Width = double.NaN };
        limite.Confirmou += v => _ = Limite(v);
        UIElement Coluna(string rotulo, UIElement controle) => K.Col(5, K.T(rotulo, 12.5, P.Apagado), controle);
        colPerfil = Coluna("Perfil do PC", perfil);
        colVentoinhas = Coluna("Ventoinhas", ventoinhas);
        colLuz = Coluna("Luz", K.Grade("* auto", 6, luzPlano, corJogo));
        // O mesmo campo muda de lugar: na grade do jogo escolhido, ou ao lado dos atalhos quando vale para todos os jogos.
        blocoLimite = K.Grade("* auto", 6, limite, K.T("por segundo", 13, P.Apagado));
        colLimite = Coluna("Limite de quadros", vagaGrade);
        vagaCab.Width = 170; vagaCab.VerticalAlignment = VerticalAlignment.Top;
        var ou = K.T("ou", 13, P.Apagado); ou.VerticalAlignment = VerticalAlignment.Top; ou.Margin = new Thickness(0, 8, 0, 0);
        ou.Margin = new Thickness(12, 8, 12, 0);
        var atalhosECampo = new WrapPanel { Children = { vagaAtalhos, new StackPanel { Orientation = Orientation.Horizontal, Children = { ou, vagaCab } } } };
        linhaTodos = K.Col(6, K.T("Limite de quadros", 12.5, P.Apagado), atalhosECampo);
        notaLimite = K.Nota("");
        gradeAbrir = K.Iguais(4, 12, new[] { colPerfil, colVentoinhas, colLuz, colLimite });
        tituloAbrir.VerticalAlignment = VerticalAlignment.Center;
        return K.Cartao(K.Col(10, K.Grade("* auto", 10, tituloAbrir, tirar), linhaTodos, gradeAbrir, notaLimite));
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
        atalhosLimite.Escolheu += v => _ = Limite(v.Length == 0 ? null : double.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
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

    Task<bool> Limite(double? v)
    {
        int? l = v is double d ? (int)Math.Round(d) : null;
        if (exe is null) return Gravar(c => { c.Jogos.LimiteQuadros = l; if (c.Jogos.Global.Frtc == true) { c.Jogos.Global.Frtc = false; c.Jogos.Global.FrtcFps = null; } }, l is null ? "Sem limite de quadros." : $"Limite de {l} quadros por segundo.");
        return Jogo(j => j.LimiteQuadros = l, l is null ? "O jogo usa o limite geral." : $"Limite de {l} quadros por segundo neste jogo.");
    }

    UIElement MontarMeio()
    {
        // 500 e 360: as menores larguras em que os rótulos dos dois quadros não quebram; abaixo disso o segundo vai para a linha seguinte.
        var g = new Fluxo { EsticarAltura = false };
        g.Children.Add(Fluxo.Item(K.Col(12, MontarAmd(), MontarNvidia(), MontarWindows()), 500, 1.5));
        g.Children.Add(Fluxo.Item(MontarSobreposicao(), 360, 1));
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
            var g = K.Grade("* 40", 10, K.Col(0, K.T(nome), d), c);
            g.VerticalAlignment = VerticalAlignment.Center;
            var coluna = chave is "nitidezAreaTrabalho" or "morfologica" ? dir : esq;
            if (chave == "nitidezAreaTrabalho") MontarNitidez(dir);
            coluna.Children.Add(Linha(g));
            switch (chave)
            {
                case "boost":
                    Nivel(esq, chave, "Resolução mínima", "boostResolucaoMin", "%", a => a.BoostResolucaoMin, (a, v) => a.BoostResolucaoMin = v);
                    break;
                case "chill":
                    Nivel(esq, chave, "Mínimo", "chillFps", " fps", a => a.ChillMin, (a, v) => { a.ChillMin = v; if (a.ChillMax < v) a.ChillMax = v; });
                    Nivel(esq, chave, "Máximo", "chillMax", " fps", a => a.ChillMax, (a, v) => { a.ChillMax = v; if (a.ChillMin > v) a.ChillMin = v; });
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
        vsync = Lista("Sincronia vertical", dir, new[] { ("desligado-salvo-app", "Do jogo"), ("ligado-salvo-app", "Do jogo ou ligada"), ("sempre-desligado", "Sempre desligada"), ("sempre-ligado", "Sempre ligada") },
            v => g => g.Vsync = v, vsyncTxt = K.T("substituída pelo Enhanced Sync", 12, P.Apagado));
        texturas = Lista("Filtro de texturas", dir, new[] { ("", "Do jogo"), ("2", "2x"), ("4", "4x"), ("8", "8x"), ("16", "16x") },
            v => g => { g.Anisotropica = v != ""; if (v != "") g.AnisotropicaNivel = int.Parse(v); });
        suavizacao = Lista("Suavização de bordas", dir, new[] { ("app", "Do jogo"), ("melhorar", "Do jogo, reforçada"), ("substituir 2", "2x"), ("substituir 4", "4x"), ("substituir 8", "8x") },
            v => g => { var p = v.Split(' '); g.Suavizacao = p[0]; if (p.Length > 1) g.SuavizacaoNivel = p[1]; });
        metodo = Lista("Método da suavização", dir, new[] { ("multiamostragem", "Múltipla"), ("adaptativa", "Adaptativa"), ("superamostragem", "Super") },
            v => g => g.SuavizacaoMetodo = v);
        linhaMetodo = (Border)dir.Children[^1];
        tesselacao = Lista("Tesselação", dir, new[] { ("amd", "Pela AMD"), ("app", "Do jogo"), ("1", "Desligada"), ("2", "Até 2x"), ("4", "Até 4x"), ("6", "Até 6x"), ("8", "Até 8x"), ("16", "Até 16x"), ("32", "Até 32x"), ("64", "Até 64x") },
            v => g => { bool nivel = int.TryParse(v, out int n); g.Tesselacao = nivel ? "substituir" : v; if (nivel) g.TesselacaoNivel = n; });
        ampliacao = new Deslizante(0, 100, 1, 0);
        ampliacaoTxt = K.T("", 12, P.Apagado);
        ampliacao.Movendo += v => ampliacaoTxt.Text = Porcento(v);
        ampliacao.Mudou += v => _ = AcoesJogos.Graficos(exe, g => { g.AmpliacaoVideo = v >= 1; if (v >= 1) g.AmpliacaoVideoNivel = (int)v; }, v < 1 ? "Ampliação de vídeo desligada." : $"Ampliação de vídeo em {v:0}%.");
        dir.Children.Add(Linha(Centro(K.Grade("* 120", 10, K.Col(0, K.T("Ampliação de vídeo"), ampliacaoTxt), ampliacao))));
        limpar = Botao.Contorno("Limpar", () => _ = Fazer("jogos.limparCache", null, "Cache de sombreadores limpo. Os jogos recompilam o cache na próxima abertura."), 32);
        dir.Children.Add(Linha(Centro(K.Grade("* 120", 10, Rotulo("Cache de sombreadores"), limpar))));
        var colunas = K.Grade("* *", 24, esq, dir);
        foreach (UIElement x in colunas.Children) if (x is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Top;
        return cartaoAmd = K.Cartao(K.Col(6, K.Titulo("Ajustes gráficos da AMD"), colunas), new Thickness(16, 14, 16, 6));
    }

    Border MontarNvidia()
    {
        var linhas = new StackPanel();
        latencia = new Chave();
        latencia.Mudou += on => _ = AcoesJogos.Graficos(exe, g => g.AntiLag = on, $"Baixa latência: {(on ? "ligada" : "desligada")}.");
        linhas.Children.Add(Linha(Centro(K.Grade("* 40", 10, K.Col(0, K.T("Baixa latência"), K.T("no máximo um quadro na fila da placa", 12, P.Apagado)), latencia))));
        energiaNvidia = Lista("Gerenciamento de energia", linhas, new[] { ("normal", "Normal"), ("adaptativo", "Adaptativo"), ("maximo", "Máximo") }, v => g => g.ModoEnergia = v,
            K.T("Máximo mantém o clock alto durante o jogo", 12, P.Apagado));
        vsyncNvidia = Lista("Sincronia vertical", linhas, new[] { ("desligado-salvo-app", "Do jogo"), ("sempre-desligado", "Sempre desligada"), ("sempre-ligado", "Sempre ligada") }, v => g => g.Vsync = v);
        texturasNvidia = Lista("Filtro de texturas", linhas, new[] { ("", "Do jogo"), ("2", "2x"), ("4", "4x"), ("8", "8x"), ("16", "16x") },
            v => g => { g.Anisotropica = v != ""; g.AnisotropicaNivel = v == "" ? null : int.Parse(v); });
        limiteDriver = new CampoNum(null, "", double.NaN, 32) { Width = double.NaN };
        limiteDriver.Confirmou += v => _ = AcoesJogos.Graficos(null, g => { g.Frtc = v is not null; g.FrtcFps = v is double d ? (int)Math.Round(d) : null; }, v is double x ? $"Limite do driver: {x:0} quadros por segundo." : "Driver sem limite de quadros.");
        linhaLimiteDriver = Linha(Centro(K.Grade("* 120", 10, K.Col(0, K.T("Limite de quadros do driver"), K.T("vazio: sem limite", 12, P.Apagado)), limiteDriver)));
        linhas.Children.Add(linhaLimiteDriver);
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
        limiteDriver.Definir(g.Frtc ?? Lida("frtc")?.Atual == 1 ? g.FrtcFps ?? Lida("frtcFps")?.Atual : null);
        limiteDriver.IsEnabled = Aceita("frtc");
    }

    static string Porcento(double v) => v < 1 ? "desligada" : $"{v:0}%";

    void MontarNitidez(Panel destino)
    {
        nitidez = new Deslizante(0, 100, 1, 0);
        nitidezTxt = K.T("", 12, P.Apagado);
        nitidez.Movendo += v => nitidezTxt.Text = Porcento(v);
        nitidez.Mudou += v => _ = Nitidez(v);
        destino.Children.Add(Linha(Centro(K.Grade("* 120", 10, K.Col(0, K.T("Nitidez de imagem"), nitidezTxt), nitidez))));
    }

    static Border LinhaDeNivel(UIElement rotulo, UIElement controle) => new() { MinHeight = P.E(42), Padding = new Thickness(14, 0, 0, 0), Child = Centro(K.Grade("* 120", 10, rotulo, controle)) };

    void Nivel(Panel destino, string recurso, string nome, string faixa, string unidade, Func<Ajustes3D, int?> ler, Action<Ajustes3D, int> gravar)
    {
        var d = new Deslizante(0, 100, 1, 0);
        var valor = K.T("", 12, P.Apagado);
        d.Movendo += v => valor.Text = $"{v:0}{unidade}";
        d.Mudou += v => _ = AcoesJogos.Graficos(exe, g => gravar(g, (int)v), $"{AjustesGraficos.Recurso(recurso).Nome}, {nome.ToLowerInvariant()}: {v:0}{unidade}.");
        var linha = LinhaDeNivel(K.Col(0, K.T(nome), valor), d);
        destino.Children.Add(linha);
        niveis.Add((recurso, linha, (a, f) =>
        {
            var fx = f?.Campos.GetValueOrDefault("graficos." + faixa);
            if (fx is { Disponivel: true }) { d.Min = fx.Min; d.Max = fx.Max; d.Passo = Math.Max(1, fx.Passo); }
            d.IsEnabled = fx is { Disponivel: true };
            d.Valor = ler(a) ?? fx?.Atual ?? d.Min;
            valor.Text = $"{d.Valor:0}{unidade}";
        }));
    }

    void Opcoes(Panel destino, string nome, string campo, string[] valores, string[] textos, Func<Ajustes3D, string?> ler, Action<Ajustes3D, string> gravar)
    {
        var e = new Escolha(valores.Zip(textos), null, 32);
        e.Escolheu += v => _ = AcoesJogos.Graficos(exe, g => gravar(g, v), $"{nome}: {textos[Array.IndexOf(valores, v)].ToLowerInvariant()}.");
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

    Escolha Lista(string nome, Panel destino, (string, string)[] ops, Func<string, Action<Ajustes3D>> mudar, TextBlock? nota = null)
    {
        FrameworkElement rotulo = nota is null ? Rotulo(nome) : K.Col(0, Rotulo(nome), nota);
        rotulo.VerticalAlignment = VerticalAlignment.Center;
        var e = new Escolha(ops, null, 32);
        e.Escolheu += v => _ = AcoesJogos.Graficos(exe, mudar(v), $"{nome}: {ops.First(o => o.Item1 == v).Item2.ToLowerInvariant()}.");
        destino.Children.Add(Linha(Centro(K.Grade("* 120", 10, rotulo, e))));
        return e;
    }

    Task<bool> Alternar(string chave, bool on) => AcoesJogos.Alternar(exe, chave, on, $"{AcoesJogos.Chaves.First(x => x.Chave == chave).Nome}: {(on ? "ligado" : "desligado")}.");

    Task<bool> Nitidez(double v)
    {
        var f = Fx?.Campos.GetValueOrDefault("graficos.nitidezNivel");
        int nivel = (int)Math.Round(Math.Max(v, f?.Min ?? 0));
        return AcoesJogos.Alternar(exe, "nitidez", v >= 1, v < 1 ? "Nitidez desligada." : $"Nitidez em {nivel}%.", g => { if (v >= 1) g.NitidezNivel = nivel; });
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
            case "transparencia": w.Transparencia = v; break;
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
        var g = AcoesJogos.Efetivos(c, j, Fx);
        bool nvidia = Fx?.Pecas.PlacaDeVideo.Fabricante == Fabricante.Nvidia;
        // Na AMD o limite geral vazio desliga o do driver; na NVIDIA o do driver continua valendo.
        bool pelaPlaca = nvidia && c.Jogos.LimiteQuadros is null && g is { Frtc: true, FrtcFps: not null };
        int? limiteGeral = pelaPlaca ? g.FrtcFps : c.Jogos.LimiteQuadros;
        tituloAbrir.Text = j is null ? "Em qualquer jogo sem perfil próprio" : "Ao abrir " + j.Nome;
        bool todos = j is null;
        tirar.Visibility = gradeAbrir.Visibility = todos ? Visibility.Collapsed : Visibility.Visible;
        var vaga = todos ? vagaCab : vagaGrade;
        if (vaga.Child != blocoLimite) { vagaCab.Child = null; vagaGrade.Child = null; vaga.Child = blocoLimite; }
        if (j is not null)
        {
            perfil.Opcoes(c.Perfis.Select(p => (p.Nome, p.Nome)).Append(("", "Não muda")), j.Perfil ?? "");
            ventoinhas.Selecionar(j.Ventoinhas ?? "");
            luzPlano.Opcoes(c.Luz.Planos.Select(p => (p.Nome, p.Nome)).Prepend(("", "Não muda")), j.Luz ?? "");
            corJogo.Visibility = j.Luz == "Jogo" ? Visibility.Visible : Visibility.Collapsed;
            corJogo.Definir(j.Cor ?? c.Luz.Planos.FirstOrDefault(p => p.Nome == "Jogo")?.Efeito.Cores.FirstOrDefault() ?? "#6FC3E8");
            limite.Definir(j.LimiteQuadros ?? limiteGeral);
        }
        var tela = Fx?.Telas.FirstOrDefault();
        bool comLimite = Fx is null || Fx.RivaTuner || Fx.AjustesDeVideo;
        linhaTodos.Visibility = todos && comLimite ? Visibility.Visible : Visibility.Collapsed;
        colLimite.Visibility = comLimite ? Visibility.Visible : Visibility.Collapsed;
        colVentoinhas.Visibility = Fx is null || NiveisVentoinhas ? Visibility.Visible : Visibility.Collapsed;
        colLuz.Visibility = QuadroExiste("luz") ? Visibility.Visible : Visibility.Collapsed;
        cartaoAmd.Visibility = Fx is null || Fx.AjustesDeVideo && Fx.Pecas.PlacaDeVideo.Fabricante == Fabricante.Amd ? Visibility.Visible : Visibility.Collapsed;
        linhaLimiteDriver.Visibility = todos ? Visibility.Visible : Visibility.Collapsed;
        cartaoNvidia.Visibility = nvidia && Fx is { AjustesDeVideo: true } && Fx.AreasLidas.Contains("graficos") && (todos || AcoesJogos.Disponivel(Fx, "jogosNoDriver")) ? Visibility.Visible : Visibility.Collapsed;
        var aplica = !comLimite ? "Limite de quadros indisponível: RivaTuner não instalado."
            : pelaPlaca && j?.LimiteQuadros is null ? "Limite aplicado pelo driver da placa de vídeo."
            : Fx?.RivaTuner == true ? "Limite aplicado pelo RivaTuner." : "Limite aplicado pelo driver da placa de vídeo (RivaTuner não instalado).";
        if (!comLimite) notaLimite.Text = aplica;
        else if (todos)
        {
            MontarAtalhos(tela?.Hz ?? 0);
            var atual = limiteGeral?.ToString() ?? "";
            atalhosLimite?.Selecionar(atual);
            // Valor de atalho já aparece marcado nele; o campo fica para o valor fora dos atalhos.
            limite.Definir(presetsLimite.Contains(atual) ? null : limiteGeral);
            notaLimite.Text = aplica;
        }
        else
        {
            var hz = tela is null ? "" : $"Tela de {tela.Hz:0} Hz. ";
            notaLimite.Text = hz + "Campo vazio: limite geral. " + aplica;
        }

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
        ComDesligado(ampliacao, ampliacaoTxt, "ampliacaoVideo", g.AmpliacaoVideo, g.AmpliacaoVideoNivel);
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
        limpar.IsEnabled = f?.Campos.GetValueOrDefault("graficos.limparCache") is { Disponivel: true };

        PintarSobre();
        foreach (var (campo, _, _) in AcoesJogos.Windows)
            windows[campo].Ligada = AcoesJogos.ValorWindows(c.Windows, campo) ?? AcoesJogos.ValorWindows(windowsLido, campo) ?? false;
        // O Windows só oferece a taxa variável em janela com uma tela de taxa variável ligada.
        linhasWindows["vrrJanela"].Visibility = f?.Telas.Any(t => t.Suporta.Contains("freesync")) == true ? Visibility.Visible : Visibility.Collapsed;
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
