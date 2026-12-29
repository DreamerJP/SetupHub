using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using SetupHub.Janela.Agente;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Energia : Tela
{
    const double AlturaLinha = 44;

    sealed record ChaveWindows(string Nome, string Sub, Func<ConfigWindows, bool?> Ler, Action<ConfigWindows, bool> Gravar);

    static readonly ChaveWindows[] Windows =
    {
        new("Modo de jogo", "prioriza o jogo em execução", w => w.ModoJogo, (w, v) => w.ModoJogo = v),
        new("Agendamento pela placa de vídeo", "reduz a latência; muda ao reiniciar", w => w.AgendamentoGpu, (w, v) => w.AgendamentoGpu = v),
        new("Otimização de jogos em janela", "desempenho de tela cheia", w => w.OtimizacaoJanela, (w, v) => w.OtimizacaoJanela = v),
        new(TaxaEmJanela, "FreeSync ou G-SYNC no modo janela", w => w.VrrJanela, (w, v) => w.VrrJanela = v),
        new("Gravação da Xbox Game Bar", "clipes e capturas", w => w.GravacaoFundo, (w, v) => w.GravacaoFundo = v),
        new("Não perturbe durante o jogo", "silencia notificações", w => w.NaoPerturbeEmJogo, (w, v) => w.NaoPerturbeEmJogo = v),
        new("Precisão do ponteiro", "aceleração do mouse", w => w.PrecisaoPonteiro, (w, v) => w.PrecisaoPonteiro = v),
        new("Transparência das janelas", "", w => w.Transparencia, (w, v) => w.Transparencia = v),
    };
    const string TaxaEmJanela = "Taxa variável em janela";

    Opcoes plano = null!;
    Run total = null!;
    TextBlock pecas = null!;
    Colunas horas = null!;
    readonly List<(ChaveWindows w, Chave c, Linha linha)> windows = new();
    ConfigWindows windowsLido = new();
    Cartao cartaoAjustes = null!;
    CampoNum maximo = null!, minimo = null!, nucleos = null!, preferencia = null!, tela = null!, suspender = null!;
    Escolha impulso = null!, pcie = null!;
    Chave usb = null!;
    Botao restaurar = null!;
    DispatcherTimer relogio = null!;
    string? planoVisto;

    protected override FrameworkElement Montar()
    {
        plano = new Opcoes(Padroes.PlanosEnergia.Select(p => (p.Id, p.Nome, p.Descricao)));
        plano.Escolheu += id => _ = Gravar(c => c.Energia.Plano = id, $"Plano {Padroes.NomePlano(id)} em uso.");
        relogio = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        relogio.Tick += (_, _) => _ = LerConsumo();
        return new Pilha(Paleta.Vao, new Lado(Paleta.Vao, 2, new Cartao("Plano de energia", null, plano), MontarConsumo(), MontarWindows(), MontarAjustes()));
    }

    // Com o plano fora do controle do SetupHub, os ajustes editam o que estiver em uso.
    static string Alvo(Config c) => c.Energia.Plano ?? Est?.PlanoEnergia ?? "equilibrado";

    static PlanoEnergia Ajustado(Config c)
    {
        var id = Alvo(c);
        var p = c.Energia.Planos.FirstOrDefault(x => x.Id == id);
        if (p is null) c.Energia.Planos.Add(p = Padroes.PlanoEnergiaPadrao(id));
        return p;
    }

    Cartao MontarConsumo()
    {
        var numero = K.NumUn(out total, out var un, 46, 15);
        un.Text = " kWh";
        pecas = K.T("", 13, P.Apagado);
        var esquerda = K.Col(2, numero, pecas);
        esquerda.VerticalAlignment = VerticalAlignment.Center;
        horas = new Colunas(P.Secundario, 3, true) { MinHeight = 84 };
        var eixo = new Grid();
        foreach (var (t, lado) in new[] { ("0 h", HorizontalAlignment.Left), ("12 h", HorizontalAlignment.Center), ("24 h", HorizontalAlignment.Right) })
        {
            var x = K.T(t, 13, P.Apagado); x.HorizontalAlignment = lado;
            eixo.Children.Add(x);
        }
        var corpo = K.Grade("auto *", 24, esquerda, new Pilha(4, Pilha.Cresce(horas), eixo));
        corpo.Margin = new Thickness(0, 0, 0, 6);
        return new Cartao("Consumo hoje", null, Pilha.Cresce(corpo));
    }

    async Task LerConsumo()
    {
        if (await ConsumoDoDia() is not { } v) return;
        total.Text = K.N(v[24], 2);
        pecas.Text = (Est?.Gpu.ConsumoTotal ?? Est?.Gpu.Consumo) is null ? "processador" : "processador e placa de vídeo";
        double max = Math.Max(1, v.Take(24).Max());
        horas.Mostrar(v.Take(24).Select(x => x / max).ToArray());
        horas.ToolTip = $"Maior hora: {K.N(max)} Wh";
    }

    Cartao MontarWindows()
    {
        var cartao = new Cartao("Windows em jogos", null);
        foreach (var w in Windows)
        {
            var c = new Chave();
            c.Mudou += on => _ = Gravar(cf => w.Gravar(cf.Windows, on), $"{w.Nome}: {(on ? "ligado" : "desligado")}.");
            var linha = new Linha(w.Nome, w.Sub, c, AlturaLinha);
            windows.Add((w, c, linha));
            cartao.Com(linha);
        }
        return cartao;
    }

    Cartao MontarAjustes()
    {
        CampoNum Num(string un, Action<PlanoEnergia, int> mudar, string nome)
        {
            var c = new CampoNum(un) { AceitaVazio = false };
            c.Confirmou += v => _ = Gravar(cf => mudar(Ajustado(cf), (int)Math.Round(v ?? 0)), un == "min" && v < 1 ? $"{nome}: desativado." : $"{nome}: {v:0}{(un.Length > 0 ? " " + un : "")}.");
            return c;
        }
        minimo = Num("%", (p, v) => p.ProcessadorMinimo = v, "Clock mínimo do processador");
        maximo = Num("%", (p, v) => p.ProcessadorMaximo = v, "Clock máximo do processador");
        preferencia = Num("", (p, v) => p.PreferenciaEnergia = v, "Preferência de energia");
        nucleos = Num("%", (p, v) => p.NucleosMinimos = v, "Núcleos ativos no mínimo");
        tela = Num("min", (p, v) => p.DesligarTela = v, "Desligar a tela");
        suspender = Num("min", (p, v) => p.Suspender = v, "Suspender");
        impulso = new Escolha(P.Medio, new[] { ("desligado", "Desligado"), ("ligado", "Ligado"), ("agressivo", "Agressivo"), ("eficiente-agressivo", "Eficiente") });
        impulso.Escolheu += v => _ = Gravar(c => Ajustado(c).Impulso = v, "Impulso do processador atualizado.");
        pcie = new Escolha(P.Medio, new[] { ("desligado", "Desligada"), ("moderado", "Moderada"), ("maximo", "Máxima") });
        pcie.Escolheu += v => _ = Gravar(c => Ajustado(c).EconomiaPcie = v, "Economia do PCI Express atualizada.");
        usb = new Chave();
        usb.Mudou += on => _ = Gravar(c => Ajustado(c).SuspensaoUsb = on, $"Suspensão seletiva do USB: {(on ? "ligada" : "desligada")}.");
        restaurar = Botao.Contorno("Restaurar padrão", () =>
        {
            if (Cfg is not { } atual) return;
            var id = Alvo(atual);
            _ = Gravar(c => { c.Energia.Planos.RemoveAll(x => x.Id == id); c.Energia.Planos.Add(Padroes.PlanoEnergiaPadrao(id)); }, $"Plano {Padroes.NomePlano(id)} restaurado ao padrão.");
        });
        return cartaoAjustes = new Cartao("", restaurar,
            new Linha("Clock do processador", "mínimo e máximo", K.Lin(8, minimo, maximo), AlturaLinha),
            new Linha("Preferência de energia", "0 desempenho, 100 economia", preferencia, AlturaLinha),
            new Linha("Núcleos ativos no mínimo", null, nucleos, AlturaLinha),
            new Linha("Impulso do processador", null, impulso, AlturaLinha),
            new Linha("Economia do PCI Express", null, pcie, AlturaLinha),
            new Linha("Desligar a tela e suspender", "0 desativa", K.Lin(8, tela, suspender), AlturaLinha),
            new Linha("Suspensão seletiva do USB", null, usb, AlturaLinha));
    }

    public override void NovaConfig(Config c) { PintarPlano(c); PintarWindows(c); }
    public override void NovasFaixas(Faixas f) { if (Cfg is { } c) PintarWindows(c); }

    void PintarPlano(Config c)
    {
        var id = Alvo(c);
        plano.Selecionar(id);
        foreach (var p in Padroes.PlanosEnergia) plano.Definir(p.Id, Est?.PlanoEnergia == p.Id && p.Id != id ? "em uso" : "", true);
        var a = c.Energia.Planos.FirstOrDefault(x => x.Id == id) ?? Padroes.PlanoEnergiaPadrao(id);
        cartaoAjustes.Titulo = "Ajustes do plano " + Padroes.NomePlano(id);
        maximo.Definir(a.ProcessadorMaximo); minimo.Definir(a.ProcessadorMinimo); nucleos.Definir(a.NucleosMinimos); preferencia.Definir(a.PreferenciaEnergia);
        tela.Definir(a.DesligarTela); suspender.Definir(a.Suspender);
        impulso.Selecionar(a.Impulso); pcie.Selecionar(a.EconomiaPcie);
        usb.Ligada = a.SuspensaoUsb;
        restaurar.IsEnabled = Json.Texto(a) != Json.Texto(Padroes.PlanoEnergiaPadrao(id));
    }

    void PintarWindows(Config c)
    {
        foreach (var (w, chave, linha) in windows)
        {
            chave.Ligada = w.Ler(c.Windows) ?? w.Ler(windowsLido) ?? false;
            // O Windows só oferece a taxa variável em janela com uma tela de taxa variável ligada.
            if (w.Nome == TaxaEmJanela) linha.Visivel(Fx?.Telas.Any(t => t.Suporta.Contains("freesync")) == true);
        }
    }

    public override void Mostrada()
    {
        base.Mostrada();
        windowsLido = WindowsUsuario.Ler();
        if (Cfg is { } c) PintarWindows(c);
        _ = LerConsumo();
        relogio.Start();
    }

    public override void Escondida() => relogio.Stop();

    public override void Estado(Estado e)
    {
        if (e.PlanoEnergia == planoVisto || Cfg is not { } c) return;
        planoVisto = e.PlanoEnergia;
        PintarPlano(c);
    }
}
