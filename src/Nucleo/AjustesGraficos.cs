using System.Text.Json.Nodes;

namespace SetupHub.Nucleo;

public sealed record NivelGrafico(string Campo, string Nome, int[]? Aceitos = null, string? SoCom = null);

public sealed record RecursoGrafico(string Campo, string Nome, string[]? Ativo, params NivelGrafico[] Niveis)
{
    public bool Ligavel => Ativo is null;
    public bool Aceita(string nivel, string? valor) => EstaAtivo(valor) && (Niveis.First(n => n.Campo == nivel).SoCom is not { } so || so == valor);
    public bool EstaAtivo(string? valor) => Ativo is null ? valor == "true" : valor is not null && Ativo.Contains(valor);
}

public interface IDriverGrafico
{
    string? Ler(string campo);
    int Gravar(string campo, string valor);
}

public static class AjustesGraficos
{
    public static readonly RecursoGrafico[] Recursos =
    {
        new("antiLag", "Anti-Lag", null),
        new("boost", "Boost", null, new NivelGrafico("boostResolucaoMin", "resolução mínima do Boost")),
        new("chill", "Chill", null, new NivelGrafico("chillMin", "Chill mínimo"), new NivelGrafico("chillMax", "Chill máximo")),
        new("enhancedSync", "Enhanced Sync", null),
        new("nitidez", "nitidez de imagem", null, new NivelGrafico("nitidezNivel", "nível da nitidez")),
        new("nitidezAreaTrabalho", "nitidez na área de trabalho", null),
        new("frtc", "limite de quadros do driver", null, new NivelGrafico("frtcFps", "valor do limite de quadros do driver")),
        new("morfologica", "filtragem morfológica", null),
        new("modoEnergia", "gerenciamento de energia da placa", Array.Empty<string>()),
        new("anisotropica", "filtragem de texturas", null, new NivelGrafico("anisotropicaNivel", "nível da filtragem", new[] { 2, 4, 8, 16 })),
        new("fsr", "FidelityFX Super Resolution", null),
        new("fsrQuadros", "FSR Frame Generation", null),
        new("afmf", "Fluid Motion Frames", null, new NivelGrafico("afmfBusca", "busca do Fluid Motion Frames"),
            new NivelGrafico("afmfDesempenho", "desempenho do Fluid Motion Frames"), new NivelGrafico("afmfResposta", "movimento rápido no Fluid Motion Frames")),
        new("ampliacaoVideo", "ampliação de vídeo", null, new NivelGrafico("ampliacaoVideoNivel", "nitidez da ampliação de vídeo")),
        new("vsync", "sincronia vertical", Array.Empty<string>()),
        new("suavizacao", "suavização de bordas", new[] { "melhorar", "substituir" },
            new NivelGrafico("suavizacaoNivel", "nível da suavização", new[] { 2, 3, 4, 5, 8, 9 }, "substituir"), new NivelGrafico("suavizacaoMetodo", "método da suavização")),
        new("tesselacao", "tesselação", new[] { "substituir" }, new NivelGrafico("tesselacaoNivel", "nível da tesselação", new[] { 1, 2, 4, 6, 8, 16, 32, 64 })),
        // Por último: ligar o RSR desliga a nitidez de imagem em parte das placas.
        new("rsr", "Radeon Super Resolution", null, new NivelGrafico("rsrNitidez", "nitidez do RSR")),
    };

    // Documentação do ADLX: o RSR só exclui os outros em parte das placas, então o par dele não é recusado antes de tentar.
    static readonly (string A, string B, bool Sempre, bool DesligaJunto)[] Excludentes =
    {
        ("chill", "antiLag", true, true), ("chill", "boost", true, true), ("rsr", "nitidez", false, true), ("rsr", "boost", false, false),
    };

    static readonly (string Recurso, string Precisa) Dependente = ("nitidezAreaTrabalho", "nitidez");

    public static RecursoGrafico Recurso(string campo) => Recursos.First(r => r.Campo == campo);
    static RecursoGrafico? DonoDe(string nivel) => Recursos.FirstOrDefault(r => r.Niveis.Any(n => n.Campo == nivel));
    static IEnumerable<string> Contra(string campo, bool soDesligaJunto = false) =>
        Excludentes.Where(x => (x.A == campo || x.B == campo) && (x.DesligaJunto || !soDesligaJunto)).Select(x => x.A == campo ? x.B : x.A);

    public static Dictionary<string, string> Valores(Ajustes3D a)
    {
        var r = new Dictionary<string, string>();
        foreach (var (k, v) in JsonNode.Parse(Json.Texto(a))!.AsObject())
            if (v is JsonValue x) r[k] = x.GetValueKind() == System.Text.Json.JsonValueKind.String ? x.GetValue<string>() : x.ToJsonString();
        return r;
    }

