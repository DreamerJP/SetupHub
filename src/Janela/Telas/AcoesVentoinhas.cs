using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

static class AcoesVentoinhas
{
    public static readonly (string Id, string Nome)[] Niveis = { ("silencioso", "Silencioso"), ("equilibrado", "Equilibrado"), ("forte", "Forte"), ("maximo", "Máximo") };

    // Força com o PC parado: a primeira de gabinete do nível guardado, a 50 °C.
    public static string Repouso(Config? c, string nivel)
    {
        var s = c?.NiveisVentoinhas.GetValueOrDefault(nivel)?.Saidas.FirstOrDefault(x => x.Id is not ("cpu" or "bomba") && x.Modo != "bios");
        if (s is null) return nivel == "maximo" ? "100% sempre" : Texto(Curvas.Avaliar(Padroes.CurvaNivel(nivel, false), 50));
        return s.Modo == "fixo" ? (s.Fixo == 0 ? "sempre paradas" : $"{s.Fixo}% sempre") : Texto(Curvas.Avaliar(s.Curva, 50));
        static string Texto(double p) => p < 0.5 ? "parada automática" : $"{p:0}% em repouso";
    }

    // O nível vale para todas as ventoinhas; o ajuste feito depois fica guardado nele.
    public static Task Nivel(string nivel) =>
        Tela.Fazer("ventoinhas.nivel", Ligacao.Args(("nivel", nivel)));

    public static Task Fixar(IEnumerable<string> ids, int pct) =>
        Tela.Fazer("ventoinha", Ligacao.Args(("ids", ids.ToList()), ("valor", pct)), $"Fixadas em {pct}%.");

    public static Task Bios(IEnumerable<string> ids) =>
        Tela.Fazer("ventoinha", Ligacao.Args(("ids", ids.ToList()), ("modo", "bios")), "Curva da BIOS em uso.");

    public static Task Calibrar(IEnumerable<string> ids) =>
        Tela.Fazer("ventoinhas.calibrar", Ligacao.Args(("ids", ids.ToList())), "Calibração iniciada. A rotação das ventoinhas varia por alguns minutos.");

    public static Task Curva(IEnumerable<string> ids, Action<SaidaVentoinha> mudar)
    {
        var lista = ids.ToHashSet();
        return Tela.Gravar(c =>
        {
            foreach (var s in c.Ventoinhas.Saidas.Where(s => lista.Contains(s.Id)))
            {
                if (s.Modo != "curva")
                {
                    s.Modo = "curva";
                    if (s.Curva.Count < 2) s.Curva = Padroes.CurvaNivel("equilibrado", s.Id == "cpu");
                }
                mudar(s);
            }
        }, origem: "curva de ventoinha");
    }

    public static string Controle(SaidaVentoinha s) => s.Modo switch
    {
        "fixo" => "fixa",
        "curva" => "curva",
        _ => "BIOS",
    };

    public static readonly (string Id, string Nome, string[] Fontes)[] Fontes =
    {
        ("maior", "A maior das duas", new[] { "cpu", "gpu" }),
        ("cpu", "Processador", new[] { "cpu" }),
        ("gpu", "Placa de vídeo", new[] { "gpu" }),
        ("sistema", "Placa-mãe", new[] { "sistema" }),
        ("vrm", "Reguladores da placa-mãe", new[] { "vrm" }),
        ("ssd", "SSD", new[] { "ssd" }),
    };

    // Fonte que a placa não lê deixaria a ventoinha em 100% sem parar: só aparece se já estiver em uso.
    public static IEnumerable<(string Id, string Nome)> FontesDaPlaca(TemperaturasPlaca? t, IEnumerable<string> emUso)
    {
        var usadas = emUso.ToHashSet();
        foreach (var (id, nome, fs) in Fontes)
        {
            bool lida = fs.All(f => Validacao.FonteLida(f, t ?? new TemperaturasPlaca()));
            if (lida || usadas.Contains(id)) yield return (id, nome);
        }
    }

    public static string FonteId(SaidaVentoinha s)
    {
        var f = s.Fontes.OrderBy(x => x).ToArray();
        foreach (var (id, _, fs) in Fontes) if (fs.OrderBy(x => x).SequenceEqual(f)) return id;
        return "maior";
    }
}
