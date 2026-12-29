using System.IO;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class JogosNoDriverTestes : IDisposable
{
    const uint Fila = AjustesDrs.QuadrosNaFila, Energia = AjustesDrs.ModoDeEnergia, Limite = AjustesDrs.LimiteDeQuadros;

    sealed class DriverFalso(string arquivo) : IPerfisDoDriver
    {
        public readonly Dictionary<string, string> Programas = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Dictionary<uint, (uint Valor, bool DoUsuario)>> Perfis = new();
        public readonly Dictionary<(string, uint), uint> DoDriver = new();
        public string? Recusa;
        public int Gravacoes;
        public bool OriginaisNoDisco = true;

        public string? Achar(string e) => Programas.GetValueOrDefault(e);
        public (uint, bool)? Ler(string p, uint id) => Perfis.TryGetValue(p, out var a) && a.TryGetValue(id, out var v) ? v : null;

        public void Mudar(string p, string? criarPara, IReadOnlyDictionary<uint, uint?> valores)
        {
            if (criarPara == Recusa && Recusa is not null || p == Recusa) throw new ErroSetupHub("o driver recusou gravar");
            Gravacoes++;
            OriginaisNoDisco &= File.Exists(arquivo);
            if (criarPara is not null) { Perfis[p] = new(); Programas[criarPara] = p; }
            foreach (var (id, v) in valores)
                if (v is uint x) Perfis[p][id] = (x, true);
                else if (DoDriver.TryGetValue((p, id), out var d)) Perfis[p][id] = (d, false);
                else Perfis[p].Remove(id);
        }

        public void ExcluirSeVazio(string p)
        {
            if (!Perfis.TryGetValue(p, out var ajustes) || ajustes.Count > 0 || Programas.Count(x => x.Value == p) > 1) return;
            Perfis.Remove(p);
            foreach (var e in Programas.Where(x => x.Value == p).Select(x => x.Key).ToList()) Programas.Remove(e);
        }

        public void Fechar() { }

        public string Foto() => string.Join("|", Programas.OrderBy(x => x.Key).Select(x => x.ToString())) + "#"
            + string.Join("|", Perfis.OrderBy(x => x.Key).Select(p => p.Key + ":" + string.Join(",", p.Value.OrderBy(x => x.Key).Select(x => x.ToString()))));
    }

    readonly string arquivo = Path.Combine(Path.GetTempPath(), $"setuphub-jogos-{Guid.NewGuid():N}.json");
    readonly DriverFalso d;
    public JogosNoDriverTestes()
    {
        d = new DriverFalso(arquivo);
        d.Programas["conhecido.exe"] = "Conhecido";
        d.Perfis["Conhecido"] = new() { [Fila] = (3, true), [Energia] = (1, false), [99] = (7, true) };
        d.DoDriver[("Conhecido", Energia)] = 1;
    }
    public void Dispose() => File.Delete(arquivo);

    List<string> Sincronizar(params (string, string, Dictionary<uint, uint>)[] jogos) => JogosNoDriver.Sincronizar(d, arquivo, jogos);
    static (string, string, Dictionary<uint, uint>) J(string nome, params (uint, uint)[] v) => (nome, nome + ".exe", v.ToDictionary(x => x.Item1, x => x.Item2));

    [Fact]
    public void Dois_jogos_com_valores_diferentes_vao_e_voltam()
    {
        var antes = d.Foto();
        Assert.Empty(Sincronizar(J("conhecido", (Fila, 1), (Energia, 5), (Limite, 60)), J("novo", (Fila, 0), (Energia, 1))));
        Assert.Equal((1u, true), d.Ler("Conhecido", Fila));
        Assert.Equal((5u, true), d.Ler("Conhecido", Energia));
        Assert.Equal((7u, true), d.Ler("Conhecido", 99));
        Assert.Equal((1u, true), d.Ler(d.Achar("novo.exe")!, Energia));
        Assert.True(d.OriginaisNoDisco);
        int n = d.Gravacoes;
        Assert.Empty(Sincronizar(J("conhecido", (Fila, 1), (Energia, 5), (Limite, 60)), J("novo", (Fila, 0), (Energia, 1))));
        Assert.Equal(n, d.Gravacoes);
        Assert.Empty(Sincronizar(J("conhecido", (Fila, 1))));
        Assert.Null(d.Achar("novo.exe"));
        Assert.Equal((1u, false), d.Ler("Conhecido", Energia));
        Assert.Null(d.Ler("Conhecido", Limite));
        Assert.Empty(Sincronizar(J("conhecido")));
        Assert.Equal(antes, d.Foto());
        Assert.False(File.Exists(arquivo));
    }

    [Fact]
    public void Mudanca_feita_por_fora_fica()
    {
        Assert.Empty(Sincronizar(J("conhecido", (Fila, 1)), J("novo", (Fila, 1))));
        d.Perfis["Conhecido"][Fila] = (2, true);
        var criado = d.Achar("novo.exe")!;
        d.Perfis[criado][99] = (4, true);
        Assert.Empty(Sincronizar());
        Assert.Equal((2u, true), d.Ler("Conhecido", Fila));
        Assert.Equal(criado, d.Achar("novo.exe"));
        Assert.Null(d.Ler(criado, Fila));
        Assert.Equal((4u, true), d.Ler(criado, 99));
    }

    [Fact]
    public void Falha_de_um_jogo_nao_derruba_os_outros()
    {
        d.Recusa = "novo.exe";
        Assert.Contains("jogo novo: ", Assert.Single(Sincronizar(J("novo", (Fila, 1)), J("conhecido", (Fila, 1)))));
        Assert.Equal((1u, true), d.Ler("Conhecido", Fila));
        d.Recusa = null;
        Assert.Empty(Sincronizar(J("novo", (Fila, 1)), J("conhecido", (Fila, 1))));
        Assert.Equal((1u, true), d.Ler(d.Achar("novo.exe")!, Fila));
        d.Programas["outro.exe"] = "Conhecido";
        Assert.Contains("mesmo perfil", Assert.Single(Sincronizar(J("conhecido", (Fila, 1)), J("outro", (Fila, 0)))));
        Assert.Empty(Sincronizar());
        Assert.Equal((3u, true), d.Ler("Conhecido", Fila));
    }

    [Fact]
    public void Perfil_novo_do_driver_para_o_jogo_recebe_os_ajustes_no_lugar_do_criado()
    {
        Assert.Empty(Sincronizar(J("novo", (Fila, 1))));
        var criado = d.Achar("novo.exe")!;
        d.Perfis["Do driver"] = new(); d.Programas["novo.exe"] = "Do driver";
        Assert.Empty(Sincronizar(J("novo", (Fila, 1))));
        Assert.False(d.Perfis.ContainsKey(criado));
        Assert.Equal((1u, true), d.Ler("Do driver", Fila));
    }

    [Fact]
    public void Sem_original_garantido_nada_e_gravado()
    {
        Directory.CreateDirectory(arquivo);
        try { Assert.NotEmpty(Sincronizar(J("conhecido", (Fila, 1)))); } finally { Directory.Delete(arquivo); }
        Assert.Equal(0, d.Gravacoes);
        File.WriteAllText(arquivo, "[ cortado");
        Assert.Contains("indisponíveis", Assert.Single(Sincronizar(J("conhecido", (Fila, 1)))));
        Assert.Empty(Sincronizar(J("conhecido", (Fila, 1))));
    }

    [Fact]
    public void Queda_no_meio_da_troca_de_valor_ainda_volta_ao_original()
    {
        Assert.Empty(Sincronizar(J("conhecido", (Fila, 1))));
        d.Recusa = "Conhecido";
        Assert.Single(Sincronizar(J("conhecido", (Fila, 0))));
        d.Recusa = null;
        Assert.Empty(Sincronizar());
        Assert.Equal((3u, true), d.Ler("Conhecido", Fila));
    }

    [Fact]
    public void Jogo_leva_os_ajustes_do_perfil_com_os_proprios_por_cima()
    {
        var c = Padroes.Config(Enumerable.Empty<VentoinhaPlaca>(), Enumerable.Empty<SaidaLuzPlaca>(), Fabricante.Nvidia);
        c.Perfis.First(p => p.Nome == "Desempenho").Graficos!.LimiteQuadros = 75;
        c.Jogos.Lista.Add(new PerfilJogo { Nome = "A", Executavel = "a.exe", Graficos = new Ajustes3D { Vsync = "sempre-desligado" } });
        c.Jogos.Lista.Add(new PerfilJogo { Nome = "B", Executavel = "b.exe", LimiteQuadros = 90 });
        c.Jogos.Lista.Add(new PerfilJogo { Nome = "C", Executavel = "c.exe", Perfil = "" });
        var globais = new OriginaisDeVideo { Valores = { ["graficos.anisotropica"] = "false", ["graficos.antiLag"] = "#2", ["graficos.limite"] = "97" } };
        var j = JogoNoDriver.De(c);
        Dictionary<uint, uint> V(int i, bool rtss) => DriverNvidia.Valores(j[i], rtss, globais, _ => true);
        var a = V(0, true);
        Assert.Equal(new[] { 1u, 1u, 0x08416747u, 0u, 0u }, new[] { a[Fila], a[Energia], a[AjustesDrs.SincroniaVertical], a[Limite], a[AjustesDrs.FiltroModo] });
        Assert.Equal(90u, V(1, false)[Limite]);
        Assert.Equal(0u, V(1, true)[Limite]);
        Assert.Equal(75u, V(0, false)[Limite]);
        Assert.Empty(V(2, true));
    }

    [Fact]
    public void Ajuste_com_o_jogo_aberto_vem_do_perfil_dele_e_o_campo_vazio_do_original()
    {
        var c = new Config();
        c.Jogos.Global = new() { AntiLag = true, LimiteQuadros = 60 };
        c.Perfis.Add(new() { Nome = "Rápido", Areas = new() { "graficos" }, Graficos = new() { ModoEnergia = "maximo" } });
        var originais = new OriginaisDeVideo();
        originais.Guardar("graficos.antiLag", "false");
        originais.Guardar("graficos.limite", "0");
        originais.Guardar("graficos.anisotropicaNivel", "8");
        originais.Guardar("graficos.suavizacaoNivel", "4");
        originais.Guardar("graficos.vsync", "#7");
        var com = AjustesGraficos.ComJogoAberto(c, new() { Perfil = "Rápido", Graficos = new() { Fsr = true } }, () => originais);
        Assert.Equal((false, "maximo", 0, 8, "4", null, true), (com.AntiLag, com.ModoEnergia, com.LimiteQuadros, com.AnisotropicaNivel, com.SuavizacaoNivel, com.Vsync, com.Fsr));
        var sem = AjustesGraficos.ComJogoAberto(c, new() { Graficos = new() { AntiLag = false } }, () => throw new InvalidOperationException());
        Assert.Equal((false, 60), (sem.AntiLag, sem.LimiteQuadros));
    }
}