    public static Ajustes3D Efetivos(Ajustes3D global, Ajustes3D? jogo)
    {
        if (jogo is null) return Json.Copia(global);
        var r = JsonNode.Parse(Json.Texto(global))!.AsObject();
        var g = Valores(jogo);
        foreach (var (k, v) in JsonNode.Parse(Json.Texto(jogo))!.AsObject()) if (v is not null) r[k] = v.DeepClone();
        foreach (var campo in g.Where(x => x.Value == "true").Select(x => x.Key).ToList())
            foreach (var outro in Contra(campo, true).Where(o => !g.ContainsKey(o) && r[o] is not null)) r[outro] = false;
        if (g.ContainsKey("vsync") && !g.ContainsKey("enhancedSync") && r["enhancedSync"] is not null) r["enhancedSync"] = false;
        if (g.GetValueOrDefault(Dependente.Precisa) == "false" && !g.ContainsKey(Dependente.Recurso) && r[Dependente.Recurso] is not null) r[Dependente.Recurso] = false;
        return Json.DeTexto<Ajustes3D>(r.ToJsonString())!;
    }

    public static Ajustes3D? DoPerfil(Config c, PerfilJogo j) =>
        c.Perfis.FirstOrDefault(p => p.Nome == j.Perfil) is { } p && p.Areas.Contains("graficos") ? p.Graficos : null;

    // O que vale com o jogo aberto: o campo vazio do perfil dele volta ao original do driver, não ao global em uso.
    public static Ajustes3D ComJogoAberto(Config c, PerfilJogo? j, Func<OriginaisDeVideo> originais)
    {
        if (j is null || DoPerfil(c, j) is not { } doPerfil) return Efetivos(c.Jogos.Global, j?.Graficos);
        var valores = originais().Valores;
        var r = JsonNode.Parse(Json.Texto(Efetivos(doPerfil, j.Graficos)))!.AsObject();
        void Completar(string campo, JsonNode? valor) { if (r[campo] is null) r[campo] = valor; }
        foreach (var campo in Recursos.SelectMany(x => x.Niveis.Select(n => n.Campo).Prepend(x.Campo)))
            if (valores.TryGetValue("graficos." + campo, out var v) && !v.StartsWith('#'))
                Completar(campo, bool.TryParse(v, out bool ligado) ? ligado : campo != "suavizacaoNivel" && int.TryParse(v, out int n) ? n : v);
        if (int.TryParse(valores.GetValueOrDefault("graficos.limite"), out int fps) && r["frtc"] is null)
        {
            r["frtc"] = fps > 0;
            if (fps > 0) r["frtcFps"] = fps;
        }
        return Json.DeTexto<Ajustes3D>(r.ToJsonString())!;
    }

    // Só os campos em que o jogo aberto difere do que vale nos demais.
    public static List<(string Campo, string Valor)> Diferencas(Ajustes3D geral, Ajustes3D comJogo)
    {
        var g = Valores(geral);
        return Valores(comJogo).Where(x => g.GetValueOrDefault(x.Key) != x.Value).Select(x => (x.Key, x.Value)).ToList();
    }

    public static Dictionary<string, bool> Acompanham(string campo, bool ligar, Func<string, bool> emUso)
    {
        var r = new Dictionary<string, bool>();
        if (ligar) foreach (var outro in Contra(campo, true).Where(emUso)) r[outro] = false;
        if (ligar && campo == Dependente.Recurso && !emUso(Dependente.Precisa))
        {
            r[Dependente.Precisa] = true;
            foreach (var outro in Contra(Dependente.Precisa, true).Where(emUso)) r[outro] = false;
        }
        if (r.ContainsKey(Dependente.Precisa) && r[Dependente.Precisa] == false || campo == Dependente.Precisa && !ligar)
            if (emUso(Dependente.Recurso)) r[Dependente.Recurso] = false;
        return r;
    }

    public static List<string> Conflitos(Ajustes3D a)
    {
        var v = Valores(a);
        bool Ligado(string c) => v.GetValueOrDefault(c) == "true";
        var e = Excludentes.Where(x => x.Sempre && Ligado(x.A) && Ligado(x.B)).Select(x => $"{Recurso(x.A).Nome} e {Recurso(x.B).Nome} não funcionam juntos: deixe só um ligado.").ToList();
        if (Ligado(Dependente.Recurso) && v.GetValueOrDefault(Dependente.Precisa) == "false") e.Add("a nitidez na área de trabalho precisa da nitidez de imagem ligada.");
        return e;
    }

    static string? NoDriver(Faixas f, string campo) => f.Campos.GetValueOrDefault("graficos." + campo) is not { Disponivel: true, Atual: double x } ? null : campo switch
    {
        "suavizacao" => Validacao.ModosSuavizacao.ElementAtOrDefault((int)x),
        "tesselacao" => Validacao.ModosTesselacao.ElementAtOrDefault((int)x),
        _ => x == 1 ? "true" : "false",
    };

