namespace SetupHub.Nucleo;

// Ajuste novo de processador ou de placa de vídeo é pendente até provar que não derruba o PC. Confirmado num perfil, continua confirmado ao voltar a ele.
public static class AjustesConfirmados
{
    static bool Igual<T>(T? a, T? b) where T : class => a is not null && b is not null && Json.Texto(a) == Json.Texto(b);

    static bool JaConfirmado<T>(T alvo, T? ultimo, Dictionary<string, T> dosPerfis) where T : class, new() =>
        Igual(alvo, new T()) || Igual(alvo, ultimo) || dosPerfis.Values.Any(x => Igual(alvo, x));

    public static ConfigProcessador SemSmt(ConfigProcessador p) { var r = Json.Copia(p); r.Smt = null; return r; }

    public static void Aplicado(EstadoMaquina m, string perfil, ConfigProcessador alvo, long agora)
    {
        var a = SemSmt(alvo);
        if (JaConfirmado(a, m.ProcessadorConfirmado is { } c ? SemSmt(c) : null, m.ProcessadorDoPerfil)) { m.ProcessadorPendente = null; m.ProcessadorDoPerfil[perfil] = a; }
        else { m.ProcessadorPendente = a; m.PendenteDesde = agora; }
    }

    public static void Aplicado(EstadoMaquina m, string perfil, ConfigPlacaDeVideo alvo, long agora)
    {
        var a = Json.Copia(alvo);
        if (JaConfirmado(a, m.GpuConfirmada, m.GpuDoPerfil)) { m.GpuPendente = null; m.GpuDoPerfil[perfil] = a; }
        else { m.GpuPendente = a; m.PendenteDesde = agora; }
    }

    public static void Confirmar(EstadoMaquina m, string perfil, ConfigProcessador valor)
    {
        m.ProcessadorConfirmado = SemSmt(valor);
        m.ProcessadorDoPerfil[perfil] = SemSmt(valor);
        m.ProcessadorPendente = null;
    }

    public static void Confirmar(EstadoMaquina m, string perfil, ConfigPlacaDeVideo valor)
    {
        m.GpuConfirmada = Json.Copia(valor);
        m.GpuDoPerfil[perfil] = Json.Copia(valor);
        m.GpuPendente = null;
    }

    public static bool ConfirmarPendentes(EstadoMaquina m, string perfil)
    {
        bool algo = m.ProcessadorPendente is not null || m.GpuPendente is not null;
        if (m.ProcessadorPendente is { } p) Confirmar(m, perfil, p);
        if (m.GpuPendente is { } g) Confirmar(m, perfil, g);
        return algo;
    }

    static T Seguro<T>(string perfil, Dictionary<string, T> dosPerfis, T? fabrica, T pendente) where T : class, new() =>
        Json.Copia(dosPerfis.GetValueOrDefault(perfil) ?? (fabrica is not null && !Igual(fabrica, pendente) ? fabrica : new T()));

    // Depois de uma queda: o ajuste em uso e o de cada perfil que guarda o valor pendente voltam ao último confirmado do próprio perfil.
    public static (bool Processador, bool Gpu) Voltar(Config c, EstadoMaquina m, Func<Perfil, Perfil?> fabrica, Faixas f)
    {
        var ativo = c.Perfis.FirstOrDefault(p => p.Nome == c.PerfilAtivo);
        bool cpu = false, gpu = false;
        if (m.ProcessadorPendente is { } pc)
        {
            pc = SemSmt(pc);
            bool noAtivo = ativo is { Processador: not null } && ativo.Areas.Contains("processador");
            foreach (var p in c.Perfis.Where(p => p.Processador is { } v && (Igual(SemSmt(v), pc) || noAtivo && p == ativo)))
                p.Processador = Seguro(p.Nome, m.ProcessadorDoPerfil, fabrica(p)?.Processador, pc);
            var smt = c.Processador.Smt;
            c.Processador = noAtivo ? Validacao.SemTravados(ativo!.Processador!, f, "processador") : SemSmt(m.ProcessadorConfirmado ?? new());
            c.Processador.Smt = smt;
            m.ProcessadorPendente = null;
            cpu = true;
        }
        if (m.GpuPendente is { } pg)
        {
            bool noAtivo = ativo is { PlacaDeVideo: not null } && ativo.Areas.Contains("placaDeVideo");
            foreach (var p in c.Perfis.Where(p => p.PlacaDeVideo is { } v && (Igual(v, pg) || noAtivo && p == ativo)))
                p.PlacaDeVideo = Seguro(p.Nome, m.GpuDoPerfil, fabrica(p)?.PlacaDeVideo, pg);
            c.PlacaDeVideo = noAtivo ? Validacao.SemTravados(ativo!.PlacaDeVideo!, f, "placaDeVideo") : Json.Copia(m.GpuConfirmada ?? new());
            m.GpuPendente = null;
            gpu = true;
        }
        return (cpu, gpu);
    }

    // O que já estava confirmado antes de cada perfil ter o seu.
    public static void Completar(Config c, EstadoMaquina m)
    {
        if (m.ProcessadorConfirmado is { } p && Igual(SemSmt(p), SemSmt(c.Processador))) m.ProcessadorDoPerfil.TryAdd(c.PerfilAtivo, SemSmt(p));
        if (m.GpuConfirmada is { } g && Igual(g, c.PlacaDeVideo)) m.GpuDoPerfil.TryAdd(c.PerfilAtivo, Json.Copia(g));
    }

    public static void Renomear(EstadoMaquina m, string de, string para)
    {
        if (m.ProcessadorDoPerfil.Remove(de, out var p)) m.ProcessadorDoPerfil[para] = p;
        if (m.GpuDoPerfil.Remove(de, out var g)) m.GpuDoPerfil[para] = g;
    }

    public static void Esquecer(EstadoMaquina m, string perfil) { m.ProcessadorDoPerfil.Remove(perfil); m.GpuDoPerfil.Remove(perfil); }
}
