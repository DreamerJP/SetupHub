using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

abstract class Tela
{
    public FrameworkElement Raiz { get; private set; } = null!;
    public Estado? EstadoPendente;
    public virtual string Subtitulo => "";
    protected static Paleta P => K.P;
    protected static Config? Cfg => App.Lig.Config;
    protected static Faixas? Fx => App.Lig.Faixas;
    protected static Estado? Est => App.Lig.Estado;

    protected static Faixa? Campo(string id) => Fx?.Campos.GetValueOrDefault(id);
    // Aceito pela peça; antes da primeira leitura das faixas ainda não se sabe.
    protected static bool Vale(string id) => Campo(id) is { Disponivel: true };
    protected static bool Recusado(string id) => Campo(id) is { Disponivel: false };
    protected static bool ComNvidia => Fx?.Pecas.PlacaDeVideo.Fabricante == Fabricante.Nvidia;
    protected static bool ComAmd => Fx?.Pecas.PlacaDeVideo.Fabricante == Fabricante.Amd;
    protected static bool SemLeitura(double? v) => v is null && ComNvidia;

    protected static double? ConsumoMaximoGpu => Campo("placaDeVideo.consumoMaximo") is { Disponivel: true, Padrao: double w } && w > 0 ? w * (1 + LimiteEnergiaGpu / 100) : null;
    static double LimiteEnergiaGpu => Cfg?.PlacaDeVideo.LimiteEnergia ?? Campo("placaDeVideo.limiteEnergia")?.Atual ?? 0;
    protected static double? LimiteTemperaturaCpu => (Cfg?.Processador.LimiteTemperatura ?? Campo("processador.limiteTemperatura")?.Atual) is double v && v > 0 ? v : null;
    protected static double? ConsumoMaximoCpu => Cfg?.Processador.Ppt ?? Campo("processador.ppt")?.Atual;
    protected static double? ClockMaximoCpu => Campo("processador.fmax") is { Disponivel: true, Atual: double f } && f > 0 ? f : null;
    protected static double? VramTotalGpu(LeituraGpu gpu) => gpu.VramTotal is double t && t > 0 ? t : Fx?.Gpu is { VramMb: > 0 } i ? i.VramMb / 1024.0 : null;
    protected static double? Proporcao(double? valor, double? limite) => valor is double a && double.IsFinite(a) && limite is double m && m > 0 ? a / m : null;
    protected static string De(string unidade, double? limite, int casas = 0) => limite is double l ? $"{unidade} de {K.N(l, casas)}" : unidade;

    // Sem nenhuma ventoinha detectada valem todas as saídas da placa.
    protected static List<string> VentoinhasLigadas()
    {
        var ids = Est?.Ventoinhas.Where(v => v.Conectada).Select(v => v.Id).ToList();
        return ids is { Count: > 0 } ? ids : Fx?.Placa.Ventoinhas.Select(v => v.Id).ToList() ?? new();
    }

    protected static string NomeVentoinha(string id) =>
        Cfg?.Ventoinhas.Saidas.FirstOrDefault(s => s.Id == id)?.Nome ?? Fx?.Placa.Ventoinhas.FirstOrDefault(v => v.Id == id)?.Nome ?? id;

    protected static string LocalVentoinha(string id) =>
        Padroes.LocaisVentoinha.FirstOrDefault(l => l.Id == Cfg?.Aparencia.LocalVentoinhas.GetValueOrDefault(id)).Nome ?? "";

    protected static bool ControlaVentoinhas => Vale("ventoinhas.placa");
    protected static bool NiveisVentoinhas => ControlaVentoinhas || Vale("ventoinhas.gpu.velocidade");
    protected static bool ComLuz => Fx is null || Fx.Placa.Luz is not null;

    protected const long ConsumoVale = 60_000;

    // Watt-hora por hora do dia, com o total em quilowatt-hora na última posição.
    protected static async Task<double[]?> ConsumoDoDia() =>
        Json.Ler<double[]>((await App.Lig.Pedir("energia.consumo", null, 10000)).Dados) is { Length: >= 25 } v ? v : null;

