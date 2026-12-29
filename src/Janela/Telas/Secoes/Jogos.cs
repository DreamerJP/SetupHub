using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Jogos : TelaComGraficos
{
    // Na página de um jogo, a escolha de seguir o padrão dos jogos.
    const string Padrao = "*";
    const double LarguraLista = 232;

    sealed record ItemJogo(Botao Botao, TextBlock Nome, TextBlock Sub);

    static readonly (string, string)[] Posicoes = { ("superior-esquerda", "Superior esquerda"), ("superior-direita", "Superior direita"), ("inferior-esquerda", "Inferior esquerda"), ("inferior-direita", "Inferior direita") };

    string? exe, jogoAberto;
    Abas abas = null!;
    StackPanel lista = null!;
    string listaMontada = "";
    readonly Dictionary<string, ItemJogo> itens = new();
    ScrollViewer rolagemAjustes = null!;
    TextBlock titulo = null!;
    Escolha perfil = null!, ventoinhas = null!, luz = null!;
    Botao voltarTudo = null!, remover = null!;
    CorEscolha cor = null!;
    Linha linhaVentoinhas = null!, linhaLuz = null!, linhaLimite = null!;
    Cartao[] cartoesGraficos = null!;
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
        cartoesGraficos = MontarGraficos();
        var direita = new Pilha(Paleta.Vao, MontarCabeca(), new Lado(Paleta.Vao, 2, [MontarAbrir(), .. cartoesGraficos])) { Margin = new Thickness(0, 0, 24, 24) };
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
        voltarTudo = Botao.Contorno("Voltar gráficos ao perfil", () => { if (exe is string e) _ = AcoesJogos.VoltarAoPerfil(e, null, "Gráficos e limite do jogo iguais aos do perfil."); });
        remover = Botao.Contorno("Remover da lista", () => _ = Remover());
        return K.Grade("* auto", 12, titulo, K.Lin(10, voltarTudo, remover));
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
        return new Cartao("Ao abrir", null,
            new Linha("Perfil do PC", null, perfil),
            linhaVentoinhas = new Linha("Ventoinhas", null, ventoinhas),
            linhaLuz = new Linha("Luz", null, K.Lin(8, cor, luz)),
            linhaLimite = MontarLimite());
    }

    protected override AlvoGrafico Alvo => new(exe);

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
        PintarEscolhas(c, j);
        remover.Visivel(!todos); voltarTudo.Visivel(!todos);
        voltarTudo.IsEnabled = j is not null && (j.LimiteQuadros is not null || AjustesGraficos.Proprios(j.Graficos) > 0);
        linhaVentoinhas.Visivel(Fx is null || NiveisVentoinhas);
        linhaLuz.Visivel(ComLuz);
        linhaLimite.Visivel(!todos);
        if (todos) foreach (var cartao in cartoesGraficos) cartao.Visivel(false);
        else PintarGraficos(c, j);
        PintarSobre(c.Jogos.Sobreposicao);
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
