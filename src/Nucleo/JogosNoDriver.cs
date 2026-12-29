using System.Text.Json;

namespace SetupHub.Nucleo;

public interface IPerfisDoDriver
{
    // Nome do perfil que o driver aplica a este programa; nulo sem nenhum.
    string? Achar(string executavel);
    // Só o que está no próprio perfil; nulo quando ele herda. DoUsuario é falso no valor que veio com o driver.
    (uint Valor, bool DoUsuario)? Ler(string perfil, uint id);
    // Uma gravação só. Valor nulo tira o ajuste do perfil ou devolve o que veio com o driver.
    void Mudar(string perfil, string? criarPara, IReadOnlyDictionary<uint, uint?> valores);
    // Perfil que ganhou outro ajuste ou outro programa fica.
    void ExcluirSeVazio(string perfil);
    void Fechar();
}

public sealed class JogoNoDriver
{
    public string Nome { get; set; } = "";
    public string Executavel { get; set; } = "";
    // Perfil do PC associado ao jogo, com ajustes gráficos: os campos vazios dele valem o original, não o global em uso.
    public bool ComPerfil { get; set; }
    public Ajustes3D Graficos { get; set; } = new();
    public int? LimiteQuadros { get; set; }

    public static List<JogoNoDriver> De(Config c)
    {
        var r = new List<JogoNoDriver>();
        foreach (var j in c.Jogos.Lista.Where(j => !string.IsNullOrWhiteSpace(j.Executavel)))
        {
            var p = c.Perfis.FirstOrDefault(x => x.Nome == j.Perfil);
            var doPerfil = p is not null && p.Areas.Contains("graficos") ? p.Graficos : null;
            r.Add(new() { Nome = j.Nome, Executavel = j.Executavel, ComPerfil = doPerfil is not null, Graficos = AjustesGraficos.Efetivos(doPerfil ?? new(), j.Graficos), LimiteQuadros = j.LimiteQuadros });
        }
        return r;
    }
}

public sealed class PerfilDeJogoGravado
{
    public string Nome { get; set; } = "";
    public string Executavel { get; set; } = "";
    public string Perfil { get; set; } = "";
    public bool Criado { get; set; }
    // Nulo: o ajuste não existia no perfil.
    public Dictionary<uint, uint?> Originais { get; set; } = new();
    // Durante a gravação ficam o valor anterior e o novo: uma queda no meio deixa um dos dois no driver.
    public Dictionary<uint, List<uint>> Gravados { get; set; } = new();
}

public static class JogosNoDriver
{
    public static List<string> Sincronizar(IPerfisDoDriver driver, string arquivo, IEnumerable<(string Nome, string Executavel, Dictionary<uint, uint> Valores)> jogos)
    {
        try { return Aplicar(driver, arquivo, jogos); }
        finally { driver.Fechar(); }
    }

