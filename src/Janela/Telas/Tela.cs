using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

abstract class Tela
{
    public FrameworkElement Raiz { get; private set; } = null!;
    public Estado? EstadoPendente;
    protected Config? Cfg => App.Lig.Config;
    protected Faixas? Fx => App.Lig.Faixas;
    protected bool SemLeitura(double? v) => v is null && Fx?.Pecas.PlacaDeVideo.Fabricante == Fabricante.Nvidia;

    protected double? ConsumoMaximoGpu => Fx?.Campos.GetValueOrDefault("placaDeVideo.consumoMaximo") is { Disponivel: true, Padrao: double w } && w > 0 ? w * (1 + LimiteEnergiaGpu / 100) : null;
    double LimiteEnergiaGpu => Cfg?.PlacaDeVideo.LimiteEnergia ?? Fx?.Campos.GetValueOrDefault("placaDeVideo.limiteEnergia")?.Atual ?? 0;
    protected double? LimiteTemperaturaCpu
    {
        get
        {
            double? limite = Cfg?.Processador.LimiteTemperatura;
            if (limite is null && Fx?.Campos.GetValueOrDefault("processador.limiteTemperatura") is { Atual: double atual }) limite = atual;
            return limite is double valor && valor > 0 ? valor : null;
        }
    }
    protected double? ClockMaximoCpu => Fx?.Campos.GetValueOrDefault("processador.fmax") is { Disponivel: true, Atual: double f } && f > 0 ? f : null;
    protected double? VramTotalGpu(LeituraGpu gpu)
    {
        if (gpu.VramTotal is double total && total > 0) return total;
        return Fx?.Gpu is { VramMb: > 0 } info ? info.VramMb / 1024.0 : null;
    }
    protected static double? Proporcao(double? valor, double? limite) => valor is double atual && double.IsFinite(atual) && limite is double maximo && double.IsFinite(maximo) && maximo > 0 ? atual / maximo : null;
    protected Estado? Est => App.Lig.Estado;

    // Sem nenhuma ventoinha detectada valem todas as saídas da placa.
    protected List<string> VentoinhasLigadas()
    {
        var ids = Est?.Ventoinhas.Where(v => v.Conectada).Select(v => v.Id).ToList();
        return ids is { Count: > 0 } ? ids : Fx?.Placa.Ventoinhas.Select(v => v.Id).ToList() ?? new();
    }

    protected string NomeVentoinha(string id) =>
        Cfg?.Ventoinhas.Saidas.FirstOrDefault(s => s.Id == id)?.Nome ?? Fx?.Placa.Ventoinhas.FirstOrDefault(v => v.Id == id)?.Nome ?? id;

    protected Faixa? ControleVentoinhas => Fx?.Campos.GetValueOrDefault("ventoinhas.placa");
    protected bool NiveisVentoinhas => ControleVentoinhas?.Disponivel == true || Fx?.Campos.GetValueOrDefault("ventoinhas.gpu.velocidade")?.Disponivel == true;

    // Devolve se os ajustes da área somem.
    protected static bool SoLeitura(TextBlock nota, Faixa? ajustes)
    {
        bool some = ajustes is { Disponivel: false };
        nota.Text = some ? $"Só leitura: {ajustes!.Motivo}." : "";
        nota.Visibility = some ? Visibility.Visible : Visibility.Collapsed;
        return some;
    }