    public static string? ValeQuando(Ajustes3D a, string campo, Faixas f)
    {
        var v = Valores(a);
        if (campo == "vsync" && v.ContainsKey("vsync")) return v.GetValueOrDefault("enhancedSync") == "true" ? "o Enhanced Sync for desligado" : null;
        if (!v.ContainsKey(campo) || DonoDe(campo) is not { } dono || (v.GetValueOrDefault(dono.Campo) ?? NoDriver(f, dono.Campo)) is not { } valor || dono.Aceita(campo, valor)) return null;
        return dono.Ligavel ? $"este recurso for ligado: {dono.Nome}" : $"{dono.Campo} for {string.Join(" ou ", dono.Niveis.First(n => n.Campo == campo).SoCom is { } so ? new[] { so } : dono.Ativo!)}";
    }

    public static List<string> Aplicar(IDriverGrafico driver, Ajustes3D pedido, OriginaisDeVideo originais)
    {
        var falhas = new List<string>();
        var quer = Valores(pedido);
        var antes = Recursos.ToDictionary(r => r.Campo, r => driver.Ler(r.Campo));
        var comOriginal = Recursos.Where(r => originais.Tem(Chave(r.Campo))).Select(r => r.Campo).ToHashSet();
        bool Quer(string campo) => quer.GetValueOrDefault(campo) == "true";
        string Chave(string campo) => "graficos." + campo;

        // O driver recusa a sincronia vertical com o Enhanced Sync ligado.
        bool syncLigado = quer.TryGetValue("enhancedSync", out var es) ? es == "true"
            : antes["enhancedSync"] == "true" && !quer.ContainsKey("vsync") && originais.Valores.GetValueOrDefault(Chave("enhancedSync")) != "false";
        if (quer.ContainsKey("vsync") && !quer.ContainsKey("enhancedSync") && antes["enhancedSync"] == "true") quer["enhancedSync"] = "false";

        bool Espera(string campo)
        {
            if (campo == "vsync") return syncLigado;
            if (quer.ContainsKey(campo) || !originais.Valores.TryGetValue(Chave(campo), out var original)) return false;
            return original == "true" ? Contra(campo).Any(Quer) : campo == Dependente.Precisa && Quer(Dependente.Recurso);
        }
        string? Destino(string campo) => quer.GetValueOrDefault(campo) ?? originais.Valores.GetValueOrDefault(Chave(campo));
        void Um(string campo, string nome) =>
            originais.Aplicar(falhas, Chave(campo), nome, quer.GetValueOrDefault(campo), () => driver.Ler(campo), v => driver.Gravar(campo, v));
        void Niveis(RecursoGrafico r)
        {
            if (r.Niveis.Length == 0 || !r.EstaAtivo(driver.Ler(r.Campo))) return;
            foreach (var n in r.Niveis.Where(n => r.Aceita(n.Campo, driver.Ler(r.Campo))))
            {
                // Recurso nunca usado informa nível zero, que o driver recusa de volta.
                if (!quer.ContainsKey(n.Campo) && n.Aceitos is not null && originais.Valores.TryGetValue(Chave(n.Campo), out var o) && !n.Aceitos.Any(x => x.ToString() == o))
                    originais.Tirar(Chave(n.Campo));
                Um(n.Campo, n.Nome);
            }
        }

        var desligar = Recursos.Where(r => !Espera(r.Campo) && Destino(r.Campo) is { } d && !r.EstaAtivo(d) && r.Campo != "vsync").ToList();
        // O driver só grava o nível com o recurso ligado.
        foreach (var r in desligar) Niveis(r);
        foreach (var r in desligar) Um(r.Campo, r.Nome);
        foreach (var r in Recursos.Where(r => !Espera(r.Campo) && (r.Campo == "vsync" || r.EstaAtivo(Destino(r.Campo))))) Um(r.Campo, r.Nome);
        foreach (var r in Recursos.Except(desligar)) Niveis(r);

        foreach (var r in Recursos)
        {
            var agora = driver.Ler(r.Campo);
            if (!quer.ContainsKey(r.Campo) && antes[r.Campo] is { } a && agora is not null && agora != a && !comOriginal.Contains(r.Campo)) originais.Guardar(Chave(r.Campo), a);
            if (!r.Ligavel || !Quer(r.Campo) || agora is null or "true" || falhas.Any(f => f.StartsWith(r.Nome + " (", StringComparison.Ordinal))) continue;
            var causa = Contra(r.Campo).FirstOrDefault(Quer);
            falhas.Add(causa is null ? $"{r.Nome} (o driver não manteve ligado)" : $"{r.Nome} (nesta placa não funciona junto com {Recurso(causa).Nome}: deixe só um ligado)");
        }
        return falhas;
    }
}
