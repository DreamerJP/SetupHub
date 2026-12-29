using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Ventoinhas : Tela
{
    const int PararPadrao = 40;

    sealed record Item(Botao Botao, Caixa Marca, MostradorVentoinha Mostrador, TextBlock Nome, TextBlock Local, Run Rpm, Run Unidade, TextBlock Controle);

    readonly Dictionary<string, Item> itens = new();
    readonly HashSet<string> sel = new();
    StackPanel lista = null!;
    Escolha nivel = null!, fonte = null!, local = null!;
    TextBlock todas = null!, semControle = null!, nota = null!;
    Cartao ajuste = null!;
    Segmentado modo = null!;
    Pilha corpo = null!, corpoCurva = null!;
    Linha linhaFixa = null!, linhaBios = null!, linhaParar = null!, linhaLocal = null!, linhaCalibrar = null!;
    Deslizante fixa = null!;
    EditorCurva curva = null!;
    CampoNum suavizacao = null!, histerese = null!, pararAbaixo = null!;
    Chave parar = null!;
    Botao calibrar = null!;
    Grafico grafico = null!;
    StackPanel legenda = null!;
    List<string> naLegenda = new();
    EstadoMaquina? maquina;
    long maquinaEm;

    public override string Subtitulo
    {
        get
        {
            int n = Est?.Ventoinhas.Count(v => v.Conectada) ?? 0, livres = (Fx?.Placa.Ventoinhas.Count ?? n) - n;
            return $"{n} {(n == 1 ? "ligada" : "ligadas")}" + (livres > 0 ? $", {livres} {(livres == 1 ? "saída livre" : "saídas livres")} na placa-mãe" : "");
        }
    }

    protected override FrameworkElement Montar()
    {
        lista = new StackPanel();
        nivel = new Escolha();
        nivel.Escolheu += n => _ = AcoesVentoinhas.Nivel(n);
        todas = K.T("Todas", 15, P.Secundario);
        semControle = K.Nota("", 14);
        legenda = new StackPanel { Orientation = Orientation.Horizontal };
        grafico = new Grafico(0, 1000, "");
        ajuste = MontarAjuste();
        var esquerda = new Pilha(Paleta.Vao, new Cartao("Ventoinhas", K.Lin(10, todas, nivel), lista, semControle), Pilha.Cresce(new Cartao("Rotação", legenda, Pilha.Cresce(grafico))));
        return new Pilha(Paleta.Vao, Pilha.Cresce(new Lado(Paleta.Vao, esquerda, ajuste)));
    }

    Cartao MontarAjuste()
    {
        modo = new Segmentado(new[] { ("curva", "Curva"), ("fixo", "Fixa"), ("bios", "BIOS") });
        modo.Escolheu += m => _ = m switch
        {
            "fixo" => AcoesVentoinhas.Fixar(sel, (int)fixa.Valor),
            "bios" => AcoesVentoinhas.Bios(sel),
            _ => AcoesVentoinhas.Curva(sel, _ => { }),
        };
        fixa = new Deslizante(0, 100, 5, v => v < 1 ? "paradas" : $"{v:0}%");
        fixa.Mudou += v => _ = AcoesVentoinhas.Fixar(sel, (int)v);
        linhaFixa = new Linha("Força", null, fixa);
        linhaBios = new Linha("Controle da placa-mãe", null, K.T("curva definida na BIOS", 15, P.Secundario));

        fonte = new Escolha(P.Longo);
        fonte.Escolheu += id => { var fs = AcoesVentoinhas.Fontes.First(f => f.Id == id).Fontes; _ = AcoesVentoinhas.Curva(sel, s => { s.Fontes = fs.ToList(); s.Combinar = "maior"; }); };
        curva = new EditorCurva(P.Texto);
        curva.Mudou += pontos => _ = AcoesVentoinhas.Curva(sel, s => s.Curva = pontos.Select(p => new Ponto(p.T, p.P)).ToList());
        var areaCurva = new Border { BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 10, 0, 0), Child = curva.Raiz };
        suavizacao = new CampoNum("s") { AceitaVazio = false };
        suavizacao.Confirmou += v => _ = AcoesVentoinhas.Curva(sel, s => s.Suavizacao = v ?? 0);
        histerese = new CampoNum("°C") { AceitaVazio = false };
        histerese.Confirmou += v => _ = AcoesVentoinhas.Curva(sel, s => s.Histerese = v ?? 0);
        pararAbaixo = new CampoNum("°C") { AceitaVazio = false };
        pararAbaixo.Confirmou += v => _ = AcoesVentoinhas.Curva(sel, s => s.PararAbaixo = (int)(v ?? PararPadrao));
        parar = new Chave();
        parar.Mudou += on => _ = AcoesVentoinhas.Curva(sel, s => s.PararAbaixo = on ? PararPadrao : null);
        linhaParar = new Linha("Parar em repouso", "abaixo da temperatura definida", K.Lin(12, pararAbaixo, parar));
        corpoCurva = new Pilha(0, new Linha("Temperatura de referência", null, fonte), Pilha.Cresce(areaCurva),
            new Linha("Suavização", "tempo até reduzir a rotação", suavizacao), new Linha("Histerese", "queda antes de reduzir", histerese), linhaParar);

        local = new Escolha(P.Medio) { SemValor = "locais diferentes" };
        local.Escolheu += id => _ = Gravar(c =>
        {
            foreach (var s in sel) if (id.Length > 0) c.Aparencia.LocalVentoinhas[s] = id; else c.Aparencia.LocalVentoinhas.Remove(s);
        });
        local.Opcoes(Padroes.LocaisVentoinha.Select(l => (l.Id, l.Nome)).Append(("", "Não informado")));
        linhaLocal = new Linha("Local no gabinete", null, local);
        calibrar = Botao.Contorno("Calibrar", () => _ = Est?.Tarefa is { Rodando: true } ? Fazer("tarefa.cancelar", null, "Cancelamento solicitado.") : AcoesVentoinhas.Calibrar(sel), P.L(110));
        linhaCalibrar = new Linha("Calibração", "", calibrar);
        nota = K.Nota("");
        corpo = new Pilha(0, linhaFixa, linhaBios, Pilha.Cresce(corpoCurva), linhaLocal, linhaCalibrar, nota);
        return new Cartao("Ajuste", modo, Pilha.Cresce(corpo));
    }

    void MontarLista()
    {
        var mostrar = VentoinhasLigadas();
        if (mostrar.SequenceEqual(itens.Keys)) return;
        if (itens.Count == 0) foreach (var id in mostrar.Where(x => !Padroes.NuncaPara(x))) sel.Add(id);
        sel.IntersectWith(mostrar);
        if (sel.Count == 0 && mostrar.Count > 0) sel.Add(mostrar[0]);
        itens.Clear(); lista.Children.Clear();
        foreach (var id in mostrar)
        {
            var marca = new Caixa();
            var alternar = new Botao { Child = marca, Padding = new Thickness(6), Margin = new Thickness(-6, 0, -6, 0), Sobre = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
            alternar.Clique += () => Alternar(id);
            var m = new MostradorVentoinha(42);
            var nome = K.T(NomeVentoinha(id), 15, P.Texto, FontWeights.Medium);
            var onde = K.T("", 13, P.Apagado);
            var rpm = K.NumUn(out var valor, out var unidade, 22);
            var controle = K.T("", 13, P.Apagado);
            rpm.HorizontalAlignment = controle.HorizontalAlignment = HorizontalAlignment.Right;
            var b = new Botao
            {
                MinHeight = P.E(60), CornerRadius = new CornerRadius(0), BorderBrush = P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(-16, 0, -16, 0), Padding = new Thickness(16, 6, 16, 6),
                Child = K.Grade("auto auto * auto", 14, alternar, m, Meio(nome, onde), Meio(rpm, controle)),
            };
            b.Clique += () => { if (Keyboard.Modifiers == ModifierKeys.Control) Alternar(id); else { sel.Clear(); sel.Add(id); Pintar(); } };
            itens[id] = new Item(b, marca, m, nome, onde, valor, unidade, controle);
            lista.Children.Add(b);
        }
        Pintar();
    }

    static StackPanel Meio(params UIElement[] linhas)
    {
        var s = K.Col(0, linhas);
        s.VerticalAlignment = VerticalAlignment.Center;
        return s;
    }

    void Alternar(string id)
    {
        if (!sel.Remove(id)) sel.Add(id);
        else if (sel.Count == 0) sel.Add(id);
        Pintar();
    }

    void Pintar()
    {
        if (Cfg is not { } c) return;
        bool controla = ControlaVentoinhas;
        foreach (var (id, i) in itens)
        {
            i.Marca.Marcada = sel.Contains(id);
            i.Botao.IsHitTestVisible = controla;
            ((UIElement)i.Marca.Parent).Visivel(controla);
            i.Nome.Text = NomeVentoinha(id);
            i.Local.Text = string.Join(", ", new[] { Fx?.Placa.Ventoinhas.FirstOrDefault(v => v.Id == id)?.Conector, LocalVentoinha(id) }.Where(t => !string.IsNullOrEmpty(t)));
        }
        nivel.Opcoes(AcoesVentoinhas.Niveis.Select(n => (n.Id, n.Nome, (string?)AcoesVentoinhas.Repouso(c, n.Id))));
        nivel.Selecionar(c.Ventoinhas.Nivel);
        nivel.Visivel(NiveisVentoinhas); todas.Visivel(NiveisVentoinhas);
        ajuste.Visivel(controla);
        semControle.Text = controla ? "" : Campo("ventoinhas.placa")?.Motivo is { } motivo ? $"Só leitura: {motivo}." : "Aguardando a leitura das ventoinhas.";
        semControle.Visivel(!controla);

        var saidas = c.Ventoinhas.Saidas.Where(s => sel.Contains(s.Id)).ToList();
        if (!controla || saidas.Count == 0) return;
        ajuste.Titulo = saidas.Count == itens.Count && saidas.Count > 1 ? "Todas as ventoinhas" : string.Join(", ", saidas.Select(s => NomeVentoinha(s.Id)));
        var primeira = saidas[0];
        T? Comum<T>(Func<SaidaVentoinha, T> de) where T : struct => saidas.Select(de).Distinct().Count() == 1 ? de(primeira) : null;
        var modoComum = saidas.Select(s => s.Modo).Distinct().Count() == 1 ? primeira.Modo : null;
        modo.Selecionar(modoComum);
        linhaFixa.Visivel(modoComum == "fixo");
        linhaBios.Visivel(modoComum == "bios");
        corpoCurva.Visivel(modoComum == "curva");

        var nuncaParam = saidas.Where(s => Padroes.NuncaPara(s.Id)).ToList();
        int minimo = nuncaParam.Select(s => Padroes.Minimo(s.Id, maquina?.Calibracao.GetValueOrDefault(s.Id))).DefaultIfEmpty(0).Max();
        fixa.Faixa(minimo, 100, 5);
        fixa.Valor = primeira.Fixo;
        if (Comum(s => s.Fixo) is null) fixa.Texto = "vários";
        linhaFixa.Sub = nuncaParam.Count > 0 ? $"mínimo de {minimo}% por incluir {string.Join(" e ", nuncaParam.Select(s => NomeVentoinha(s.Id)))}" : null;

        var fontes = saidas.Select(AcoesVentoinhas.FonteId).Distinct().ToList();
        fonte.Opcoes(AcoesVentoinhas.FontesDaPlaca(Fx?.Placa.Temperaturas, fontes));
        fonte.Selecionar(fontes.Count == 1 ? fontes[0] : null);
        bool mesmaCurva = saidas.All(s => Json.Texto(s.Curva) == Json.Texto(primeira.Curva));
        curva.Mostrar(mesmaCurva ? primeira.Curva : null, Temperatura(primeira, Est), true);
        suavizacao.Definir(Comum(s => s.Suavizacao));
        histerese.Definir(Comum(s => s.Histerese));
        parar.Ligada = saidas.All(s => s.PararAbaixo is not null);
        pararAbaixo.Visivel(parar.Ligada);
        pararAbaixo.Definir(Comum(s => s.PararAbaixo ?? 0));
        linhaParar.Visivel(nuncaParam.Count == 0);
        nota.Text = modoComum is null ? "Modos diferentes na seleção. A escolha de um modo vale para todas." : !mesmaCurva && modoComum == "curva" ? "Curvas diferentes na seleção." : "";
        nota.Visivel(nota.Text.Length > 0);
        var locais = saidas.Select(s => c.Aparencia.LocalVentoinhas.GetValueOrDefault(s.Id, "")).Distinct().ToList();
        local.Selecionar(locais.Count == 1 ? locais[0] : null);
        PintarCalibracao(Est?.Tarefa);
    }

    void PintarCalibracao(Tarefa? t)
    {
        bool rodando = t is { Rodando: true } && t.Nome.Contains("Calibra");
        calibrar.Texto = rodando ? "Cancelar" : "Calibrar";
        calibrar.IsEnabled = rodando || t is not { Rodando: true };
        if (rodando) { linhaCalibrar.Sub = $"{t!.Progresso * 100:0}%. {t.Etapa}"; return; }
        var feitas = sel.Select(id => maquina?.Calibracao.GetValueOrDefault(id)).OfType<Calibracao>().ToList();
        var data = feitas.Select(x => x.Data).DefaultIfEmpty(0).Max() is > 0 and var d ? $"feita em {DateTimeOffset.FromUnixTimeMilliseconds(d).ToLocalTime():dd/MM/yyyy}" : "";
        linhaCalibrar.Sub = feitas.Count == 0 ? "não realizada"
            : sel.Count == 1 ? $"começa em {feitas[0].Inicio}%, máximo de {K.N(feitas[0].RpmMax)} rpm" + (data.Length > 0 ? ", " + data : "")
            : data.Length > 0 ? data : "sem data registrada";
    }

    static double? Temperatura(SaidaVentoinha s, Estado? e) => e is null ? null : s.Fontes.Select(f => f switch
    {
        "cpu" => e.Cpu.TempMaisQuente, "gpu" or "gpu.quente" => e.Gpu.TempMaisQuente, "sistema" => e.Placa.Sistema, "vrm" => e.Placa.Vrm, "chipset" => e.Placa.Chipset, "ssd" => e.Discos.Max(d => d.Temp), _ => null,
    }).Max();

    void MontarLegenda(Estado e)
    {
        var ids = e.Ventoinhas.Where(v => v.Conectada).Select(v => v.Id).ToList();
        if (ids.SequenceEqual(naLegenda)) return;
        naLegenda = ids;
        var cores = new[] { P.Texto, P.Cpu, Paleta.Cor(P.Claro ? "#2F8F63" : "#58B98B"), Paleta.Cor(P.Claro ? "#A8611C" : "#D99A5B"), P.Gpu, P.Apagado, Paleta.Cor(P.Claro ? "#B03A6A" : "#E07AA5"), P.Morno };
        grafico.Series(ids.Select((id, i) => ("fan." + id, (Brush)cores[i % cores.Length])));
        legenda.Children.Clear();
        for (int i = 0; i < ids.Count; i++)
        {
            var amostra = new Border { Width = 14, Height = 3, CornerRadius = new CornerRadius(1.5), Background = cores[i % cores.Length], VerticalAlignment = VerticalAlignment.Center };
            var item = K.Lin(6, amostra, K.T(NomeVentoinha(ids[i]), 13, P.Secundario));
            item.Margin = new Thickness(i == 0 ? 0 : 14, 0, 0, 0);
            legenda.Children.Add(item);
        }
    }

    public override void NovaConfig(Config c) => Pintar();
    public override void NovasFaixas(Faixas f) => Pintar();

    public override void Estado(Estado e)
    {
        MontarLista();
        MontarLegenda(e);
        foreach (var (id, i) in itens)
        {
            if (e.Ventoinhas.FirstOrDefault(x => x.Id == id) is not { } v) continue;
            i.Mostrador.Valor(v.Rpm, v.Porcentagem);
            i.Rpm.Text = v.Rpm is < 60 ? "parada" : K.N(v.Rpm);
            i.Rpm.Foreground = v.Defeito ? P.Quente : P.Texto;
            i.Unidade.Text = v.Rpm is < 60 ? "" : " rpm";
            var s = Cfg?.Ventoinhas.Saidas.FirstOrDefault(x => x.Id == id);
            i.Controle.Text = (v.Porcentagem is double p ? $"{p:0}%, " : "") + (v.Defeito ? "sem girar" : v.Modo == "calibrando" ? "calibrando" : s is null ? "BIOS" : AcoesVentoinhas.Controle(s));
        }
        grafico.Atualizar(e.Ventoinhas.Where(v => v.Conectada).Max(v => (double?)(v.RpmMax ?? (v.Rpm ?? 0) * 1.25)) ?? 1000);
        if (Cfg?.Ventoinhas.Saidas.FirstOrDefault(s => sel.Contains(s.Id)) is { } primeira) curva.Agora = Temperatura(primeira, e);
        PintarCalibracao(e.Tarefa);
        _ = LerCalibracao();
    }

    async Task LerCalibracao()
    {
        if (!ControlaVentoinhas || maquina is not null && Environment.TickCount64 - maquinaEm < 30_000) return;
        maquinaEm = Environment.TickCount64;
        bool primeira = maquina is null;
        maquina = Json.Ler<EstadoMaquina>((await App.Lig.Pedir("maquina", null, 5000)).Dados) ?? maquina;
        if (primeira) Pintar();
    }
}
