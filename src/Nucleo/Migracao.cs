namespace SetupHub.Nucleo;

// Configuração de versão anterior passa para o formato atual sem mudar o que ela fazia.
public static class Migracao
{
    public const int Versao = 2;

    public static List<string> Atualizar(Config c)
    {
        var feito = new List<string>();
        if (c.Versao >= Versao) return feito;
        if (c.Versao < 1)
        {
            LimiteNosPerfis(c, feito);
            PadraoDosJogos(c);
            RegrasDeEnergia(c, feito);
            foreach (var p in c.Perfis) Atualizar(p);
            foreach (var j in c.Jogos.Lista) if (j.Processador is { } cpu) cpu.Smt = null;
        }
        foreach (var a in c.Alertas)
            if ((a.Sensor, a.Acima) is ("cpu.temp", Padroes.AlertaCpu) or ("gpu.quente", Padroes.AlertaGpu)) a.PeloLimite = true;
        QuadrosDoInicio(c);
        LocalDasVentoinhas(c);
        c.Versao = Versao;
        return feito;
    }

    static void QuadrosDoInicio(Config c)
    {
        var l = c.Aparencia.Inicio;
        l.RemoveAll(q => Padroes.Quadros.All(x => x.Tipo != q.Tipo));
        foreach (var q in Padroes.QuadrosInicio()) if (l.All(x => x.Tipo != q.Tipo)) l.Add(q);
    }

    static void LocalDasVentoinhas(Config c)
    {
        if (c.Aparencia.FluxoDeAr is not { } fluxo) return;
        foreach (var (id, v) in fluxo.Ventoinhas)
            c.Aparencia.LocalVentoinhas.TryAdd(id, id == "cpu" ? "processador" : v.X > 380 ? "saida-traseira" : v.X < 120 ? "entrada-frente" : v.Y < 70 ? "saida-topo" : v.Y > 310 ? "entrada-base" : "processador");
        c.Aparencia.FluxoDeAr = null;
    }

    // Perfil exportado por uma versão anterior entra pelo mesmo caminho.
    public static void Atualizar(Perfil p)
    {
        if (p.Processador is { } cpu) cpu.Smt = null;
        if (p.Graficos is { } g) DoDriver(g);
        if (p.Energia is { } e) e.Regras = null;
        // Horário sem fim entrava na hora marcada e ficava.
        if (p.Horario?.Split('-', StringSplitOptions.TrimEntries) is { } h && (h.Length == 1 || h[0] == h[1]) && TimeSpan.TryParse(h[0], out var inicio))
            p.Horario = h[0] + "-" + (inicio + TimeSpan.FromMinutes(24 * 60 - 1)).ToString(@"hh\:mm");
    }

    static void DoDriver(Ajustes3D a)
    {
        if (a.Frtc is bool ligado) a.LimiteQuadros = ligado ? a.FrtcFps ?? AjustesGraficos.LimiteUsual : 0;
        a.Frtc = null; a.FrtcFps = null;
    }

    static void LimiteNosPerfis(Config c, List<string> feito)
    {
        DoDriver(c.Jogos.Global);
        foreach (var p in c.Perfis) if (p.Graficos is { } g) DoDriver(g);
        foreach (var j in c.Jogos.Lista)
            if (j.Graficos is { } g) { DoDriver(g); j.LimiteQuadros ??= g.LimiteQuadros; g.LimiteQuadros = null; }
        if (c.Jogos.LimiteQuadros is not int geral) return;
        foreach (var a in c.Perfis.Where(p => p.Areas.Contains("graficos")).Select(p => p.Graficos).Prepend(c.Jogos.Global))
            if (a is not null && !(AjustesGraficos.Limite(a) <= geral)) AjustesGraficos.DefinirLimite(a, geral);
        c.Jogos.LimiteQuadros = null;
        feito.Add($"O limite de {geral} quadros por segundo passou para os perfis.");
    }

    static void PadraoDosJogos(Config c)
    {
        c.Jogos.Perfil = Padroes.PerfilDosJogos(c);
        foreach (var j in c.Jogos.Lista) j.Perfil = j.Perfil is null ? "" : j.Perfil == c.Jogos.Perfil ? null : j.Perfil;
    }

    static void RegrasDeEnergia(Config c, List<string> feito)
    {
        foreach (var r in c.Energia.Regras ?? new())
        {
            var plano = Padroes.NomePlano(r.Plano);
            var quando = r.Tipo switch
            {
                "programa" => "com " + Path.GetFileNameWithoutExtension(r.Programa ?? ""),
                "ocioso" => "com o PC parado",
                _ => $"das {r.Inicio} às {r.Fim}",
            };
            if (!r.Ligada || r.Tipo == "horario" && r.Inicio == r.Fim) { feito.Add($"A troca de energia sem uso foi retirada: {plano} {quando}."); continue; }
            var p = new Perfil { Nome = Padroes.NomeLivre(c, $"{plano} {quando}"), Areas = new() { "energia" }, Energia = new ConfigEnergia { Plano = r.Plano } };
            if (r.Tipo == "programa" && r.Programa is { } exe) p.Programas.Add(exe);
            else if (r.Tipo == "ocioso") p.MinutosSemUso = r.Minutos;
            else p.Horario = $"{r.Inicio}-{r.Fim}";
            c.Perfis.Add(p);
            feito.Add($"Troca de energia convertida no perfil \"{p.Nome}\".");
        }
        c.Energia.Regras = null;
        foreach (var p in c.Perfis) if (p.Energia is { } e) e.Regras = null;
    }
}
