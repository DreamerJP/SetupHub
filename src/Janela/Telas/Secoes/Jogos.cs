using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Jogos : Tela
{
    // Na página de um jogo, a escolha de seguir o padrão dos jogos.
    const string Padrao = "*";
    const string OutroLimite = "outro";
    const double LarguraLista = 232;

    sealed record ItemJogo(Botao Botao, TextBlock Nome, TextBlock Sub);

    static readonly (string, string)[] FiltroTexturas = { ("", "Do jogo"), ("2", "2x"), ("4", "4x"), ("8", "8x"), ("16", "16x") };
    static readonly (string, string)[] Posicoes = { ("superior-esquerda", "Superior esquerda"), ("superior-direita", "Superior direita"), ("inferior-esquerda", "Inferior esquerda"), ("inferior-direita", "Inferior direita") };

    string? exe, editando, jogoAberto;
    Abas abas = null!;
    StackPanel lista = null!;
    string listaMontada = "";
    readonly Dictionary<string, ItemJogo> itens = new();
    ScrollViewer rolagemAjustes = null!;
    TextBlock titulo = null!, rotuloPerfil = null!;
    Escolha perfilEditado = null!, perfil = null!, ventoinhas = null!, luz = null!, limite = null!;
    Botao voltarTudo = null!, remover = null!, marcaLimite = null!;
    CampoNum outro = null!;
    CorEscolha cor = null!;
    Linha linhaVentoinhas = null!, linhaLuz = null!, linhaLimite = null!, linhaMetodo = null!;
    Cartao cartaoAmpliacao = null!, cartaoResposta = null!, cartaoImagem = null!, cartaoNvidia = null!;
    readonly Dictionary<string, (Chave c, Linha linha)> chaves = new();
    readonly List<(string recurso, Botao voltar)> marcas = new();
    readonly Dictionary<string, (Botao abrir, List<Func<Ajustes3D, string?>> pintar)> detalhes = new();
    Deslizante nitidez = null!;
    Escolha vsync = null!, texturas = null!, suavizacao = null!, metodo = null!, tesselacao = null!, energiaNvidia = null!, vsyncNvidia = null!, texturasNvidia = null!;
    Linha linhaVsync = null!;
    Chave latencia = null!;
    Chave sobreLigada = null!, sombra = null!;
    readonly Dictionary<string, (Chave c, Linha linha)> leituras = new();
    TextBlock previa = null!, notaSobre = null!;
    Border caixaPrevia = null!;
    Escolha posicao = null!, letra = null!;
    CorEscolha corSobre = null!;
    CampoAtalho atalho = null!;

    protected override FrameworkElement Montar()
    {
        abas = new Abas(("jogos", "Jogos"), ("sobreposicao", "Sobreposição"));
        var direita = new Pilha(Paleta.Vao, MontarCabeca(), new Lado(Paleta.Vao, 2, MontarAbrir(), MontarAmpliacao(), MontarNvidia(), MontarResposta(), MontarImagem())) { Margin = new Thickness(0, 0, 24, 24) };
        rolagemAjustes = Rolagem(direita);
        var cartaoLista = MontarLista();
        cartaoLista.Margin = new Thickness(0, 0, 0, 24);
        var jogos = K.Grade(K.P.L(LarguraLista).ToString(System.Globalization.CultureInfo.InvariantCulture) + " *", Paleta.Vao, cartaoLista, rolagemAjustes);
        var sobreposicao = new Pilha(Paleta.Vao, MontarSobreposicao()) { Margin = new Thickness(0, 0, 24, 24) };
        var rolagemSobre = Rolagem(sobreposicao);
        abas.Escolheu += a => { jogos.Visivel(a == "jogos"); rolagemSobre.Visivel(a == "sobreposicao"); };
        abas.Ir("jogos");
        abas.Margin = new Thickness(0, 0, 24, Paleta.Vao);
        DockPanel.SetDock(abas, Dock.Top);
        return new DockPanel { Margin = new Thickness(24, 0, 0, 0), Children = { abas, new Grid { Children = { jogos, rolagemSobre } } } };
    }

    public override void AbrirAba(string aba) => abas.Ir(aba);

    Border MontarLista()
    {
        lista = new StackPanel();
        var adicionar = Botao.Contorno("Adicionar jogo", () => App.Janela?.Sobrepor(new AdicionarJogo(Escolher, () => App.Janela?.Sobrepor(null)).Raiz));
        adicionar.HorizontalAlignment = HorizontalAlignment.Stretch;
        adicionar.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(adicionar, Dock.Bottom);
        var c = new Border { Background = P.Sup, CornerRadius = new CornerRadius(Paleta.RaioCartao), Padding = new Thickness(8), Child = new DockPanel { Children = { adicionar, Rolagem(lista) } } };
        if (P.Claro) { c.BorderBrush = P.Linha; c.BorderThickness = new Thickness(1); }
        return c;
    }

    void Escolher(string? e)
    {
        exe = e;
        Atualizar();
        rolagemAjustes.ScrollToTop();
        if (itens.TryGetValue(e ?? "", out var i)) i.Botao.BringIntoView();
    }

    void PintarLista(Config c)
    {
        var jogos = c.Jogos.Lista.OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
        var chave = string.Join("|", jogos.Select(j => j.Executavel + j.Nome));
        if (chave != listaMontada || itens.Count == 0)
        {
            listaMontada = chave;
            itens.Clear(); lista.Children.Clear();
            Item(null, "Todos os jogos");
            foreach (var j in jogos) Item(j.Executavel, j.Nome);
        }
        foreach (var (e, i) in itens)
        {
            var j = c.Jogos.Lista.FirstOrDefault(x => x.Executavel == e);
            bool on = e == (exe ?? "");
            i.Sub.Text = j is null ? Resumo(c.Jogos.Perfil, false) : Est?.Jogo == j.Nome ? "aberto agora" : Resumo(c.Jogos.PerfilDe(j), Personalizado(j));
            i.Botao.Fundo = on ? P.Sup2 : Brushes.Transparent;
            i.Nome.FontWeight = on ? FontWeights.Medium : FontWeights.Normal;
        }
    }

    void Item(string? e, string nome)
    {
        FrameworkElement icone;
        if (e is null) icone = K.Icone("M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z", 20, P.Secundario);
        else { var i = new Image(); _ = AdicionarJogo.PorIcone(i, e); icone = i; }
        icone.VerticalAlignment = VerticalAlignment.Center;
        var tn = K.T(nome);
        var ts = K.T("", 13, P.Apagado);
        var textos = K.Col(0, tn, ts);
        textos.VerticalAlignment = VerticalAlignment.Center;
        var b = new Botao { Height = P.E(50), Padding = new Thickness(10, 0, 8, 0), Margin = new Thickness(0, 0, 0, 2), ToolTip = nome, Child = K.Grade("28 *", 10, icone, textos) };
        b.Clique += () => Escolher(e);
        lista.Children.Add(b);
        itens[e ?? ""] = new ItemJogo(b, tn, ts);
    }

    static bool Personalizado(PerfilJogo j) => j.Perfil is not null || j.Ventoinhas is not null || j.Luz is not null || j.LimiteQuadros is not null || AjustesGraficos.Proprios(j.Graficos) > 0;

    static string Resumo(string? perfil, bool personalizado) =>
        perfil is not { Length: > 0 } ? personalizado ? "personalizado" : "sem perfil" : personalizado ? perfil + ", personalizado" : "perfil " + perfil;

    Grid MontarCabeca()
    {
        titulo = K.T("", 19, P.Texto, FontWeights.SemiBold);
        rotuloPerfil = K.T("Gráficos do perfil", 15, P.Secundario);
        perfilEditado = new Escolha();
        perfilEditado.Escolheu += v => { editando = v == "" ? null : v; Atualizar(); };
        voltarTudo = Botao.Contorno("Voltar gráficos ao perfil", () => { if (exe is string e) _ = AcoesJogos.VoltarAoPerfil(e, null, "Gráficos e limite do jogo iguais aos do perfil."); });
        remover = Botao.Contorno("Remover da lista", () => _ = Remover());
        return K.Grade("* auto", 12, titulo, K.Lin(10, rotuloPerfil, perfilEditado, voltarTudo, remover));
    }

    async Task Remover()
    {
        if (exe is string e && await AcoesJogos.Remover(e)) Escolher(null);
    }

    Cartao MontarAbrir()
    {
        Escolha Campo(string nome, Action<PerfilJogo, string?> noJogo, Action<ConfigJogos, string?> emTodos)
        {
            var e = new Escolha(P.Medio);
            e.Escolheu += v => _ = exe is null
                ? Gravar(c => emTodos(c.Jogos, v == "" ? null : v), $"{nome} de todos os jogos: alterado.", "jogos")
                : AcoesJogos.Jogo(exe, j => noJogo(j, v == Padrao ? null : v), $"{nome} do jogo: alterado.");
            return e;
        }
        perfil = Campo("Perfil do PC", (j, v) => j.Perfil = v, (j, v) => j.Perfil = v);
        ventoinhas = Campo("Nível das ventoinhas", (j, v) => j.Ventoinhas = v, (j, v) => j.Ventoinhas = v);
        luz = Campo("Plano de luz", (j, v) => j.Luz = v, (j, v) => j.Luz = v);
        cor = new CorEscolha();
        cor.Escolheu += v => _ = exe is string e ? AcoesJogos.Jogo(e, j => j.Cor = v, "Cor do jogo atualizada.") : null;
        limite = new Escolha(P.Medio);
        limite.Escolheu += v =>
        {
            if (v == OutroLimite) { outro.Visivel(true); outro.Focar(); return; }
            _ = Limite(v.Length == 0 ? 0 : int.Parse(v));
        };
        outro = new CampoNum("FPS");
        outro.Confirmou += v => _ = Limite(v is double d ? (int)Math.Round(d) : exe is null ? 0 : null);
        marcaLimite = Marca(() => { if (exe is not null) _ = Limite(null); });
        return new Cartao("Ao abrir", null,
            new Linha("Perfil do PC", null, perfil),
            linhaVentoinhas = new Linha("Ventoinhas", null, ventoinhas),
            linhaLuz = new Linha("Luz", null, K.Lin(8, cor, luz)),
            linhaLimite = new Linha("Limite de quadros", null, K.Lin(8, marcaLimite, outro, limite)));
    }

    // Os gráficos são de cada perfil: em "Todos os jogos" escolhe-se qual, e o jogo muda só o que for dele.
    AlvoGrafico Alvo => exe is null ? new(null, editando) : new(exe);

    static Botao Marca(Action voltar)
    {
        var b = new Botao
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
            ToolTip = "Próprio deste jogo. Voltar ao do perfil", Child = K.Icone("M9 14L4 9l5-5M4 9h10.5a5.5 5.5 0 0 1 0 11H11", 14, P.Texto, 2),
        };
        b.Clique += voltar;
        return b;
    }

    StackPanel ComMarca(string recurso, string nome, params UIElement?[] controles)
    {
        var b = Marca(() => { if (exe is string e) _ = AcoesJogos.VoltarAoPerfil(e, recurso, $"{nome}: igual ao perfil."); });
        marcas.Add((recurso, b));
        return K.Lin(8, controles.Prepend(b).ToArray());
    }

    Linha LinhaChave(string chave, params Linha[] sub)
    {
        var (_, nome, desc) = AcoesJogos.Chaves.First(x => x.Chave == chave);
        var c = new Chave();
        c.Mudou += on => _ = AcoesJogos.Alternar(Alvo, chave, on, $"{nome}: {(on ? "ligado" : "desligado")}.");
        Botao? abrir = null;
        if (sub.Length > 0)
        {
            abrir = new Botao { Width = 30, Height = 30, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Ajustes de " + nome, Child = K.Icone("M4 7h10M18 7h2M4 17h2M10 17h10M16 5v4M8 15v4", 16, P.Secundario) };
            var painel = K.Suspenso(abrir, new Pilha(0, sub) { Width = P.L(340) }, new Thickness(14, 4, 14, 4));
            abrir.Clique += () => painel.IsOpen = true;
            detalhes[chave] = (abrir, detalhes.GetValueOrDefault(chave).pintar ?? new());
        }
        var linha = new Linha(nome, desc, ComMarca(chave, nome, abrir, c));
        chaves[chave] = (c, linha);
        return linha;
    }

    Linha Nivel(string recurso, string nome, string faixa, string unidade, Func<Ajustes3D, int?> ler, Action<Ajustes3D, int> gravar, Func<Ajustes3D, int?>? teto = null)
    {
        var d = new Deslizante(0, 100, 1, v => $"{v:0}{unidade}", P.Medio);
        d.Mudou += v => _ = AcoesJogos.Graficos(Alvo, g => gravar(g, (int)v), $"{AjustesGraficos.Recurso(recurso).Nome}, {nome.ToLowerInvariant()}: {v:0}{unidade}.");
        Pintura(recurso).Add(a =>
        {
            var fx = Lida(faixa);
            double topo = 100;
            if (fx is { Disponivel: true }) { topo = teto?.Invoke(a) is int t && t > fx.Min ? Math.Min(t, fx.Max) : fx.Max; d.Faixa(fx.Min, topo, Math.Max(1, fx.Passo)); }
            d.IsEnabled = fx is { Disponivel: true };
            d.Valor = Math.Min(ler(a) ?? fx?.Atual ?? fx?.Min ?? 0, topo);
            return $"{nome.ToLowerInvariant()} de {d.Valor:0}{unidade}";
        });
        return new Linha(nome, null, d, traco: false);
    }

    Linha OpcaoAfmf(string nome, string campo, string[] valores, string[] textos, Func<Ajustes3D, string?> ler, Action<Ajustes3D, string> gravar)
    {
        var e = new Escolha(P.L(150), valores.Zip(textos));
        e.Escolheu += v => _ = AcoesJogos.Graficos(Alvo, g => gravar(g, v), $"{nome}: {textos[Array.IndexOf(valores, v)].ToLowerInvariant()}.");
        Pintura("afmf").Add(a =>
        {
            var fx = Lida(campo);
            e.IsEnabled = fx is { Disponivel: true };
            e.Selecionar(ler(a) ?? valores.ElementAtOrDefault((int)(fx?.Atual ?? 0)));
            return null;
        });
        return new Linha(nome, null, e, traco: false);
    }

    List<Func<Ajustes3D, string?>> Pintura(string recurso)
    {
        if (!detalhes.TryGetValue(recurso, out var d)) detalhes[recurso] = d = (null!, new());
        return d.pintar;
    }

    Cartao MontarAmpliacao() => cartaoAmpliacao = new Cartao("Ampliação e geração de quadros", null,
        LinhaChave("rsr", Nivel("rsr", "Nitidez", "rsrNitidez", "%", a => a.RsrNitidez, (a, v) => a.RsrNitidez = v)),
        LinhaChave("fsr"), LinhaChave("fsrQuadros"),
        LinhaChave("afmf",
            OpcaoAfmf("Busca de movimento", "afmfBusca", Validacao.BuscasAfmf, new[] { "Automática", "Normal", "Alta" }, a => a.AfmfBusca, (a, v) => a.AfmfBusca = v),
            OpcaoAfmf("Prioridade", "afmfDesempenho", Validacao.DesempenhosAfmf, new[] { "Automática", "Qualidade", "Desempenho" }, a => a.AfmfDesempenho, (a, v) => a.AfmfDesempenho = v),
            OpcaoAfmf("Em movimento rápido", "afmfResposta", Validacao.RespostasAfmf, new[] { "Repetir", "Misturar" }, a => a.AfmfResposta, (a, v) => a.AfmfResposta = v)));

    Cartao MontarResposta() => cartaoResposta = new Cartao("Resposta e fluidez", null,
        LinhaChave("antiLag"),
        LinhaChave("boost", Nivel("boost", "Resolução mínima", "boostResolucaoMin", "%", a => a.BoostResolucaoMin, (a, v) => a.BoostResolucaoMin = v)),
        LinhaChave("chill", Nivel("chill", "Mínimo", "chillFps", " FPS", a => a.ChillMin, (a, v) => { a.ChillMin = v; if (a.ChillMax < v) a.ChillMax = v; }, LimiteEmUso)),
        LinhaChave("enhancedSync"),
        linhaVsync = Lista(out vsync, "Sincronia vertical", "vsync", new[] { ("desligado-salvo-app", "Do jogo"), ("ligado-salvo-app", "Do jogo ou ligada"), ("sempre-desligado", "Sempre desligada"), ("sempre-ligado", "Sempre ligada") }, (g, v) => g.Vsync = v));

    Cartao MontarImagem()
    {
        nitidez = new Deslizante(0, 100, 1, v => $"{v:0}%", P.Medio);
        nitidez.Mudou += v => _ = Nitidez(v);
        return cartaoImagem = new Cartao("Imagem", null,
            new Linha("Nitidez de imagem", null, ComMarca("nitidez", "Nitidez de imagem", nitidez)),
            LinhaChave("morfologica"),
            Lista(out texturas, "Filtro de texturas", "anisotropica", FiltroTexturas, (g, v) => { g.Anisotropica = v != ""; if (v != "") g.AnisotropicaNivel = int.Parse(v); }),
            Lista(out suavizacao, "Suavização de bordas", "suavizacao", new[] { ("app", "Do jogo"), ("melhorar", "Do jogo, reforçada"), ("substituir 2", "2x"), ("substituir 4", "4x"), ("substituir 8", "8x") },
                (g, v) => { var p = v.Split(' '); g.Suavizacao = p[0]; if (p.Length > 1) g.SuavizacaoNivel = p[1]; }),
            linhaMetodo = Lista(out metodo, "Método da suavização", null, new[] { ("multiamostragem", "Múltipla"), ("adaptativa", "Adaptativa"), ("superamostragem", "Super") }, (g, v) => g.SuavizacaoMetodo = v),
            Lista(out tesselacao, "Tesselação", "tesselacao", new[] { ("amd", "Pela AMD"), ("app", "Do jogo"), ("1", "Desligada"), ("2", "Até 2x"), ("4", "Até 4x"), ("6", "Até 6x"), ("8", "Até 8x"), ("16", "Até 16x"), ("32", "Até 32x"), ("64", "Até 64x") },
                (g, v) => { bool nivel = int.TryParse(v, out int n); g.Tesselacao = nivel ? "substituir" : v; if (nivel) g.TesselacaoNivel = n; }));
    }

    Cartao MontarNvidia()
    {
        latencia = new Chave();
        latencia.Mudou += on => _ = AcoesJogos.Graficos(Alvo, g => g.AntiLag = on, $"Baixa latência: {(on ? "ligada" : "desligada")}.");
        var energia = Lista(out energiaNvidia, "Energia da placa", "modoEnergia", new[] { ("normal", "Normal"), ("adaptativo", "Adaptativo"), ("maximo", "Máximo") }, (g, v) => g.ModoEnergia = v);
        energia.Sub = "máximo: clock alto";
        return cartaoNvidia = new Cartao("Gráficos", null,
            new Linha("Baixa latência", "no máximo um quadro na fila", ComMarca("antiLag", "Baixa latência", latencia)),
            energia,
            Lista(out vsyncNvidia, "Sincronia vertical", "vsync", new[] { ("desligado-salvo-app", "Do jogo"), ("sempre-desligado", "Sempre desligada"), ("sempre-ligado", "Sempre ligada") }, (g, v) => g.Vsync = v),
            Lista(out texturasNvidia, "Filtro de texturas", "anisotropica", FiltroTexturas, (g, v) => { g.Anisotropica = v != ""; g.AnisotropicaNivel = v == "" ? null : int.Parse(v); }),
            K.Nota("Um jogo já aberto só muda ao ser reaberto."));
    }

    Linha Lista(out Escolha e, string nome, string? recurso, (string valor, string texto)[] ops, Action<Ajustes3D, string> mudar)
    {
        var escolha = e = new Escolha(P.Medio, ops);
        escolha.Escolheu += v => _ = AcoesJogos.Graficos(Alvo, g => mudar(g, v), $"{nome}: {ops.First(o => o.valor == v).texto.ToLowerInvariant()}.");
        return new Linha(nome, null, recurso is null ? escolha : ComMarca(recurso, nome, escolha));
    }

    Task<bool> Nitidez(double v)
    {
        int nivel = (int)Math.Round(Math.Max(v, Lida("nitidezNivel")?.Min ?? 0));
        return AcoesJogos.Alternar(Alvo, "nitidez", v >= 1, v < 1 ? "Nitidez desligada." : $"Nitidez em {nivel}%.", g => { if (v >= 1) g.NitidezNivel = nivel; });
    }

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
        App.Janela?.Aviso((l is null ? "Limite igual ao do perfil." : l == 0 ? "Sem limite de quadros." : $"Limite de {l} quadros por segundo.") + (chill && !continua ? " Chill também desligado." : ""));
    }

    static Faixa? Lida(string campo) => Campo("graficos." + campo);
    static bool Aceita(string campo) => Vale("graficos." + campo);

    static int? LimiteEmUso(Ajustes3D g)
    {
        var a = Json.Copia(g);
        double? Atual(string campo) => Aceita(campo) ? Lida(campo)!.Atual : null;
        a.Chill ??= Atual("chill") == 1;
        a.ChillMax ??= (int?)Atual("chillMax");
        // Na AMD, perfil sem limite escolhido desliga o do driver; na NVIDIA ele continua valendo.
        if (a.LimiteQuadros is null && ComNvidia && Atual("frtc") == 1) a.LimiteQuadros = (int?)Atual("frtcFps");
        return AjustesGraficos.Limite(a);
    }

    void PintarLimite(PerfilJogo? j, Ajustes3D g)
    {
        bool comLimite = Fx is null || Fx.RivaTuner || Fx.AjustesDeVideo;
        limite.IsEnabled = comLimite;
        linhaLimite.Sub = comLimite ? null : "requer o RivaTuner";
        int tela = (int)Math.Round(Fx?.Telas.FirstOrDefault()?.Hz ?? 0);
        var ops = new List<(string valor, string texto, string? sub)> { ("", "Sem limite", "desempenho máximo"), ("60", "60 FPS", "menor consumo e ruído") };
        if (tela > 63)
        {
            int abaixo = tela - 3;
            var sincronia = Fx?.Pecas.PlacaDeVideo.Fabricante switch { Fabricante.Amd => "FreeSync", Fabricante.Nvidia => "G-SYNC", _ => "sincronia variável" };
            ops.Add((abaixo.ToString(), $"{abaixo} FPS", $"recomendado com {sincronia}"));
            ops.Add((tela.ToString(), $"{tela} FPS", "igual à taxa da tela"));
        }
        ops.Add((OutroLimite, "Outro valor", null));
        limite.Opcoes(ops);
        var emUso = LimiteEmUso(g);
        var valor = emUso?.ToString() ?? "";
        bool pronto = ops.Any(o => o.valor == valor);
        limite.Selecionar(pronto ? valor : OutroLimite);
        outro.Definir(pronto ? null : emUso);
        outro.Visivel(!pronto);
        marcaLimite.Visivel(j?.LimiteQuadros is not null);
    }

    Lado MontarSobreposicao()
    {
        sobreLigada = new Chave();
        sobreLigada.Mudou += on => Sobre(s => s.Ligada = on);
        previa = new TextBlock { FontSize = 13, LineHeight = 17 };
        caixaPrevia = new Border { Margin = new Thickness(12, 10, 12, 10), Child = previa };
        var fundo = new Border
        {
            Height = P.E(200), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 8), Child = caixaPrevia,
            Background = new LinearGradientBrush(Color.FromRgb(0x3A, 0x45, 0x52), Color.FromRgb(0x1B, 0x22, 0x2B), 60),
        };
        notaSobre = K.Nota("Indisponível: RivaTuner não instalado.", 14, P.Morno);
        posicao = new Escolha(P.Medio, Posicoes);
        posicao.Escolheu += v => Sobre(s => s.Posicao = v);
        letra = new Escolha(P.L(130), AcoesJogos.Fontes);
        letra.Escolheu += v => Sobre(s => s.Fonte = v);
        corSobre = new CorEscolha();
        corSobre.Escolheu += v => Sobre(s => s.Cor = v);
        sombra = new Chave();
        sombra.Mudou += on => Sobre(s => s.Fundo = on);
        atalho = new CampoAtalho { AceitaVazio = true };
        atalho.Gravou += a => Sobre(s => s.Atalho = a ?? "");
        var esquerda = new Pilha(Paleta.Vao,
            new Cartao("Sobreposição no jogo", sobreLigada, notaSobre, fundo),
            Pilha.Cresce(new Cartao("Aparência", null,
                new Linha("Posição na tela", null, posicao),
                new Linha("Letra e cor", null, K.Lin(8, corSobre, letra)),
                new Linha("Sombra no texto", null, sombra),
                new Linha("Atalho para mostrar e esconder", null, atalho),
                new Linha("Ajustes avançados", "no RivaTuner", Botao.Contorno("Abrir", () => _ = AcoesJogos.TelaRivaTuner())))));

        var cartaoLeituras = new Cartao("Leituras exibidas", null);
        var ordem = AcoesJogos.Sobreposicao.Select(x => x.Leitura).ToList();
        foreach (var (leitura, nome) in AcoesJogos.Sobreposicao)
        {
            var c = new Chave();
            c.Mudou += on => Sobre(s =>
            {
                if (on && !s.Leituras.Contains(leitura)) s.Leituras.Add(leitura); else if (!on) s.Leituras.Remove(leitura);
                s.Leituras = s.Leituras.OrderBy(x => ordem.IndexOf(x) is int i && i >= 0 ? i : ordem.Count).ToList();
            });
            var linha = new Linha(nome, null, c, 40);
            leituras[leitura] = (c, linha);
            cartaoLeituras.Com(linha);
        }
        return new Lado(Paleta.Vao, esquerda, cartaoLeituras);
    }

    static void Sobre(Action<Sobreposicao> mudar) => _ = Gravar(c => mudar(c.Jogos.Sobreposicao));

    public override void NovaConfig(Config c)
    {
        if (exe is not null && c.Jogos.Lista.All(j => j.Executavel != exe)) exe = null;
        Atualizar();
    }

    public override void NovasFaixas(Faixas f) => Atualizar();

    public override void Mostrada()
    {
        _ = App.Lig.RelerFaixas();
        base.Mostrada();
    }

    void Atualizar()
    {
        if (Cfg is not { } c) return;
        PintarLista(c);
        var j = c.Jogos.Lista.FirstOrDefault(x => x.Executavel == exe);
        bool todos = j is null;
        titulo.Text = j?.Nome ?? "Todos os jogos";
        PintarPerfilEditado(c, todos);
        PintarEscolhas(c, j);
        remover.Visivel(!todos); voltarTudo.Visivel(!todos);
        voltarTudo.IsEnabled = j is not null && (j.LimiteQuadros is not null || AjustesGraficos.Proprios(j.Graficos) > 0);
        linhaVentoinhas.Visivel(Fx is null || NiveisVentoinhas);
        linhaLuz.Visivel(ComLuz);
        bool amd = Fx is null || Fx.AjustesDeVideo && ComAmd;
        cartaoAmpliacao.Visivel(amd); cartaoResposta.Visivel(amd); cartaoImagem.Visivel(amd);
        cartaoNvidia.Visivel(ComNvidia && Fx is { AjustesDeVideo: true } && Fx.AreasLidas.Contains("graficos") && (todos || AcoesJogos.Disponivel(Fx, "jogosNoDriver")));
        var g = AcoesJogos.Efetivos(c, Alvo, Fx);
        PintarLimite(j, g);
        foreach (var (recurso, voltar) in marcas) voltar.Visivel(AjustesGraficos.Proprio(j?.Graficos, recurso));
        if (amd) PintarAmd(g); else PintarNvidia(g);
        PintarSobre(c.Jogos.Sobreposicao);
    }

    void PintarAmd(Ajustes3D g)
    {
        foreach (var (chave, _, desc) in AcoesJogos.Chaves)
        {
            var (ch, linha) = chaves[chave];
            bool aceita = Aceita(chave), ligada = AcoesJogos.Ligado(g, chave, Fx);
            ch.Ligada = ligada;
            ch.IsEnabled = aceita;
            linha.Sub = aceita || Fx is null ? desc : Lida(chave)?.Motivo ?? "não aceito pelo driver";
            if (!detalhes.TryGetValue(chave, out var d)) continue;
            d.abrir.Visivel(aceita && ligada);
            var resumo = d.pintar.Select(p => p(g)).OfType<string>().ToList();
            if (aceita && ligada && resumo.Count > 0) linha.Sub = string.Join(", ", resumo);
        }
        var fn = Lida("nitidezNivel");
        nitidez.Faixa(0, fn is { Disponivel: true } ? fn.Max : 100, fn is { Disponivel: true } ? Math.Max(1, fn.Passo) : 1);
        nitidez.Valor = g.Nitidez ?? Lida("nitidez")?.Atual == 1 ? g.NitidezNivel ?? fn?.Atual ?? 0 : 0;
        nitidez.IsEnabled = Aceita("nitidez");
        bool enhanced = Aceita("enhancedSync") && AcoesJogos.Ligado(g, "enhancedSync", Fx);
        vsync.Selecionar(g.Vsync ?? Validacao.ModosVsync.ElementAtOrDefault((int)(Lida("vsync")?.Atual ?? 1)));
        vsync.IsEnabled = Aceita("vsync") && !enhanced;
        linhaVsync.Sub = enhanced ? "substituída pelo Enhanced Sync" : null;
        texturas.Selecionar(g.Anisotropica ?? Lida("anisotropica")?.Atual == 1 ? (g.AnisotropicaNivel ?? (int?)Lida("anisotropicaNivel")?.Atual ?? 16).ToString() : "");
        texturas.IsEnabled = Aceita("anisotropica");
        var aa = g.Suavizacao ?? Validacao.ModosSuavizacao.ElementAtOrDefault((int)(Lida("suavizacao")?.Atual ?? 0)) ?? "app";
        suavizacao.Selecionar(aa != "substituir" ? aa : $"{aa} {g.SuavizacaoNivel ?? Lida("suavizacaoNivel")?.Atual?.ToString("0") ?? "4"}");
        suavizacao.IsEnabled = Aceita("suavizacao");
        linhaMetodo.Visivel(aa != "app");
        metodo.Selecionar(g.SuavizacaoMetodo ?? Validacao.MetodosSuavizacao.ElementAtOrDefault((int)(Lida("suavizacaoMetodo")?.Atual ?? 0)));
        metodo.IsEnabled = Aceita("suavizacaoMetodo");
        var te = g.Tesselacao ?? Validacao.ModosTesselacao.ElementAtOrDefault((int)(Lida("tesselacao")?.Atual ?? 0)) ?? "amd";
        tesselacao.Selecionar(te == "substituir" ? (g.TesselacaoNivel ?? Lida("tesselacaoNivel")?.Atual ?? 64).ToString() : te);
        tesselacao.IsEnabled = Aceita("tesselacao");
    }

    void PintarNvidia(Ajustes3D g)
    {
        static string? Atual(string campo, string[] nomes) => Lida(campo)?.Atual is double i ? nomes.ElementAtOrDefault((int)i) : null;
        latencia.Ligada = g.AntiLag ?? Lida("antiLag")?.Atual == 1;
        latencia.IsEnabled = Aceita("antiLag");
        energiaNvidia.Selecionar(g.ModoEnergia ?? Atual("modoEnergia", Validacao.ModosEnergia));
        energiaNvidia.IsEnabled = Aceita("modoEnergia");
        vsyncNvidia.Selecionar(g.Vsync ?? Atual("vsync", Validacao.ModosVsync));
        vsyncNvidia.IsEnabled = Aceita("vsync");
        texturasNvidia.Selecionar(g.Anisotropica ?? Lida("anisotropica")?.Atual == 1 ? (g.AnisotropicaNivel ?? (int?)Lida("anisotropicaNivel")?.Atual)?.ToString() : "");
        texturasNvidia.IsEnabled = Aceita("anisotropica");
    }

    void PintarEscolhas(Config c, PerfilJogo? j)
    {
        void Pintar(Escolha e, IEnumerable<(string valor, string texto)> opcoes, string? doJogo, string? padrao)
        {
            var ops = opcoes.ToList();
            if (j is null) { e.Opcoes(ops); e.Selecionar(padrao ?? ""); return; }
            var texto = ops.FirstOrDefault(o => o.valor == (padrao ?? "")).texto ?? padrao;
            e.Opcoes(ops.Select(o => (o.valor, o.texto, (string?)null)).Prepend((Padrao, "Do padrão", texto)));
            e.Selecionar(doJogo ?? Padrao);
        }
        Pintar(perfil, c.Perfis.Select(p => (p.Nome, p.Nome)).Append(("", "Sem alteração")), j?.Perfil, c.Jogos.Perfil);
        Pintar(ventoinhas, AcoesVentoinhas.Niveis.Prepend(("", "Do perfil")), j?.Ventoinhas, c.Jogos.Ventoinhas);
        Pintar(luz, c.Luz.Planos.Select(p => (p.Nome, p.Nome)).Prepend(("", "Sem alteração")), j?.Luz, c.Jogos.Luz);
        cor.Visivel(j is not null && c.Jogos.LuzDe(j) == "Jogo");
        cor.Definir(j?.Cor ?? c.Luz.Planos.FirstOrDefault(p => p.Nome == "Jogo")?.Efeito.Cores.FirstOrDefault() ?? "#6FC3E8");
    }

    void PintarPerfilEditado(Config c, bool todos)
    {
        // Perfil sem a área de gráficos usa os que estiverem valendo, e só dá para editá-los sem nome.
        var nomes = c.Perfis.Where(p => p.Areas.Contains("graficos")).Select(p => p.Nome).ToList();
        bool ativoGuarda = nomes.Contains(c.PerfilAtivo);
        if (editando is null ? ativoGuarda : !nomes.Contains(editando))
            editando = c.Jogos.Perfil is { } p && nomes.Contains(p) ? p : ativoGuarda ? c.PerfilAtivo : null;
        var ops = nomes.Select(n => (n, n)).ToList();
        if (!ativoGuarda) ops.Add(("", "Em uso agora"));
        perfilEditado.Opcoes(ops);
        perfilEditado.Selecionar(editando ?? "");
        bool mostrar = todos && (Fx is null || Fx.AjustesDeVideo);
        perfilEditado.Visivel(mostrar); rotuloPerfil.Visivel(mostrar);
    }

    void PintarSobre(Sobreposicao s)
    {
        sobreLigada.Ligada = s.Ligada;
        foreach (var (l, x) in leituras) x.c.Ligada = s.Leituras.Contains(l);
        posicao.Selecionar(s.Posicao);
        letra.Selecionar(s.Fonte);
        corSobre.Definir(s.Cor);
        sombra.Ligada = s.Fundo;
        atalho.Definir(s.Atalho);
        AcoesJogos.PintarPrevia(s, previa);
        caixaPrevia.Opacity = s.Ligada ? 1 : 0.35;
        caixaPrevia.HorizontalAlignment = s.Posicao.EndsWith("direita") ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        caixaPrevia.VerticalAlignment = s.Posicao.StartsWith("inferior") ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        notaSobre.Visivel(Fx?.RivaTuner == false);
        previa.Text = AcoesJogos.TextoPrevia(s, Est);
    }

    public override void Estado(Estado e)
    {
        if (Cfg is not { } c) return;
        if (abas.Valor == "sobreposicao") previa.Text = AcoesJogos.TextoPrevia(c.Jogos.Sobreposicao, e);
        leituras["gpu.consumo"].linha.Visivel(!SemLeitura(e.Gpu.ConsumoTotal ?? e.Gpu.Consumo));
        if (e.Jogo == jogoAberto) return;
        jogoAberto = e.Jogo;
        PintarLista(c);
    }
}