    static List<string> Aplicar(IPerfisDoDriver driver, string arquivo, IEnumerable<(string Nome, string Executavel, Dictionary<uint, uint> Valores)> jogos)
    {
        var falhas = new List<string>();
        List<PerfilDeJogoGravado> gravados;
        try { gravados = File.Exists(arquivo) ? Json.DeTexto<List<PerfilDeJogoGravado>>(File.ReadAllText(arquivo)) ?? new() : new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new() { $"ajustes por jogo: os valores originais não puderam ser lidos ({e.Message}), e nada foi gravado" }; }
        catch (JsonException)
        {
            try { File.Delete(arquivo); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new() { $"ajustes por jogo: os valores originais estão ilegíveis ({e.Message}), e nada foi gravado" }; }
            gravados = new();
            falhas.Add("ajustes por jogo: os valores originais guardados se perderam, e os atuais do driver passam a valer como originais");
        }
        void Guardar()
        {
            if (gravados.Count == 0) File.Delete(arquivo);
            else ArquivoInteiro.Gravar(arquivo, Json.Texto(gravados, true));
        }
        void Tentar(string nome, Action f)
        {
            try { f(); }
            catch (Exception e) when (e is ErroSetupHub or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { falhas.Add($"jogo {nome}: {e.Message}"); }
        }
        // Valor mudado por fora depois da nossa gravação é escolha do usuário e fica.
        bool Nosso(PerfilDeJogoGravado g, uint id) => driver.Ler(g.Perfil, id) is { } a && g.Gravados.GetValueOrDefault(id)?.Contains(a.Valor) == true;
        void Desfazer(PerfilDeJogoGravado g)
        {
            var volta = g.Originais.Keys.Where(id => Nosso(g, id)).ToDictionary(id => id, id => g.Originais[id]);
            if (volta.Count > 0) driver.Mudar(g.Perfil, null, volta);
            if (g.Criado) driver.ExcluirSeVazio(g.Perfil);
            gravados.Remove(g);
            Guardar();
        }

        var pedidos = jogos.Where(j => j.Valores.Count > 0).DistinctBy(j => j.Executavel, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var g in gravados.ToList())
            Tentar(g.Nome, () =>
            {
                if (pedidos.Any(j => j.Executavel.Equals(g.Executavel, StringComparison.OrdinalIgnoreCase)) && driver.Achar(g.Executavel) == g.Perfil) return;
                Desfazer(g);
            });

        var donos = new Dictionary<string, (string Nome, Dictionary<uint, uint> Valores)>();
        foreach (var (nome, executavel, valores) in pedidos)
            Tentar(nome, () =>
            {
                var perfil = driver.Achar(executavel);
                if (perfil is not null && donos.TryGetValue(perfil, out var dono))
                {
                    if (dono.Valores.Count == valores.Count && valores.All(v => dono.Valores.TryGetValue(v.Key, out var x) && x == v.Value)) return;
                    throw new ErroSetupHub($"o driver usa o mesmo perfil para ele e para {dono.Nome}, então os dois não podem ter ajustes diferentes");
                }
                var g = gravados.FirstOrDefault(x => x.Executavel.Equals(executavel, StringComparison.OrdinalIgnoreCase));
                if (g is not null && g.Perfil != perfil) throw new ErroSetupHub("o ajuste anterior ainda não foi desfeito no driver");
                bool criar = perfil is null;
                perfil ??= $"{Produto.Nome}: {executavel}";
                donos[perfil] = (nome, valores);

                var saem = g is null ? new() : g.Originais.Keys.Except(valores.Keys).ToList();
                if (!criar && saem.Count == 0 && g is not null && valores.All(v => g.Originais.ContainsKey(v.Key) && driver.Ler(perfil, v.Key)?.Valor == v.Value)) return;
                var mudar = valores.ToDictionary(v => v.Key, v => (uint?)v.Value);
                foreach (var id in saem.Where(id => Nosso(g!, id))) mudar[id] = g!.Originais[id];

                if (g is null) gravados.Add(g = new() { Executavel = executavel, Perfil = perfil, Criado = criar });
                g.Nome = nome;
                foreach (var id in valores.Keys.Where(id => !g.Originais.ContainsKey(id)))
                    g.Originais[id] = !criar && driver.Ler(perfil, id) is { DoUsuario: true } a ? a.Valor : null;
                foreach (var v in valores) g.Gravados[v.Key] = g.Gravados.GetValueOrDefault(v.Key, new()).Append(v.Value).Distinct().ToList();
                Guardar();

                driver.Mudar(perfil, criar ? executavel : null, mudar);
                foreach (var id in saem) { g.Originais.Remove(id); g.Gravados.Remove(id); }
                foreach (var v in valores) g.Gravados[v.Key] = new() { v.Value };
                Guardar();
                if (driver.Achar(executavel) != perfil || valores.Any(v => driver.Ler(perfil, v.Key)?.Valor != v.Value))
                    throw new ErroSetupHub("o driver aceitou os ajustes, mas não os guardou");
            });
        return falhas;
    }
}