    // Sem marca registrada, sem o fabricante na frente e sem o que a tela já mostra à parte (núcleos, frequência).
    protected static string NomeCurto(string nome)
    {
        var s = Regex.Replace(nome, @"\((R|TM)\)|®|™", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"^\s*(\d+th Gen\s+)?(AMD|Intel|NVIDIA)\s+", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s+(\d+-Core Processor|CPU @ .*|Processor)$", "", RegexOptions.IgnoreCase);
        return Regex.Replace(s, @"\s{2,}", " ").Trim();
    }

    protected bool QuadroExiste(string tipo) => tipo switch
    {
        "fluxoDeAr" => Cfg?.Aparencia.FluxoDeAr is not null,
        "modoProcessador" => Fx?.Campos.GetValueOrDefault("processador.ajustes") is not { Disponivel: false } && ModoProcessador.TemEscolha(Fx),
        "luz" => Fx is null || Fx.Placa.Luz is not null,
        _ => true,
    };
    protected static Paleta P => K.P;
    protected abstract string Id { get; }
    protected virtual bool RolagemPropria => false;
    readonly List<Action> aoConfig = new();
    bool montada;

    public static Tela Criar(string id) => id switch
    {
        "inicio" => new Secoes.Inicio(),
        "ventoinhas" => new Secoes.Ventoinhas(),
        "luz" => new Secoes.Luz(),
        "processador" => new Secoes.Processador(),
        "placaDeVideo" => new Secoes.PlacaDeVideo(),
        "jogos" => new Secoes.Jogos(),
        "telas" => new Secoes.Telas(),
        "energia" => new Secoes.Energia(),
        "perfis" => new Secoes.Perfis(),
        "sistema" => new Secoes.Sistema(),
        "aparencia" => new Secoes.Aparencia(),
        _ => throw new ArgumentException(id),
    };

    public void Preparar()
    {
        if (montada) return;
        var conteudo = Montar();
        montada = true;
        if (RolagemPropria) { Raiz = conteudo; return; }
        var rolagem = Rolagem(conteudo);
        rolagem.SizeChanged += (_, _) => conteudo.MinHeight = Math.Max(0, rolagem.ViewportHeight - conteudo.Margin.Top - conteudo.Margin.Bottom);
        Raiz = rolagem;
    }

    protected static ScrollViewer Rolagem(UIElement conteudo) => new()
    {
        Content = conteudo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Focusable = false,
    };

    protected abstract FrameworkElement Montar();
    public virtual void Estado(Estado e) { }
    public virtual void Mostrada() { if (EstadoPendente is { } e) { EstadoPendente = null; EstadoSeguro(e); } }
    public virtual void Escondida() { }
    public virtual void Descartar() { }

    public void NovaConfig(Config c)
    {
        foreach (var a in aoConfig) a();
        Config(c);
    }

    protected virtual void Config(Config c) { }
    public virtual void NovasFaixas(Faixas f) { }
    protected void AoConfig(Action a) => aoConfig.Add(a);

    // Falhas sempre aparecem, mesmo com mensagem de sucesso pedida.
    internal static async Task<bool> Fazer(string comando, JsonElement? args = null, string? ok = null)
    {
        var r = await App.Lig.Pedir(comando, args, 120000);
        Resultado(r, ok);
        return r.Ok;
    }

    protected static async Task<bool> Definir(string caminho, object? valor, string? ok = null)
    {
        string v = valor switch
        {
            null => "padrao",
            bool b => b ? "true" : "false",
            double d => d.ToString(System.Globalization.CultureInfo.InvariantCulture),
            int i => i.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => valor.ToString() ?? "",
        };
        var r = await App.Lig.Definir(caminho, v);
        Resultado(r, ok);
        return r.Ok;
    }

    internal static async Task<bool> Gravar(Action<Config> mudar, string? ok = null)
    {
        var c = App.Lig.Config;
        if (c is null) { App.Janela?.Aviso("Configuração ainda não recebida do serviço.", true); return false; }
        var n = Json.Copia(c);
        mudar(n);
        var r = await App.Lig.Pedir("config.gravar", Ligacao.Args(("config", Json.Elemento(n)), ("origem", "janela")));
        Resultado(r, ok);
        return r.Ok;
    }

    static void Resultado(Mensagem r, string? ok)
    {
        if (!r.Ok) { App.Janela?.Aviso(r.Erro ?? "Alteração recusada pelo SetupHub.", true); return; }
        var res = Json.Ler<ResultadoAplicar>(r.Dados);
        if (res is not null && res.Falhas.Count > 0) App.Janela?.Aviso("Falhou: " + string.Join("; ", res.Falhas), true);
        else if (ok is not null) App.Janela?.Aviso(ok);
    }

    public string Titulo { get; private set; } = "";
    public Func<string>? Subtitulo { get; private set; }

    protected void Cabecalho(string titulo, Func<string>? sub = null) { Titulo = titulo; Subtitulo = sub; }

    // A escolha fica lembrada por seção; "completo" diz como a tela abre.
    protected Segmentado RapidoCompleto(Action<bool> aoTrocar, out bool completo, double largura = 88)
    {
        var seg = new Segmentado(new[] { ("rapido", "Rápido"), ("completo", "Completo") }, 32, largura);
        seg.HorizontalAlignment = HorizontalAlignment.Right;
        string modo = Cfg?.Aparencia.ModoSecao.TryGetValue(Id, out var m) == true ? m : "rapido";
        seg.Selecionar(modo);
        completo = modo == "completo";
        seg.Escolheu += v =>
        {
            aoTrocar(v == "completo");
            _ = Gravar(c => c.Aparencia.ModoSecao[Id] = v);
        };
        return seg;
    }

    protected static Border Cartao(string? titulo, UIElement conteudo, UIElement? direita = null, double gap = 10, Thickness? pad = null)
    {
        UIElement corpo = conteudo;
        if (titulo is not null)
        {
            var cab = direita is null ? (UIElement)K.Titulo(titulo) : K.Grade("* auto", 10, K.Titulo(titulo), direita);
            if (cab is FrameworkElement fe) fe.MinHeight = 30;
            corpo = K.Col(gap, cab, conteudo);
        }
        return K.Cartao(corpo, pad);
    }

    protected static string Pct(double? v) => v is double d ? $"{d:0}%" : "–";

    // Falha numa tela não derruba a janela.
    public void EstadoSeguro(Estado e)
    {
        try { Estado(e); } catch (Exception x) { RegistroJanela.Erro($"Tela {Id}: atualização das leituras", x); }
    }
    protected static Brush CorCpu(double? t) => P.CalorCpu(t, App.Lig.Config);
    protected static Brush CorGpu(double? quente) => P.CalorGpu(quente, App.Lig.Config);
    // Placa que não informa o ponto mais quente mostra a do núcleo.
    protected static string NotaGpu(LeituraGpu g) => g.TempQuente is not null ? "ponto mais quente" : "núcleo";
}
