using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Inicio : Tela
{
    const int LadoIconeJogo = 56;
    static readonly TimeSpan PassoLuz = TimeSpan.FromMilliseconds(250);

    sealed record Leitura(TextBlock Nome, Run Valor, Run Unidade, Barra Barra, FrameworkElement Linha);

    sealed class Peca
    {
        public required Cartao Cartao;
        public required TextBlock Modelo, Nota;
        public required Mostrador Mostrador;
        public required Leitura[] Leituras;
        public required Grafico Traco;
    }

    Pilha raiz = null!;
    Peca cpu = null!, gpu = null!;
    Escolha modo = null!, nivel = null!, planoLuz = null!, planoEnergia = null!;
    Border hostVentoinhas = null!;
    readonly Dictionary<string, (MostradorVentoinha m, Run rpm, Run unidade, TextBlock nota)> fans = new();
    readonly Dictionary<string, FrameworkElement> porTipo = new();
    string ordem = "";
    FitaLed fita = null!;
    TextBlock luzNota = null!, jogoNome = null!, jogoFps = null!, jogoPerfil = null!, jogoTempo = null!, jogosNota = null!, sistemaEstado = null!, sistemaNota = null!;
    StackPanel icones = null!;
    FrameworkElement jogosLista = null!, jogoAberto = null!;
    Image jogoIcone = null!;
    string jogosMostrados = "";
    string? jogoMostrado;
    Run kwh = null!;
    Colunas horas = null!;
    readonly DispatcherTimer animacao = new() { Interval = PassoLuz };
    double tempoLuz;
    long consumoLido = -ConsumoVale, maquinaLida = -ConsumoVale;
    Atualizacao? biosNova;

    protected override FrameworkElement Montar()
    {
        modo = new Escolha();
        modo.Escolheu += m => _ = AcoesProcessador.Aplicar(m);
        cpu = MontarPeca("Processador", "processador", modo, P.Cpu, "cpu.temp", "Consumo", "Uso", "Clock");
        gpu = MontarPeca("Placa de vídeo", "placaDeVideo", null, P.Gpu, "gpu.quente", "Consumo", "Memória", "Clock");
        porTipo["processador"] = cpu.Cartao;
        porTipo["placaDeVideo"] = gpu.Cartao;

        nivel = new Escolha();
        nivel.Escolheu += n => _ = AcoesVentoinhas.Nivel(n);
        hostVentoinhas = new Border { Padding = new Thickness(0, 2, 0, 6) };
        porTipo["ventoinhas"] = new Cartao(Titulo("Ventoinhas", "ventoinhas"), nivel, hostVentoinhas);

        planoLuz = new Escolha();
        planoLuz.Escolheu += p => _ = Fazer("luz.plano", Ligacao.Args(("nome", p)));
        fita = new FitaLed(12);
        luzNota = K.T("", 14, P.Apagado);
        porTipo["luz"] = Quadro("Luz", "luz", planoLuz, luzNota, fita);

        porTipo["jogos"] = MontarJogos();

        planoEnergia = new Escolha(null, Padroes.PlanosEnergia.Select(p => (p.Id, p.Nome)));
        planoEnergia.Escolheu += p => _ = Gravar(c => c.Energia.Plano = p);
        horas = new Colunas(P.Secundario, 3) { Height = 28 };
        var consumo = K.NumUn(out kwh, out var un, 24);
        un.Text = " kWh hoje";
        porTipo["energia"] = Quadro("Energia", "energia", planoEnergia, consumo, horas);

        sistemaEstado = K.T("");
        sistemaNota = K.Nota("", 14);
        porTipo["sistema"] = Quadro("Sistema", "sistema", null, sistemaEstado, sistemaNota);

        raiz = new Pilha(Paleta.Vao);
        animacao.Tick += (_, _) => { tempoLuz += PassoLuz.TotalSeconds; PintarFita(); };
        Ordenar();
        return raiz;
    }

    static Botao Titulo(string texto, string tela) => Botao.Link(texto, () => App.Janela?.Ir(tela));

    static Cartao Quadro(string titulo, string tela, UIElement? direita, FrameworkElement alto, FrameworkElement baixo)
    {
        alto.VerticalAlignment = VerticalAlignment.Top;
        baixo.VerticalAlignment = VerticalAlignment.Bottom;
        baixo.Margin = new Thickness(0, 10, 0, 8);
        return new Cartao(K.Grade("auto *", 8, Titulo(titulo, tela), direita), null, alto, Pilha.Cresce(baixo));
    }

    static Peca MontarPeca(string titulo, string tela, UIElement? direita, Brush cor, string sensor, params string[] leituras)
    {
        var modelo = K.T("", 14, P.Apagado);
        var nota = K.T("", 13, P.Apagado);
        var mostrador = new Mostrador();
        nota.HorizontalAlignment = HorizontalAlignment.Center;
        var medida = K.Col(0, mostrador, nota);
        medida.VerticalAlignment = VerticalAlignment.Center;
        var linhas = leituras.Select(nome =>
        {
            var rotulo = K.T(nome, 15, P.Secundario);
            var valor = K.NumUn(out var v, out var un, 24);
            var barra = new Barra(cor) { Margin = new Thickness(0, 3, 0, 0) };
            return new Leitura(rotulo, v, un, barra, new StackPanel { Children = { K.Grade("* auto", 8, rotulo, valor), barra } });
        }).ToArray();
        var lista = K.Col(8, linhas.Select(l => (UIElement?)l.Linha).ToArray());
        lista.VerticalAlignment = VerticalAlignment.Center;
        var traco = Grafico.Traco(sensor, cor);
        var pe = K.T("últimos 2 min", 13, P.Apagado);
        pe.HorizontalAlignment = HorizontalAlignment.Right;
        var cabeca = K.Grade("auto *", 6, Titulo(titulo, tela), modelo);
        return new Peca
        {
            Cartao = new Cartao(cabeca, direita, K.Grade("auto *", 20, medida, lista), Pilha.Cresce(traco), pe),
            Modelo = modelo, Nota = nota, Mostrador = mostrador, Leituras = linhas, Traco = traco,
        };
    }

    Cartao MontarJogos()
    {
        jogosNota = K.T("", 14, P.Apagado);
        icones = new StackPanel { Orientation = Orientation.Horizontal, Height = 28, Margin = new Thickness(0, 10, 0, 8) };
        DockPanel.SetDock(icones, Dock.Bottom);
        var textos = K.Col(2, K.T("Nenhum jogo aberto"), jogosNota);
        textos.VerticalAlignment = VerticalAlignment.Top;
        jogosLista = new DockPanel { Children = { icones, textos } };

        jogoNome = K.T("", 20, P.Texto, FontWeights.SemiBold);
        jogoFps = K.T("", 14, P.Secundario);
        jogoPerfil = K.T("", 14, P.Secundario);
        jogoTempo = K.T("", 14, P.Apagado);
        jogoIcone = new Image { Width = LadoIconeJogo, Height = LadoIconeJogo };
        var dados = K.Col(0, jogoNome, K.Grade("* auto", 8, jogoPerfil, jogoFps), jogoTempo);
        dados.VerticalAlignment = VerticalAlignment.Center;
        jogoAberto = K.Grade("auto *", 14, jogoIcone, dados);
        jogoAberto.VerticalAlignment = VerticalAlignment.Center;
        jogoAberto.Visibility = Visibility.Hidden;
        return new Cartao(Titulo("Jogos", "jogos"), null, Pilha.Cresce(new Grid { Children = { jogosLista, jogoAberto } }));
    }

    void PintarJogoAberto(Estado e)
    {
        jogosLista.Visibility = e.Jogo is null ? Visibility.Visible : Visibility.Hidden;
        jogoAberto.Visibility = e.Jogo is null ? Visibility.Hidden : Visibility.Visible;
        var exe = Cfg?.Jogos.Lista.FirstOrDefault(j => j.Nome == e.Jogo)?.Executavel;
        if (exe != jogoMostrado)
        {
            jogoMostrado = exe;
            jogoIcone.Source = null;
            if (exe is not null) _ = AdicionarJogo.PorIcone(jogoIcone, exe, 2 * LadoIconeJogo);
        }
        if (e.Jogo is not { } nome) return;
        jogoNome.Text = nome;
        jogoFps.Text = e.Fps is double fps ? $"{fps:0} FPS" : "";
        jogoPerfil.Text = e.Perfil;
        jogoTempo.Text = e.JogoDesde is long desde ? "há " + Formato.Duracao(TimeSpan.FromMilliseconds(Math.Max(0, e.Hora - desde))) : "";
    }

    internal static bool Existe(string tipo) => tipo != "luz" || ComLuz;

    static int Faixa(string tipo) => tipo switch { "processador" or "placaDeVideo" => 0, "ventoinhas" => 1, _ => 2 };

    void Ordenar()
    {
        var tipos = (Cfg?.Aparencia.Inicio ?? Padroes.QuadrosInicio()).Where(q => q.Visivel && Existe(q.Tipo) && porTipo.ContainsKey(q.Tipo)).Select(q => q.Tipo).ToList();
        var nova = string.Join(",", tipos);
        if (nova == ordem && raiz.Children.Count > 0) return;
        ordem = nova;
        foreach (var l in raiz.Children.OfType<Lado>()) l.Children.Clear();
        raiz.Children.Clear();
        foreach (var faixa in tipos.GroupBy(Faixa))
        {
            var l = new Lado(Paleta.Vao, faixa.Select(t => (UIElement?)porTipo[t]).ToArray());
            raiz.Children.Add(faixa.Key == 0 ? Pilha.Cresce(l) : l);
        }
    }

    void MontarVentoinhas(List<(string id, string nome)> lista)
    {
        if (lista.Select(v => v.id).SequenceEqual(fans.Keys)) return;
        fans.Clear();
        bool muitas = lista.Count > 5, cheia = lista.Count > 4;
        var itens = new List<UIElement?>();
        foreach (var (id, nome) in lista)
        {
            var m = new MostradorVentoinha(muitas ? 52 : cheia ? 62 : 74);
            var t = K.NumUn(out var rpm, out var unidade, muitas ? 20 : cheia ? 22 : 24);
            var nota = K.T("", 13, P.Apagado);
            var textos = K.Col(0, K.T(nome, 15, P.Secundario), t, nota);
            textos.VerticalAlignment = VerticalAlignment.Center;
            fans[id] = (m, rpm, unidade, nota);
            itens.Add(K.Grade("auto *", 12, m, textos));
        }
        hostVentoinhas.Child = new Lado(12, muitas ? (lista.Count + 1) / 2 : 0, itens.ToArray());
    }

    public override void NovaConfig(Config c)
    {
        Ordenar();
        modo.Selecionar(AcoesProcessador.Ativo());
        nivel.Opcoes(AcoesVentoinhas.Niveis.Select(n => (n.Id, n.Nome, (string?)AcoesVentoinhas.Repouso(c, n.Id))));
        nivel.Selecionar(c.Ventoinhas.Nivel);
        planoLuz.Opcoes(c.Luz.Planos.Select(p => (p.Nome, p.Nome)));
        planoLuz.Selecionar(c.Luz.Ligada ? c.Luz.Plano : "Desligada");
        PintarFita();
        planoEnergia.Selecionar(c.Energia.Plano ?? Est?.PlanoEnergia);
        PintarJogos(c);
    }

    public override void NovasFaixas(Faixas f)
    {
        Ordenar();
        modo.Visivel(AcoesProcessador.TemEscolha(f));
        modo.Opcoes(AcoesProcessador.Modos.Where(m => AcoesProcessador.Limite(m.Id, f) is not null).Select(m => (m.Id, m.Nome, (string?)$"{m.Efeito}, {AcoesProcessador.Limite(m.Id, f):0} W")));
        modo.Selecionar(AcoesProcessador.Ativo());
        nivel.Visivel(NiveisVentoinhas);
    }

    void PintarFita()
    {
        if (Cfg is not { } c || !ComLuz) return;
        var ef = c.Luz.Ligada ? PreviaLuz.DoPlano(c, c.Luz.Plano) ?? c.Luz.Saidas.FirstOrDefault()?.Efeito : null;
        ef ??= new EfeitoLuz { Tipo = "desligado" };
        luzNota.Text = ef.Tipo == "desligado" ? "apagada" : $"brilho {EditorLuz.Nivel(ef.Brilho)} de 5";
        fita.Mostrar(PreviaLuz.Cores(ef, 24, tempoLuz, Est), ef.Tipo == "desligado" ? 1 : 0.35 + ef.Brilho / 100.0 * 0.65);
    }

    void PintarJogos(Config c)
    {
        const int Cabem = 6;
        var perfil = c.Jogos.Perfil is { Length: > 0 } p ? $", perfil {p}" : "";
        jogosNota.Text = c.Jogos.Lista.Count switch { 0 => "lista vazia", 1 => "1 na lista" + perfil, var n => $"{n} na lista{perfil}" };
        var mostrar = c.Jogos.Lista.OrderBy(j => j.Nome).Take(Cabem).Select(j => j.Executavel).ToList();
        var chave = string.Join("|", mostrar);
        if (chave == jogosMostrados) return;
        jogosMostrados = chave;
        icones.Children.Clear();
        foreach (var exe in mostrar)
        {
            var i = new Image { Width = 28, Height = 28, Margin = new Thickness(0, 0, 8, 0) };
            _ = AdicionarJogo.PorIcone(i, exe);
            icones.Children.Add(i);
        }
    }

    public override void Mostrada()
    {
        base.Mostrada();
        if (ComLuz) animacao.Start();
    }

    public override void Escondida() => animacao.Stop();

    // Consumo do dia e procura de BIOS mudam devagar: uma leitura por minuto, só com a tela à vista.
    async Task LerDevagar()
    {
        long agora = Environment.TickCount64;
        if (agora - consumoLido < ConsumoVale) return;
        consumoLido = agora;
        if (await ConsumoDoDia() is { } v)
        {
            kwh.Text = K.N(v[24], 2);
            double max = Math.Max(1, v.Take(24).Max());
            horas.Mostrar(v.Take(24).Select(x => x / max).ToArray());
        }
        if (agora - maquinaLida < 10 * ConsumoVale) return;
        maquinaLida = agora;
        biosNova = Json.Ler<EstadoMaquina>((await App.Lig.Pedir("maquina", null, 5000)).Dados)?.Atualizacoes.FirstOrDefault(a => a.Tipo == "bios" && a.Nova);
        if (Est is { } e) PintarSistema(e);
    }

    void PintarSistema(Estado e)
    {
        var avisos = e.Alertas.Select(a => a.Texto).Concat(e.Avisos).ToList();
        if (e.AvisoConfig is { } a) avisos.Insert(0, a);
        sistemaEstado.Text = avisos.Count switch { 0 when biosNova is not null => "BIOS nova", 0 => "Nenhum alerta", 1 => "1 alerta", var n => $"{n} alertas" };
        sistemaEstado.Foreground = avisos.Count > 0 || biosNova is not null ? P.Morno : P.Texto;
        sistemaNota.Text = avisos.Count > 0 ? avisos[0] : biosNova is { } b ? $"{b.Versao}, de {b.Data}" : "temperaturas e ventoinhas";
    }

    static void Escrever(Leitura l, double? v, string unidade, double? fracao, Brush? cor = null, int casas = 0)
    {
        l.Valor.Text = K.N(v, casas);
        l.Unidade.Text = " " + unidade;
        l.Barra.Visibility = fracao is null ? Visibility.Hidden : Visibility.Visible;
        l.Barra.Valor(fracao, cor);
    }

    public override void Estado(Estado e)
    {
        var c = e.Cpu;
        cpu.Modelo.Text = NomeCurto(c.Nome);
        cpu.Mostrador.Valor(c.TempMaisQuente, LimiteTemperaturaCpu, CorCpu(c.TempMaisQuente));
        Escrever(cpu.Leituras[0], c.Consumo, De("W", ConsumoMaximoCpu), Proporcao(c.Consumo, ConsumoMaximoCpu));
        Escrever(cpu.Leituras[1], c.Uso, "%", Proporcao(c.Uso, 100));
        Escrever(cpu.Leituras[2], c.ClockMax / 1000, De("GHz", ClockMaximoCpu / 1000, 2), Proporcao(c.ClockMax, ClockMaximoCpu), null, 2);
        cpu.Traco.Atualizar();

        var g = e.Gpu;
        var (temp, limite, noNucleo) = g.ComLimite(Fx);
        gpu.Modelo.Text = NomeCurto(g.Nome);
        gpu.Nota.Text = noNucleo ? "núcleo" : "ponto mais quente";
        gpu.Mostrador.Valor(temp, limite, CorGpu(g.TempMaisQuente));
        var watts = g.ConsumoTotal ?? g.Consumo;
        gpu.Leituras[0].Linha.Visivel(!SemLeitura(watts));
        Escrever(gpu.Leituras[0], watts, De("W", ConsumoMaximoGpu), Proporcao(watts, ConsumoMaximoGpu));
        Escrever(gpu.Leituras[1], g.VramUsada, De("GB", VramTotalGpu(g)), Proporcao(g.VramUsada, VramTotalGpu(g)), null, 1);
        Escrever(gpu.Leituras[2], g.Clock, De("MHz", g.ClockMaiorMedido), Proporcao(g.Clock, g.ClockMaiorMedido));
        gpu.Traco.Atualizar();

        var ligadas = e.Ventoinhas.Where(v => v.Conectada).ToList();
        if (ligadas.Count == 0) ligadas = e.Ventoinhas;
        var lista = ligadas.Select(v => (v.Id, NomeVentoinha(v.Id))).ToList();
        if (g.FanRpm is not null) lista.Add(("gpu", "Placa de vídeo"));
        MontarVentoinhas(lista);
        foreach (var (id, f) in fans)
        {
            var v = ligadas.FirstOrDefault(x => x.Id == id);
            double? rpm = v is null ? g.FanRpm : v.Rpm, pct = v is null ? g.FanPorcentagem : v.Porcentagem;
            f.m.Valor(rpm, pct);
            f.rpm.Text = rpm is < 60 ? "parada" : K.N(rpm);
            f.rpm.Foreground = v?.Defeito == true ? P.Quente : P.Texto;
            f.unidade.Text = rpm is < 60 ? "" : " rpm";
            f.nota.Text = string.Join(", ", new[] { pct is double q ? $"{q:0}%" : "", LocalVentoinha(id).Split(", ")[^1].ToLower(K.Br) }.Where(t => t.Length > 0));
        }

        PintarJogoAberto(e);
        if (Cfg?.Energia.Plano is null) planoEnergia.Selecionar(e.PlanoEnergia);
        PintarSistema(e);
        _ = LerDevagar();
    }
}