    // Sem marca registrada, sem o fabricante na frente e sem o que a tela já mostra à parte (núcleos, frequência).
    protected static string NomeCurto(string nome)
    {
        var s = Regex.Replace(nome, @"\((R|TM)\)|®|™", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"^\s*(\d+th Gen\s+)?(AMD|Intel|NVIDIA)\s+", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s+(\d+-Core Processor|CPU @ .*|Processor)$", "", RegexOptions.IgnoreCase);
        return Regex.Replace(s, @"\s{2,}", " ").Trim();
    }

    protected static Brush CorCpu(double? t) => P.CalorCpu(t, Cfg);
    protected static Brush CorGpu(double? quente) => P.CalorGpu(quente, Cfg);
    protected static Brush CorTexto(Brush calor) => calor == P.Morno || calor == P.Quente ? calor : P.Texto;

    static readonly Dictionary<string, Func<Tela>> Telas = new()
    {
        ["inicio"] = () => new Secoes.Inicio(), ["perfis"] = () => new Secoes.Perfis(), ["jogos"] = () => new Secoes.Jogos(),
        ["processador"] = () => new Secoes.Processador(), ["placaDeVideo"] = () => new Secoes.PlacaDeVideo(), ["ventoinhas"] = () => new Secoes.Ventoinhas(),
        ["luz"] = () => new Secoes.Luz(), ["telas"] = () => new Secoes.Monitores(), ["energia"] = () => new Secoes.Energia(),
        ["sistema"] = () => new Secoes.Sistema(), ["configuracoes"] = () => new Secoes.Configuracoes(),
    };

    public static Tela Criar(string id) => Telas[id]();

    public void Preparar()
    {
        var conteudo = Montar();
        if (conteudo is not Pilha pilha) { Raiz = conteudo; return; }
        pilha.Margin = new Thickness(24, 0, 24, 24);
        var rolagem = Rolagem(pilha);
        rolagem.SizeChanged += (_, e) => pilha.AlturaMinima = Math.Max(0, e.NewSize.Height - 24);
        Raiz = rolagem;
    }

    protected static ScrollViewer Rolagem(UIElement conteudo) => new()
    {
        Content = conteudo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false,
    };

    // Uma pilha rola quando não cabe; qualquer outro elemento cuida da própria altura.
    protected abstract FrameworkElement Montar();
    public virtual void Estado(Estado e) { }
    public virtual void NovaConfig(Config c) { }
    public virtual void NovasFaixas(Faixas f) { }
    public virtual void Mostrada() { if (EstadoPendente is { } e) { EstadoPendente = null; EstadoSeguro(e); } }
    public virtual void Escondida() { }
    public virtual void AbrirAba(string aba) { }
    public virtual void VoltarAoInicio() { }

    // Falha numa tela não derruba a janela.
    public void EstadoSeguro(Estado e)
    {
        try { Estado(e); } catch (Exception x) { RegistroJanela.Erro($"{GetType().Name}: atualização das leituras", x); }
    }

    public void Destacar(string nome)
    {
        if (Linhas(Raiz).FirstOrDefault(l => l.Nome == nome && l.IsVisible) is not { } linha) return;
        linha.BringIntoView();
        var cor = new SolidColorBrush(P.Sup2.Color);
        linha.Background = cor;
        cor.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(0, P.Sup2.Color.R, P.Sup2.Color.G, P.Sup2.Color.B), TimeSpan.FromSeconds(1)) { BeginTime = TimeSpan.FromSeconds(1.2) });
    }

    static IEnumerable<Linha> Linhas(DependencyObject o)
    {
        if (o is Linha l) yield return l;
        foreach (var f in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) foreach (var x in Linhas(f)) yield return x;
    }

    // Falhas sempre aparecem, mesmo com mensagem de sucesso pedida.
    internal static async Task<bool> Fazer(string comando, JsonElement? args = null, string? ok = null) =>
        Resultado(await App.Lig.Pedir(comando, args, 120000), ok);

    internal static async Task<bool> Definir(string caminho, object? valor, string? ok = null) =>
        Resultado(await App.Lig.Definir(caminho, valor switch
        {
            null => "padrao",
            bool b => b ? "true" : "false",
            IFormattable n => n.ToString(null, CultureInfo.InvariantCulture),
            _ => valor.ToString() ?? "",
        }), ok);

    internal static async Task<bool> Gravar(Action<Config> mudar, string? ok = null, string origem = "janela")
    {
        if (App.Lig.Config is not { } c) { App.Janela?.Aviso("Configuração ainda não recebida do serviço.", true); return false; }
        var n = Json.Copia(c);
        mudar(n);
        return await Enviar(n, ok, origem);
    }

    internal static async Task<bool> Enviar(Config n, string? ok, string origem) =>
        Resultado(await App.Lig.Pedir("config.gravar", Ligacao.Args(("config", Json.Elemento(n)), ("origem", origem))), ok);

    static bool Resultado(Mensagem r, string? ok)
    {
        if (!r.Ok) { App.Janela?.Aviso(r.Erro ?? "Alteração recusada pelo SetupHub.", true); return false; }
        if (Json.Ler<ResultadoAplicar>(r.Dados) is { Falhas.Count: > 0 } res) App.Janela?.Aviso("Falhou: " + string.Join("; ", res.Falhas), true);
        else if (ok is not null) App.Janela?.Aviso(ok);
        return true;
    }
}
