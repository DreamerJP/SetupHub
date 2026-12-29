using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class TrocaAutomaticaTestes
{
    readonly Config c = Padroes.Config(Enumerable.Empty<VentoinhaPlaca>(), Enumerable.Empty<SaidaLuzPlaca>());
    readonly HashSet<string> abertos = new(StringComparer.OrdinalIgnoreCase);
    TrocaEmCurso t = new();
    DateTime agora = new(2026, 1, 10, 12, 0, 0);
    double parado;

    public TrocaAutomaticaTestes()
    {
        c.PerfilAtivo = "Equilibrado";
        c.Jogos.Lista.Add(new() { Nome = "Jogo", Executavel = "jogo.exe" });
    }

    Perfil P(string nome) => c.Perfis.First(p => p.Nome == nome);

    // Uma volta do serviço: decide e, como ele, passa a usar o perfil decidido.
    string? Passo()
    {
        var jogo = c.Jogos.Lista.FirstOrDefault(j => abertos.Contains(j.Executavel));
        var d = TrocaAutomatica.Decidir(c, t, TrocaAutomatica.Presentes(c, jogo, abertos.Contains, parado, agora));
        if (d is not null) c.PerfilAtivo = d.Perfil;
        return d?.Perfil;
    }

    [Fact]
    public void Jogo_entra_no_perfil_padrao_e_volta_ao_fechar()
    {
        Assert.Null(Passo());
        abertos.Add("jogo.exe");
        Assert.Equal("Desempenho", Passo());
        Assert.Null(Passo());
        abertos.Clear();
        Assert.Equal("Equilibrado", Passo());
        Assert.Null(Passo());
    }

    [Fact]
    public void PC_desligado_com_o_jogo_aberto_volta_ao_perfil_de_antes()
    {
        abertos.Add("jogo.exe");
        Passo();
        t = Json.DeTexto<TrocaEmCurso>(Json.Texto(t))!;
        abertos.Clear();
        Assert.Equal("Equilibrado", Passo());
    }

    [Fact]
    public void Horario_que_termina_com_jogo_aberto_nao_deixa_o_PC_preso_nele()
    {
        P("Econômico").Horario = "11:00-13:00";
        Assert.Equal("Econômico", Passo());
        abertos.Add("jogo.exe");
        Assert.Equal("Desempenho", Passo());
        agora = agora.AddHours(2);
        Assert.Null(Passo());
        abertos.Clear();
        Assert.Equal("Equilibrado", Passo());
    }

    [Fact]
    public void Horario_que_comeca_com_jogo_aberto_entra_ao_fechar()
    {
        P("Econômico").Horario = "13:00-15:00";
        abertos.Add("jogo.exe");
        Assert.Equal("Desempenho", Passo());
        agora = agora.AddHours(1.5);
        Assert.Null(Passo());
        abertos.Clear();
        Assert.Equal("Econômico", Passo());
        agora = agora.AddHours(2);
        Assert.Equal("Equilibrado", Passo());
    }

    [Fact]
    public void Perfil_escolhido_a_mao_vale_ate_a_causa_acabar()
    {
        P("Econômico").Horario = "11:00-13:00";
        Passo();
        c.PerfilAtivo = "Desempenho";
        Assert.Null(Passo());
        Assert.Null(Passo());
        agora = agora.AddHours(2);
        Assert.Null(Passo());
        Assert.Equal("Desempenho", c.PerfilAtivo);
        agora = agora.AddHours(22);
        Assert.Equal("Econômico", Passo());
        agora = agora.AddHours(2);
        Assert.Equal("Desempenho", Passo());
    }

    [Fact]
    public void Jogo_que_nao_muda_o_perfil_segura_o_que_estiver_valendo()
    {
        c.Jogos.Lista[0].Perfil = "";
        P("Econômico").Horario = "13:00-15:00";
        abertos.Add("jogo.exe");
        Assert.Null(Passo());
        agora = agora.AddHours(1.5);
        Assert.Null(Passo());
        abertos.Clear();
        Assert.Equal("Econômico", Passo());
    }

    [Fact]
    public void PC_parado_entra_sozinho_mas_nunca_com_jogo_aberto()
    {
        P("Econômico").MinutosSemUso = 10;
        parado = 599;
        Assert.Null(Passo());
        parado = 600;
        Assert.Equal("Econômico", Passo());
        parado = 0;
        Assert.Equal("Equilibrado", Passo());
        abertos.Add("jogo.exe");
        parado = 5000;
        Assert.Equal("Desempenho", Passo());
    }

    [Fact]
    public void Perfil_so_de_energia_devolve_a_energia_de_antes()
    {
        c.Perfis.Add(new() { Nome = "Render", Areas = { "energia" }, Energia = new() { Plano = "desempenho" }, Programas = { "render.exe" } });
        P("Equilibrado").Areas.Remove("energia");
        c.Energia.Plano = "economia";
        abertos.Add("render.exe");
        Assert.Equal("Render", Passo());
        abertos.Clear();
        var d = TrocaAutomatica.Decidir(c, t, TrocaAutomatica.Presentes(c, null, abertos.Contains, 0, agora));
        Assert.Equal("Equilibrado", d?.Perfil);
        Assert.Equal(new[] { "energia" }, d!.AreasDeAntes!.Areas);
        Assert.Equal("economia", d.AreasDeAntes.Energia!.Plano);
    }
}
