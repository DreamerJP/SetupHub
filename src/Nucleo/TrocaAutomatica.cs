namespace SetupHub.Nucleo;

// Fica guardada no PC: desligado com um jogo aberto, ele volta ao perfil de antes ao ligar.
public sealed class TrocaEmCurso
{
    // Perfil que entrou sozinho; nulo sem troca em curso.
    public string? Perfil { get; set; }
    public string? Causa { get; set; }
    // Perfil que volta quando a causa acaba, com as áreas que só o automático muda.
    public string? Base { get; set; }
    public Perfil? AreasDeAntes { get; set; }
    // Causas ainda presentes que uma escolha manual venceu: só valem de novo depois de acabarem.
    public List<string> Vencidas { get; set; } = new();
}

public sealed record CausaDeTroca(string Chave, string? Perfil, string Motivo);

public sealed record DecisaoDeTroca(string Perfil, string Motivo, Perfil? AreasDeAntes = null);

public static class TrocaAutomatica
{
    const string Jogo = "jogo:", Programa = "programa:", SemUso = "semUso:", Hora = "horario:";

    // Da que manda mais para a que manda menos. Com um jogo aberto o PC não conta como parado: o controle do jogo não aparece como uso.
    public static List<CausaDeTroca> Presentes(Config c, PerfilJogo? jogo, Func<string, bool> aberto, double segundosSemUso, DateTime agora)
    {
        var r = new List<CausaDeTroca>();
        if (jogo is not null) r.Add(new(Jogo + jogo.Executavel, c.Jogos.PerfilDe(jogo), $"jogo {jogo.Nome} aberto"));
        foreach (var p in c.Perfis.Where(p => p.Programas.Any(aberto))) r.Add(new(Programa + p.Nome, p.Nome, "programa aberto"));
        if (jogo is null) foreach (var p in c.Perfis.Where(p => p.MinutosSemUso is int m && segundosSemUso >= m * 60)) r.Add(new(SemUso + p.Nome, p.Nome, "PC parado"));
        foreach (var p in c.Perfis)
            if (Horario.Partes(p.Horario) is var (inicio, fim) && Horario.Dentro(inicio, fim, agora)) r.Add(new(Hora + p.Nome, p.Nome, "horário " + inicio));
        return r;
    }

    static string FimDe(string? causa) => causa switch
    {
        null => "fim da troca automática",
        _ when causa.StartsWith(Jogo, StringComparison.Ordinal) => "jogo fechado",
        _ when causa.StartsWith(Programa, StringComparison.Ordinal) => "programa fechado",
        _ when causa.StartsWith(SemUso, StringComparison.Ordinal) => "retorno ao uso do PC",
        _ => "fim do horário de " + causa[Hora.Length..],
    };

    // Só há decisão quando a causa muda; perfil trocado à mão durante uma troca automática fica.
    public static DecisaoDeTroca? Decidir(Config c, TrocaEmCurso t, IReadOnlyList<CausaDeTroca> presentes)
    {
        if (t.Perfil is not null && c.PerfilAtivo != t.Perfil)
        {
            Limpar(t);
            t.Vencidas = presentes.Select(x => x.Chave).ToList();
        }
        else t.Vencidas.RemoveAll(v => presentes.All(x => x.Chave != v));

        var maior = presentes.Count > 0 ? presentes[0] : null;
        // O jogo que não muda o perfil segura o que estiver valendo, e nada abaixo dele entra enquanto ele estiver aberto.
        if (maior is not null && maior.Chave.StartsWith(Jogo, StringComparison.Ordinal) && (maior.Perfil is null || t.Vencidas.Contains(maior.Chave))) return null;
        var causa = presentes.FirstOrDefault(x => !t.Vencidas.Contains(x.Chave) && c.Perfis.Any(p => p.Nome == x.Perfil));

        if (causa is null)
        {
            if (t.Perfil is null) return null;
            var (volta, areas, motivo) = (t.Base, t.AreasDeAntes, FimDe(t.Causa));
            Limpar(t);
            return volta is not null && c.Perfis.Any(p => p.Nome == volta) && (volta != c.PerfilAtivo || areas is { Areas.Count: > 0 }) ? new(volta, motivo, areas) : null;
        }
        t.Causa = causa.Chave;
        if (causa.Perfil == t.Perfil) return null;
        if (t.Perfil is null)
        {
            t.Base = c.PerfilAtivo;
            t.AreasDeAntes = GuardaPerfil.Tudo(c, new Perfil { Nome = c.PerfilAtivo });
        }
        t.Perfil = causa.Perfil;
        var daBase = c.Perfis.FirstOrDefault(p => p.Nome == t.Base)?.Areas ?? new();
        foreach (var a in c.Perfis.First(p => p.Nome == causa.Perfil).Areas)
            if (!daBase.Contains(a) && !t.AreasDeAntes!.Areas.Contains(a)) t.AreasDeAntes.Areas.Add(a);
        return causa.Perfil != c.PerfilAtivo ? new(causa.Perfil!, causa.Motivo) : null;
    }

    static void Limpar(TrocaEmCurso t) { t.Perfil = null; t.Causa = null; t.Base = null; t.AreasDeAntes = null; }

    public static void Renomear(TrocaEmCurso t, string de, string para)
    {
        if (t.Perfil == de) t.Perfil = para;
        if (t.Base == de) t.Base = para;
        string Chave(string x) => x == Programa + de || x == SemUso + de || x == Hora + de ? x[..^de.Length] + para : x;
        if (t.Causa is { } causa) t.Causa = Chave(causa);
        t.Vencidas = t.Vencidas.Select(Chave).ToList();
    }
}
