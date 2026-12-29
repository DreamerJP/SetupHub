namespace SetupHub.Nucleo;

// Critério único do serviço (perfil alterado) e da janela (o que ainda vale do perfil).
public static class DiferencaPerfil
{
    static readonly Dictionary<string, Func<Perfil, Config, Faixas, bool>> Diferente = new()
    {
        ["ventoinhas"] = (p, c, _) => p.Ventoinhas is not null && CurvasVentoinhas(VentoinhasDoPerfil(p, c)) != CurvasVentoinhas(c.Ventoinhas),
        ["luz"] = (p, c, _) => p.Luz is not null && (p.Luz.Plano != c.Luz.Plano || p.Luz.Ligada != c.Luz.Ligada),
        ["processador"] = (p, c, f) => Mudou(p.Processador, AjustesConfirmados.SemSmt(c.Processador), f, "processador"),
        ["placaDeVideo"] = (p, c, f) => DaPlaca(f, "placaDeVideo") && Mudou(ComLimite(p.PlacaDeVideo), ComLimite(c.PlacaDeVideo)!, f, "placaDeVideo"),
        ["graficos"] = (p, c, f) => DaPlaca(f, "graficos") && Mudou(p.Graficos, c.Jogos.Global, f, "graficos"),
        ["sobreposicao"] = (p, c, _) => p.Sobreposicao is not null && Json.Texto(p.Sobreposicao) != Json.Texto(c.Jogos.Sobreposicao),
        ["energia"] = (p, c, _) => p.Energia is not null && p.Energia.Plano != c.Energia.Plano,
    };

    static bool Mudou<T>(T? doPerfil, T atual, Faixas f, string area) where T : class =>
        doPerfil is not null && Json.Texto(doPerfil) != Json.Texto(atual)
        && Json.Texto(Validacao.SemTravados(doPerfil, f, area)) != Json.Texto(Validacao.SemTravados(atual, f, area));

    static ConfigPlacaDeVideo? ComLimite(ConfigPlacaDeVideo? g)
    {
        if (g is null || g.LimiteEnergia is not null) return g;
        var r = Json.Copia(g);
        r.LimiteEnergia = 0;
        return r;
    }

    static bool DaPlaca(Faixas f, string area) => f.AreasLidas.Contains(area) && Validacao.PlacaDeVideoSemAjustes(f) is null;

    // Nomes, grupos e modo noite são da máquina e ficam fora da comparação.
    public static string CurvasVentoinhas(ConfigVentoinhas v) =>
        string.Join("|", v.Saidas.OrderBy(s => s.Id).Select(s =>
            $"{s.Id}:{s.Modo}:{s.Fixo}:{string.Join(",", s.Fontes)}:{s.Combinar}:{string.Join(",", s.Curva.Select(p => $"{p.T}/{p.P}"))}:{s.Suavizacao}:{s.Histerese}:{s.PararAbaixo}"))
        + "|" + Json.Texto(v.Gpu);

    // Com nível guardado, aplicar o perfil usa o nível e não a cópia de curvas que o perfil guarda.
    static ConfigVentoinhas VentoinhasDoPerfil(Perfil p, Config c)
    {
        if (!c.NiveisVentoinhas.ContainsKey(p.Ventoinhas!.Nivel)) return p.Ventoinhas;
        var v = Json.Copia(c.Ventoinhas);
        Padroes.AplicarNivel(c, v, p.Ventoinhas.Nivel, v.Saidas.Select(s => s.Id).Append("gpu"));
        return v;
    }

    public static bool Area(Perfil p, Config c, string area, Faixas f) => Diferente.TryGetValue(area, out var d) && d(p, c, f);

    public static bool Alterado(Config c, Faixas f)
    {
        var p = c.Perfis.FirstOrDefault(x => x.Nome == c.PerfilAtivo);
        if (p is null) return false;
        return p.Areas.Any(a => Area(p, c, a, f));
    }
}
