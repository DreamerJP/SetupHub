using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Perfis : TelaComGraficos
{
    static readonly (string Id, string Nome, string Tela, string? Aba)[] Areas =
    {
        ("ventoinhas", "Ventoinhas", "ventoinhas", null), ("processador", "Processador", "processador", null), ("placaDeVideo", "Placa de vídeo", "placaDeVideo", null),
        ("luz", "Luz", "luz", null), ("energia", "Energia", "energia", null), ("graficos", "Ajustes gráficos", "perfis", "graficos"), ("sobreposicao", "Sobreposição", "jogos", "sobreposicao"),
    };

    sealed record LinhaArea(Border Linha, TextBlock Valor, TextBlock Conferencia, Botao Abrir, Chave Chave);

    string? sel;
    Lado quadros = null!;
    string quadrosMontados = "";
    readonly Dictionary<string, (Botao b, TextBlock sub, TextBlock ativo)> itens = new();
    Cartao cartaoAreas = null!;
    readonly Dictionary<string, LinhaArea> areas = new();
    MenuAcoes mais = null!;
    Botao aplicar = null!, reaplicar = null!;
    CampoAtalho atalho = null!;
    Pilha programas = null!;
    string programasMontados = "";
    CampoTexto inicio = null!, fim = null!;
    CampoNum semUso = null!;
    TextBlock ultima = null!;
    string? ultimaVista;
    bool alteradoVisto, vendoGraficos;
    FrameworkElement[] partesPerfil = null!, partesGraficos = null!;
    TextBlock tituloGraficos = null!;

    protected override FrameworkElement Montar()
    {
        quadros = new Lado(8, 4);
        var novo = Botao.Contorno("Novo", () => _ = Novo());
        var importar = Botao.Contorno("Importar", () => _ = Importar());
        var topo = K.Grade("* auto", 16, quadros, K.Col(8, novo, importar));
        foreach (var b in new[] { novo, importar }) b.HorizontalAlignment = HorizontalAlignment.Stretch;
        var direita = new Pilha(Paleta.Vao, MontarAtivacao(), Pilha.Cresce(MontarUltima()));
        partesPerfil = [topo, new Lado(Paleta.Vao, MontarAreas(), direita)];

        tituloGraficos = K.T("", 19, P.Texto, FontWeights.SemiBold);
        partesGraficos =
        [
            K.Grade("auto *", 14, Botao.Contorno("Voltar", MostrarPerfis), tituloGraficos),
            new Lado(Paleta.Vao, 2, [new Cartao("Quadros por segundo", null, MontarLimite()), .. MontarGraficos()]),
        ];
        return new Pilha(Paleta.Vao, [.. partesPerfil, .. partesGraficos]);
    }

    protected override AlvoGrafico Alvo => new(null, sel);

    static bool GuardaGraficos(Perfil p) => p.Areas.Contains("graficos") && AreaExiste("graficos");

    void MostrarPerfis() { vendoGraficos = false; Atualizar(); }

    public override void VoltarAoInicio() => MostrarPerfis();

    public override void AbrirAba(string aba)
    {
        if (aba != "graficos" || Cfg is not { } c) return;
        var guardam = c.Perfis.Where(GuardaGraficos).Select(p => p.Nome).ToList();
        if (sel is null || !guardam.Contains(sel)) sel = guardam.Contains(c.PerfilAtivo) ? c.PerfilAtivo : guardam.FirstOrDefault() ?? sel;
        vendoGraficos = true;
        Atualizar();
        (Raiz as ScrollViewer)?.ScrollToTop();
        _ = App.Lig.RelerFaixas();
    }

    static Perfil? Perfil(Config? c, string? nome) => c?.Perfis.FirstOrDefault(p => p.Nome == nome);

    void Escolher(string? nome) { sel = nome; Atualizar(); }

    async Task Novo()
    {
        if (Cfg is not { } c) return;
        int k = 1; string nome;
        do { nome = $"Meu perfil {k++}"; } while (c.Perfis.Any(p => p.Nome.Equals(nome, StringComparison.OrdinalIgnoreCase)));
        if (await Fazer("perfil.salvar", Ligacao.Args(("nome", nome)), $"{nome} criado com o estado atual.")) Escolher(nome);
    }

    void PintarQuadros(Config c)
    {
        var chave = string.Join("|", c.Perfis.Select(p => p.Nome));
        if (chave != quadrosMontados)
        {
            quadrosMontados = chave;
            quadros.Children.Clear(); itens.Clear();
            foreach (var p in c.Perfis)
            {
                var nome = p.Nome;
                var sub = K.T("", 13, P.Apagado);
                var ativo = K.T("", 13, P.Cpu, FontWeights.Medium);
                var textos = K.Col(1, K.T(nome, 16, P.Texto, FontWeights.SemiBold), sub);
                textos.VerticalAlignment = VerticalAlignment.Center;
                var b = new Botao { MinHeight = P.E(76), Padding = new Thickness(16, 8, 14, 8), CornerRadius = new CornerRadius(Paleta.RaioCartao), BorderThickness = new Thickness(1), Child = K.Grade("* auto", 8, textos, ativo) };
                b.Clique += () => Escolher(nome);
                quadros.Children.Add(b);
                itens[nome] = (b, sub, ativo);
            }
        }
        foreach (var p in c.Perfis)
        {
            var (b, sub, ativo) = itens[p.Nome];
            bool on = p.Nome == sel;
            b.Fundo = P.Sup; b.BorderBrush = on ? P.Texto : P.Claro ? P.Linha : P.Sup;
            sub.Text = string.IsNullOrEmpty(p.Atalho) ? "sem atalho" : p.Atalho.Replace("+", " ");
            ativo.Text = p.Nome != c.PerfilAtivo ? "" : Est?.PerfilAlterado == true ? "ativo, alterado" : "ativo";
        }
    }

    Cartao MontarAreas()
    {
        aplicar = Botao.Cheio("Aplicar", Aplicar);
        mais = new MenuAcoes("Mais");
        cartaoAreas = new Cartao("", K.Lin(8, aplicar, mais));
        foreach (var (id, nome, tela, aba) in Areas)
        {
            var valor = K.T("");
            var conf = K.T("alterado depois", 13, P.Morno);
            conf.ToolTip = "Ajuste em uso diferente do guardado no perfil";
            var c = new Chave();
            c.Mudou += on => _ = Area(id, nome, on);
            var abrir = new Botao { Width = 28, Height = 28, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Abrir " + nome, Child = K.Icone("M9 6l6 6-6 6", 14, P.Apagado, 2) };
            abrir.Clique += () => App.Janela?.Ir(tela, aba);
            var linha = new Border
            {
                MinHeight = P.E(46), BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0),
                Child = K.Grade($"{P.L(118).ToString(System.Globalization.CultureInfo.InvariantCulture)} * auto auto", 10, K.T(nome), K.Col(0, valor, conf), abrir, c),
            };
            ((FrameworkElement)valor.Parent).VerticalAlignment = VerticalAlignment.Center;
            areas[id] = new LinhaArea(linha, valor, conf, abrir, c);
            cartaoAreas.Com(linha);
        }
        return cartaoAreas;
    }

    Task<bool> Area(string area, string nome, bool on) =>
        Gravar(c => { if (Perfil(c, sel) is { } p) LigarArea(c, p, area, on); }, $"{nome}: {(on ? "aplicado por" : "não alterado por")} {sel}.");

    // Ligar uma área que o perfil nunca guardou grava nela o estado atual.
    static void LigarArea(Config c, Perfil p, string area, bool on)
    {
        if (!on) { p.Areas.Remove(area); return; }
        if (!p.Areas.Contains(area)) p.Areas.Add(area);
        switch (area)
        {
            case "ventoinhas" when p.Ventoinhas is null: p.Ventoinhas = Json.Copia(c.Ventoinhas); p.Ventoinhas.Grupos = new(); break;
            case "processador" when p.Processador is null: p.Processador = AjustesConfirmados.SemSmt(c.Processador); break;
            case "placaDeVideo" when p.PlacaDeVideo is null: p.PlacaDeVideo = Json.Copia(c.PlacaDeVideo); break;
            case "luz" when p.Luz is null: p.Luz = new ConfigLuz { Plano = c.Luz.Plano, Ligada = c.Luz.Ligada, Saidas = new(), Planos = new() }; break;
            case "energia" when p.Energia is null: p.Energia = new ConfigEnergia { Plano = c.Energia.Plano }; break;
            case "graficos" when p.Graficos is null: p.Graficos = Json.Copia(c.Jogos.Global); break;
            case "sobreposicao" when p.Sobreposicao is null: p.Sobreposicao = Json.Copia(c.Jogos.Sobreposicao); break;
        }
    }

    static string Descrever(Perfil p, string area) => area switch
    {
        "ventoinhas" when p.Ventoinhas is { } v => (AcoesVentoinhas.Niveis.FirstOrDefault(n => n.Item1 == v.Nivel).Item2 ?? "Personalizado") + (v.Saidas.FirstOrDefault(s => s.Id == "cpu") is { } cpu
            ? cpu.Modo == "fixo" ? $", processador fixo em {cpu.Fixo:0}%" : cpu.Modo == "curva" ? $", {Curvas.Avaliar(cpu.Curva, 75):0}% a 75 °C" : ", processador pela BIOS" : ""),
        "processador" when p.Processador is { } c => (c.Eco == true ? "Eco" : c.CoTodos is int co0 && co0 != 0 ? "Manual"
            : Padroes.ModoPpt(c.Ppt, Fx) switch { "eco" => "Eco", "maximo" => "Máximo", "padrao" => "Padrão", _ => "Manual" })
            + (c.Ppt is int w && w > 0 ? $", {w} W" : "") + (c.CoTodos is int co && co != 0 ? $", curva {co:+0;-0}" : ""),
        "placaDeVideo" when p.PlacaDeVideo is { } g => g.Modo == "eficiencia" ? "Eficiência" : Json.Texto(g) == Json.Texto(new ConfigPlacaDeVideo()) ? "Automático"
            : Json.Texto(g) == Json.Texto(new ConfigPlacaDeVideo { LimiteEnergia = 0 }) ? "Energia de fábrica" : "Manual" + (g.LimiteEnergia is int le && le != 0 ? $", energia {le:+0;-0}%" : "") + (g.Tensao is int t && t != 0 ? $", tensão {t:+0;-0} mV" : ""),
        "luz" when p.Luz is { } l => l.Ligada ? l.Plano : "Apagada",
        "energia" when p.Energia is { } e => e.Plano is string id ? "Plano " + Padroes.NomePlano(id) : "Plano sem alteração",
        "graficos" when p.Graficos is { } a => Ligados(a),
        "sobreposicao" when p.Sobreposicao is { } s => s.Ligada ? $"Ligada, {s.Leituras.Count} {(s.Leituras.Count == 1 ? "leitura" : "leituras")}" : "Desligada",
        _ => "não guardado",
    };

    static string Ligados(Ajustes3D a)
    {
        var l = new List<string>();
        if (ComNvidia)
        {
            if (a.AntiLag == true) l.Add("Baixa latência");
            if (a.ModoEnergia is { } m) l.Add(m switch { "maximo" => "Clock no máximo", "adaptativo" => "Energia adaptativa", _ => "Energia normal" });
            if (a.Vsync is "sempre-ligado" or "sempre-desligado") l.Add("Sincronia vertical " + (a.Vsync == "sempre-ligado" ? "ligada" : "desligada"));
        }
        else
        {
            l.AddRange(AcoesJogos.Chaves.Where(x => AcoesJogos.Chave(a, x.Chave) == true).Select(x => x.Nome));
            if (a.AmpliacaoVideo == true) l.Add("Ampliação de vídeos");
        }
        if (AjustesGraficos.Limite(a) is int fps) l.Add($"até {fps} FPS");
        return l.Count switch { 0 => "Do driver", <= 3 => string.Join(", ", l), _ => $"{l[0]}, {l[1]} e mais {l.Count - 2}" };
    }

    Cartao MontarAtivacao()
    {
        atalho = new CampoAtalho { AceitaVazio = true };
        atalho.Gravou += a => _ = Gravar(c => { if (Perfil(c, sel) is { } p) p.Atalho = a; }, a is null ? "Perfil sem atalho." : $"Atalho {a.Replace("+", " ")} para {sel}.");
        programas = new Pilha(0);
        inicio = Hora(); fim = Hora();
        semUso = new CampoNum("min");
        semUso.Confirmou += v => _ = Gravar(c => { if (Perfil(c, sel) is { } p) p.MinutosSemUso = v is double d && d >= 1 ? (int)Math.Round(d) : null; },
            v is >= 1 ? $"{sel} aplicado após {v:0} min sem uso." : $"{sel} sem ativação por falta de uso.");
        return new Cartao("Ativação automática", null,
            new Linha("Atalho de teclado", null, atalho),
            new Linha("Ao abrir um programa", null, Botao.Contorno("Escolher", () => _ = Programa())),
            programas,
            new Linha("Em um horário", "início e fim", K.Lin(8, inicio, fim)),
            new Linha("PC sem uso", "ao fim, retorna o perfil anterior", semUso));
    }

    CampoTexto Hora()
    {
        var c = new CampoTexto(P.L(76), "00:00") { Aceita = s => s.Length == 0 || Validacao.HorarioValido(s) };
        c.Confirmou += h => _ = Horario();
        return c;
    }

    Cartao MontarUltima()
    {
        ultima = K.Nota("", 15, P.Secundario);
        reaplicar = Botao.Contorno("Aplicar novamente", Aplicar);
        return new Cartao("Última aplicação", reaplicar, ultima);
    }

    void Aplicar() { if (sel is string s) _ = Fazer("perfil.aplicar", Ligacao.Args(("nome", s), ("origem", "janela"))); }

    async Task Programa()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Programas (*.exe)|*.exe", Title = "Escolher programa" };
        if (d.ShowDialog() != true) return;
        var arq = d.FileName;
        await Gravar(c => { if (Perfil(c, sel) is { } p && !p.Programas.Contains(arq, StringComparer.OrdinalIgnoreCase)) p.Programas.Add(arq); }, $"{sel} aplicado ao abrir {Path.GetFileNameWithoutExtension(arq)}.");
    }

    void PintarProgramas(Perfil p)
    {
        var chave = p.Nome + "|" + string.Join("|", p.Programas);
        if (chave == programasMontados) return;
        programasMontados = chave;
        programas.Children.Clear();
        foreach (var arq in p.Programas)
        {
            var nome = Path.GetFileNameWithoutExtension(arq);
            var tirar = new Botao { Width = 28, Height = 28, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Remover", Child = K.Icone("M7 7l10 10M17 7L7 17", 14, P.Apagado, 2) };
            tirar.Clique += () => _ = Gravar(c => Perfil(c, sel)?.Programas.RemoveAll(x => x.Equals(arq, StringComparison.OrdinalIgnoreCase)), $"{sel} sem ativação por {nome}.");
            programas.Children.Add(new Linha(nome, null, tirar, 34, false) { ToolTip = arq, Margin = new Thickness(14, 0, 0, 0) });
        }
    }

    async Task Horario()
    {
        string i = inicio.Texto, f = fim.Texto;
        if (i.Length > 0 != f.Length > 0) return;
        await Gravar(c => { if (Perfil(c, sel) is { } p) p.Horario = i.Length == 0 ? null : $"{i}-{f}"; }, i.Length == 0 ? $"{sel} sem horário." : $"{sel} aplicado das {i} às {f}.");
    }

    void Confirmar(string titulo, string texto, string acao, Func<Task> fazer)
    {
        var cancelar = Botao.Contorno("Cancelar", () => App.Janela?.Sobrepor(null));
        var ok = Botao.Cheio(acao, () => { App.Janela?.Sobrepor(null); _ = fazer(); });
        var rodape = K.Lin(8, cancelar, ok);
        rodape.HorizontalAlignment = HorizontalAlignment.Right;
        App.Janela?.Sobrepor(Dialogo.Montar(titulo, K.T(sel ?? "", 14, P.Apagado), K.Nota(texto, 15, P.Secundario), rodape, 420));
    }

    void Renomear()
    {
        if (sel is not { } nome) return;
        var campo = new CampoTexto(double.NaN) { Aceita = s => s.Length is > 0 and <= 40 };
        campo.Definir(nome);
        async Task Gravar()
        {
            if (campo.Texto is not { Length: > 0 and <= 40 } novo) return;
            App.Janela?.Sobrepor(null);
            if (novo != nome && await Fazer("perfil.renomear", Ligacao.Args(("nome", nome), ("novo", novo)), $"Perfil renomeado para {novo}.")) Escolher(novo);
        }
        var cancelar = Botao.Contorno("Cancelar", () => App.Janela?.Sobrepor(null));
        var ok = Botao.Cheio("Renomear", () => _ = Gravar());
        campo.Editou += s => ok.IsEnabled = s.Length is > 0 and <= 40;
        var rodape = K.Lin(8, cancelar, ok);
        rodape.HorizontalAlignment = HorizontalAlignment.Right;
        App.Janela?.Sobrepor(Dialogo.Montar("Renomear perfil", K.T("até 40 caracteres", 14, P.Apagado), campo, rodape, 420));
        campo.Dispatcher.BeginInvoke(campo.Focar);
    }

    void Exportar()
    {
        if (Perfil(Cfg, sel) is not { } p) return;
        var d = new Microsoft.Win32.SaveFileDialog { Filter = "Perfil do SetupHub (*.json)|*.json", FileName = p.Nome + ".json", Title = "Exportar perfil" };
        if (d.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(d.FileName, Json.Texto(p, true), new UTF8Encoding(false));
            App.Janela?.Aviso($"{p.Nome} exportado para {d.FileName}.");
        }
        catch (Exception x) { App.Janela?.Aviso("Não foi possível exportar: " + x.Message, true); }
    }

    async Task Importar()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Perfil do SetupHub (*.json)|*.json", Title = "Importar perfil" };
        if (d.ShowDialog() != true || Cfg is not { } c) return;
        Perfil? p;
        try { p = Json.DeTexto<Perfil>(File.ReadAllText(d.FileName)); }
        catch (Exception x) { App.Janela?.Aviso("O arquivo não é um perfil do SetupHub: " + x.Message, true); return; }
        if (p is null || string.IsNullOrWhiteSpace(p.Nome)) { App.Janela?.Aviso("O arquivo não é um perfil do SetupHub.", true); return; }
        p.Pronto = false;
        Migracao.Atualizar(p);
        var nome = p.Nome; int k = 2;
        while (c.Perfis.Any(x => x.Nome.Equals(p.Nome, StringComparison.OrdinalIgnoreCase))) p.Nome = $"{nome} {k++}";
        if (await Gravar(cf => cf.Perfis.Add(p), $"Perfil {p.Nome} importado.")) Escolher(p.Nome);
    }

    async Task Duplicar()
    {
        var r = await App.Lig.Pedir("perfil.duplicar", Ligacao.Args(("nome", sel)));
        if (!r.Ok) { App.Janela?.Aviso(r.Erro ?? "Perfil não duplicado.", true); return; }
        if (Json.Ler<string>(r.Dados) is not string novo) return;
        App.Janela?.Aviso($"{novo} criado como cópia.");
        Escolher(novo);
    }

    void PintarMenu(Perfil p, bool ativo)
    {
        var acoes = new List<(string, Action)> { ("Duplicar", () => _ = Duplicar()), ("Renomear", Renomear), ("Exportar", Exportar) };
        if (Padroes.TemFabrica(p)) acoes.Add(("Restaurar padrão", () => Confirmar("Restaurar padrão", "Os ajustes guardados no perfil são trocados pelos de fábrica.", "Restaurar",
            () => Fazer("perfil.restaurar", Ligacao.Args(("nome", sel)), $"{sel} restaurado aos valores de fábrica."))));
        if (!ativo) acoes.Add(("Excluir", () => Confirmar("Excluir perfil", "Os ajustes guardados no perfil são apagados.", "Excluir", async () =>
        {
            if (await Fazer("perfil.excluir", Ligacao.Args(("nome", sel)), $"{sel} excluído.")) Escolher(null);
        })));
        mais.Definir(acoes);
    }

    static bool AreaExiste(string area) => area switch
    {
        "ventoinhas" => Fx is null || NiveisVentoinhas,
        "processador" or "placaDeVideo" => !Recusado(area + ".ajustes"),
        "luz" => ComLuz,
        "graficos" => Fx is null || Fx.AjustesDeVideo || Fx.RivaTuner,
        "sobreposicao" => Fx is null || Fx.RivaTuner,
        _ => true,
    };

    void Atualizar()
    {
        if (Cfg is not { } c) return;
        if (Perfil(c, sel) is null) sel = Perfil(c, c.PerfilAtivo)?.Nome ?? c.Perfis.FirstOrDefault()?.Nome;
        PintarQuadros(c);
        if (Perfil(c, sel) is not { } p) return;
        vendoGraficos &= GuardaGraficos(p);
        foreach (var x in partesPerfil) x.Visivel(!vendoGraficos);
        foreach (var x in partesGraficos) x.Visivel(vendoGraficos);
        if (vendoGraficos) { tituloGraficos.Text = "Ajustes gráficos do perfil " + p.Nome; PintarGraficos(c, null); return; }
        bool ativo = p.Nome == c.PerfilAtivo;
        cartaoAreas.Titulo = p.Nome;
        aplicar.Visivel(!ativo); reaplicar.Visivel(ativo);
        PintarMenu(p, ativo);
        foreach (var (id, l) in areas)
        {
            l.Linha.Visivel(AreaExiste(id));
            bool on = p.Areas.Contains(id);
            l.Chave.Ligada = on;
            l.Abrir.IsEnabled = on || id != "graficos";
            l.Valor.Text = on ? Descrever(p, id) : "Sem alteração";
            l.Valor.Foreground = on ? P.Secundario : P.Apagado;
            l.Valor.ToolTip = l.Valor.Text;
            l.Conferencia.Visivel(ativo && on && Fx is { } fx && DiferencaPerfil.Area(p, c, id, fx));
        }
        atalho.Definir(p.Atalho);
        PintarProgramas(p);
        semUso.Definir(p.MinutosSemUso);
        var h = (p.Horario ?? "").Split('-', StringSplitOptions.TrimEntries);
        inicio.Definir(h.Length == 2 ? h[0] : ""); fim.Definir(h.Length == 2 ? h[1] : "");
        ultima.Text = Est?.UltimaTroca ?? "Nenhuma desde o início do SetupHub.";
    }

    public override void NovaConfig(Config c) => Atualizar();
    public override void NovasFaixas(Faixas f) => Atualizar();

    public override void Estado(Estado e)
    {
        if (e.UltimaTroca == ultimaVista && e.PerfilAlterado == alteradoVisto) return;
        ultimaVista = e.UltimaTroca; alteradoVisto = e.PerfilAlterado;
        Atualizar();
    }
}
