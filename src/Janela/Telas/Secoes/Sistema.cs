using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Sistema : Tela
{
    InfoSistema? info;
    List<OpcaoBios> opcoes = new();
    List<Atualizacao> atualizacoes = new();
    long biosBuscadaEm;
    string? falhaBios;
    readonly Dictionary<string, (Linha linha, TextBlock valor)> dados = new();
    TextBlock instalada = null!, maisNova = null!, semConflito = null!, lidas = null!, rotuloDiferentes = null!, vazio = null!;
    Linha linhaNova = null!, linhaConflitos = null!;
    Pilha conflitos = null!;
    StackPanel botoesBios = null!;
    Botao procurar = null!, lerBios = null!;
    Cartao cartaoOpcoes = null!;
    CampoTexto busca = null!;
    Chave soDiferentes = null!;
    Tabela tabela = null!;
    readonly Monitores monitores = new();
    Pilha blocosMonitor = null!;

    static bool LeBios => Vale("sistema.bios");
    public override string Subtitulo => Fx?.Placa.Nome ?? "";

    protected override FrameworkElement Montar()
    {
        blocosMonitor = monitores.Blocos();
        cartaoOpcoes = MontarOpcoes();
        return new Pilha(Paleta.Vao, new Lado(Paleta.Vao, MontarComputador(), MontarBios()), blocosMonitor, Pilha.Cresce(cartaoOpcoes));
    }

    Cartao MontarComputador()
    {
        var cartao = new Cartao("Este computador", null);
        foreach (var nome in new[] { "Placa-mãe", "Processador", "Placa de vídeo", "Memória", "Velocidade da memória", "Latência da memória", "Windows" })
        {
            var valor = K.T("");
            var linha = new Linha(nome, null, valor, 40);
            dados[nome] = (linha, valor);
            cartao.Com(linha);
        }
        return cartao;
    }

    void PintarComputador()
    {
        void Definir(string nome, string? valor)
        {
            var (linha, texto) = dados[nome];
            texto.Text = texto.Text == valor ? texto.Text : valor ?? "";
            linha.Visivel(!string.IsNullOrEmpty(valor));
        }
        var velocidade = PerfilMemoria.Atual(info ?? new()) is int mts ? mts.ToString("N0", K.Br) + " MT/s" : "";
        if (velocidade.Length > 0 && PerfilMemoria.Escolhido(info!) is { } p)
            velocidade += PerfilMemoria.Valendo(info!) ? $", perfil {p.nome}" : $", perfil {p.nome} de {p.mts.ToString("N0", K.Br)} inativo";
        Definir("Placa-mãe", Fx?.Placa.Nome);
        Definir("Processador", Est?.Cpu.Nome is { Length: > 0 } cpu ? NomeCurto(cpu) : info is { Processador.Length: > 0 } ? NomeCurto(info.Processador) : null);
        Definir("Placa de vídeo", Fx?.Gpu is { } g ? $"{NomeCurto(g.Nome)}, {Math.Round(g.VramMb / 1024.0):0} GB" : null);
        Definir("Memória", info?.MemoriaModulos);
        Definir("Velocidade da memória", velocidade);
        dados["Velocidade da memória"].valor.Foreground = velocidade.EndsWith("inativo") ? P.Morno : P.Texto;
        Definir("Latência da memória", string.Join(", ", info?.MemoriaTempos ?? new()));
        Definir("Windows", info?.Windows);
    }

    Cartao MontarBios()
    {
        instalada = K.T("–"); maisNova = K.T("–");
        semConflito = K.T("nenhum");
        conflitos = new Pilha(6) { Margin = new Thickness(0, 0, 0, 8) };
        procurar = Botao.Contorno("Procurar agora", () => _ = Procurar(true));
        botoesBios = K.Lin(8, Botao.Contorno("Página de downloads", AbrirPagina), procurar);
        botoesBios.HorizontalAlignment = HorizontalAlignment.Right;
        botoesBios.Margin = new Thickness(0, 10, 0, 6);
        return new Cartao("BIOS", null, new Linha("Instalada", null, instalada, 40), linhaNova = new Linha("Mais nova", null, maisNova, 40),
            linhaConflitos = new Linha("Conflitos com o SetupHub", null, semConflito, 40), conflitos, botoesBios);
    }

    void PintarBios()
    {
        instalada.Text = info is { Bios.Length: > 0 } ? info.Bios + (info.BiosData.Length > 0 ? ", de " + info.BiosData : "") : "–";
        var nova = atualizacoes.FirstOrDefault(a => a.Tipo == "BIOS");
        maisNova.Text = nova is null ? falhaBios is null ? "–" : "busca não concluída" : nova.Nova ? $"{nova.Versao}, de {nova.Data}" : "nenhuma";
        maisNova.Foreground = nova is { Nova: true } || nova is null && falhaBios is not null ? P.Morno : P.Texto;
        maisNova.ToolTip = nova is null ? falhaBios : null;
        bool comPagina = App.Agente.PaginaAtualizacoes is not null;
        linhaNova.Visivel(comPagina);
        botoesBios.Visivel(comPagina);

        bool lida = info is { OpcoesBios.Count: > 0 };
        var avisos = lida ? BiosAvisos.Lista(info!.OpcoesBios, Fx?.Pecas ?? new()) : new();
        linhaConflitos.Visivel(lida);
        linhaConflitos.Sub = avisos.Count > 0 ? "alteração feita na própria BIOS" : null;
        semConflito.Text = avisos.Count == 0 ? "nenhum" : avisos.Count.ToString();
        semConflito.Foreground = avisos.Count == 0 ? P.Texto : P.Morno;
        conflitos.Visivel(avisos.Count > 0);
        conflitos.Children.Clear();
        foreach (var a in avisos) conflitos.Children.Add(K.Nota(a, 14, P.Secundario));
    }

    async Task Procurar(bool pedido)
    {
        if (!procurar.IsEnabled) return;
        procurar.IsEnabled = false;
        procurar.Texto = "Procurando…";
        try
        {
            var (resultado, erro) = await App.Agente.BuscarAtualizacoes();
            falhaBios = erro;
            if (pedido) App.Janela?.Aviso(resultado ?? "Busca de BIOS não concluída: " + erro, erro is not null);
            await Ler();
        }
        catch (Exception x)
        {
            RegistroJanela.Erro("Tela Sistema: busca de BIOS", x);
            if (pedido) App.Janela?.Aviso("Busca de BIOS não concluída: " + x.Message, true);
        }
        finally { procurar.IsEnabled = true; procurar.Texto = "Procurar agora"; }
    }

    static void AbrirPagina()
    {
        if (App.Agente.PaginaAtualizacoes is not { } url) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception x) { App.Janela?.Aviso("Não foi possível abrir o navegador: " + x.Message, true); }
    }

    Cartao MontarOpcoes()
    {
        lidas = K.T("", 13, P.Apagado);
        lerBios = Botao.Contorno("Ler novamente", () => _ = LerBios());
        busca = new CampoTexto(double.NaN, "Procurar opção") { HorizontalAlignment = HorizontalAlignment.Stretch };
        busca.Editou += _ => PintarOpcoes();
        rotuloDiferentes = K.T("Só as diferentes do padrão");
        soDiferentes = new Chave { Ligada = true };
        soDiferentes.Mudou += _ => PintarOpcoes();
        var filtros = K.Grade("* auto auto", 12, busca, rotuloDiferentes, soDiferentes);
        var titulos = Tabela.Colunas(K.T("Opção", 13, P.Apagado), K.T("Padrão", 13, P.Apagado), K.T("Atual", 13, P.Apagado));
        titulos.Margin = new Thickness(0, 10, 24, 6);
        tabela = Pilha.Lista(new Tabela(), P.E(34) * 5);
        vazio = K.Nota("", 15);
        return new Cartao("Opções da BIOS", K.Lin(12, lidas, lerBios), filtros, titulos, tabela, vazio);
    }

    async Task LerBios()
    {
        lerBios.IsEnabled = false;
        lerBios.Texto = "Lendo…";
        App.Janela?.Aviso("Leitura da BIOS em andamento, até 1 minuto.");
        try
        {
            var r = await App.Lig.Pedir("bios.ler", null, 150000);
            if (!r.Ok) { App.Janela?.Aviso(r.Erro ?? "Leitura da BIOS não concluída.", true); return; }
            info = Json.Ler<InfoSistema>(r.Dados) ?? info;
            App.Janela?.Aviso($"BIOS lida: {info?.OpcoesBios.Count ?? 0} opções.");
            Pintar();
        }
        finally { lerBios.IsEnabled = true; lerBios.Texto = "Ler novamente"; }
    }

    static bool Diferente(OpcaoBios o) => o.Padrao.Length > 0 && !o.Padrao.Equals(o.Valor, StringComparison.OrdinalIgnoreCase);

    // Opções que só mudam de número, uma por soquete ou porta, vão para o fim: em quantidade escondem as demais.
    static List<OpcaoBios> RepetidasNoFim(List<OpcaoBios> opcoes)
    {
        const int Muitas = 4;
        static string SemNumero(string nome) => Regex.Replace(nome, @"\d+", "#");
        var grupos = opcoes.Where(o => o.Nome.Any(char.IsDigit)).GroupBy(o => SemNumero(o.Nome)).Where(g => g.Count() > Muitas).Select(g => g.Key).ToHashSet();
        return grupos.Count == 0 ? opcoes : opcoes.OrderBy(o => grupos.Contains(SemNumero(o.Nome))).ToList();
    }

    void PintarOpcoes()
    {
        var todas = opcoes;
        var diferentes = todas.Where(Diferente).ToList();
        rotuloDiferentes.Text = $"Só as {diferentes.Count.ToString("N0", K.Br)} diferentes do padrão";
        lidas.Text = info is { BiosLidaEm: > 0 } ? $"{todas.Count.ToString("N0", K.Br)} opções, lidas {Quando(info.BiosLidaEm)}" : "";
        var b = busca.Texto;
        var lista = (soDiferentes.Ligada ? diferentes : todas).Where(o => b.Length == 0 || o.Nome.Contains(b, StringComparison.OrdinalIgnoreCase)).ToList();
        tabela.ItemsSource = lista.Select(o => new Tabela.Celulas(o.Nome, o.Padrao.Length > 0 ? o.Padrao : "sem padrão", o.Valor, Diferente(o))).ToList();
        vazio.Text = todas.Count == 0 ? "BIOS ainda não lida." : lista.Count > 0 ? "" : b.Length > 0 ? "Nenhuma opção com esse nome." : "Todas as opções no padrão.";
        vazio.Visivel(vazio.Text.Length > 0);
        tabela.Visivel(lista.Count > 0);
    }

    static string Quando(long ms)
    {
        var d = DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime();
        var dia = d.Date == DateTime.Today ? "hoje" : d.Date == DateTime.Today.AddDays(-1) ? "ontem" : "em " + d.ToString("dd/MM", K.Br);
        return $"{dia} às {d:HH:mm}";
    }

    async Task Ler()
    {
        var s = await App.Lig.Pedir("sistema", null, 10000);
        if (s.Ok) info = Json.Ler<InfoSistema>(s.Dados);
        var m = await App.Lig.Pedir("maquina", null, 10000);
        if (m.Ok && Json.Ler<EstadoMaquina>(m.Dados) is { } maquina) { atualizacoes = maquina.Atualizacoes; biosBuscadaEm = maquina.AtualizacoesEm; }
        Pintar();
    }

    void Pintar()
    {
        opcoes = RepetidasNoFim(info?.OpcoesBios ?? new());
        PintarComputador();
        PintarBios();
        PintarOpcoes();
    }

    public override async void Mostrada()
    {
        base.Mostrada();
        if (Painel.MonitorNoSistema) monitores.Mostrada();
        try
        {
            await Ler();
            if (App.Agente.BuscaDeBiosVencida(biosBuscadaEm)) await Procurar(false);
        }
        catch (Exception x) { RegistroJanela.Erro("Tela Sistema: leitura", x); }
    }

    public override void NovaConfig(Config c) => monitores.NovaConfig(c);

    public override void NovasFaixas(Faixas f)
    {
        monitores.NovasFaixas(f);
        blocosMonitor.Visivel(Painel.MonitorNoSistema);
        cartaoOpcoes.Visivel(LeBios);
        PintarComputador();
        PintarBios();
    }
}
