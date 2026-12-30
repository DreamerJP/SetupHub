using System.Windows;
using System.Windows.Controls;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

abstract class TelaComGraficos : Tela
{
    const string OutroLimite = "outro";
    static readonly (string, string)[] FiltroTexturas = { ("", "Do jogo"), ("2", "2x"), ("4", "4x"), ("8", "8x"), ("16", "16x") };

    Escolha limite = null!;
    CampoNum outro = null!;
    Botao marcaLimite = null!;
    Linha linhaLimite = null!, linhaMetodo = null!;
    Cartao cartaoAmpliacao = null!, cartaoResposta = null!, cartaoImagem = null!, cartaoNvidia = null!;
    readonly Dictionary<string, (Chave c, Linha linha)> chaves = new();
    readonly List<(string recurso, Botao voltar)> marcas = new();
    readonly Dictionary<string, (Botao abrir, List<Func<Ajustes3D, string?>> pintar)> detalhes = new();
    Deslizante nitidez = null!;
    Escolha vsync = null!, texturas = null!, suavizacao = null!, metodo = null!, tesselacao = null!, energiaNvidia = null!, vsyncNvidia = null!, texturasNvidia = null!;
    Linha linhaVsync = null!;
    Chave latencia = null!;

    protected abstract AlvoGrafico Alvo { get; }

    protected Cartao[] MontarGraficos() => [MontarAmpliacao(), MontarNvidia(), MontarResposta(), MontarImagem()];

    protected Linha MontarLimite()
    {
        limite = new Escolha(P.Medio);
        limite.Escolheu += v =>
        {
            if (v == OutroLimite) { outro.Visivel(true); outro.Focar(); return; }
            _ = Limite(v.Length == 0 ? 0 : int.Parse(v));
        };
        outro = new CampoNum("FPS");
        outro.Confirmou += v => _ = Limite(v is double d ? (int)Math.Round(d) : Alvo.Exe is null ? 0 : null);
        marcaLimite = Marca(() => { if (Alvo.Exe is not null) _ = Limite(null); });
        return linhaLimite = new Linha("Limite de quadros", null, K.Lin(8, marcaLimite, outro, limite));
    }

    protected void PintarGraficos(Config c, PerfilJogo? j)
    {
        bool amd = Fx is null || Fx.AjustesDeVideo && ComAmd;
        cartaoAmpliacao.Visivel(amd); cartaoResposta.Visivel(amd); cartaoImagem.Visivel(amd);
        cartaoNvidia.Visivel(ComNvidia && Fx is { AjustesDeVideo: true } && Fx.AreasLidas.Contains("graficos") && (j is null || AcoesJogos.Disponivel(Fx, "jogosNoDriver")));
        var g = AcoesJogos.Efetivos(c, Alvo, Fx);
        PintarLimite(j, g);
        foreach (var (recurso, voltar) in marcas) voltar.Visivel(AjustesGraficos.Proprio(j?.Graficos, recurso));
        if (amd) PintarAmd(g); else PintarNvidia(g);
    }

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
        var b = Marca(() => { if (Alvo.Exe is { } e) _ = AcoesJogos.VoltarAoPerfil(e, recurso, $"{nome}: igual ao perfil."); });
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
            detalhes[chave] = (abrir, detalhes.GetValueOrDefault(chave).pintar ?? new());
        }
        var linha = new Linha(nome, desc, ComMarca(chave, nome, abrir, c));
        if (abrir is not null)
        {
            var painel = K.SuspensoNaLinha(linha, new Pilha(0, sub), new Thickness(14, 0, 14, 0));
            abrir.Clique += () => painel.IsOpen = true;
        }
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
        bool foi = Alvo.Exe is not { } exe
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
}
