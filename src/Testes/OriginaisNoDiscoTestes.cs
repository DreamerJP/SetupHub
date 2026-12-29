using System.IO;
using SetupHub.Nucleo;
using Xunit;

namespace SetupHub.Testes;

public sealed class OriginaisNoDiscoTestes : IDisposable
{
    readonly string arquivo = Path.Combine(Path.GetTempPath(), $"setuphub-originais-{Guid.NewGuid():N}.json");
    string? naPlaca = "83";
    int gravacoes;
    string? noDiscoAoGravar;

    public void Dispose() => File.Delete(arquivo);

    List<string> Aplicar(string? pedido, string? neutro = null) => OriginaisDeVideo.AplicarComGarantia(arquivo, "Placa", new (string, string, string?, string?, Func<string?>, Func<string, int>)[]
    {
        ("alvo", "temperatura alvo", pedido, neutro, () => naPlaca, v =>
        {
            gravacoes++;
            noDiscoAoGravar = OriginaisDeVideo.Ler(arquivo, "Placa").Valores.GetValueOrDefault("alvo");
            naPlaca = v;
            return 0;
        }),
    });

    [Fact]
    public void Original_esta_no_disco_antes_da_gravacao_e_volta()
    {
        Assert.Empty(Aplicar("80"));
        Assert.Equal("83", noDiscoAoGravar);
        Assert.Empty(Aplicar("75"));
        Assert.Empty(Aplicar(null));
        Assert.Equal("83", naPlaca);
        Assert.Empty(OriginaisDeVideo.Ler(arquivo, "Placa").Valores);
    }

    [Fact]
    public void Sem_original_garantido_nada_e_gravado()
    {
        naPlaca = null;
        Assert.Single(Aplicar("80"));
        naPlaca = "83";
        Directory.CreateDirectory(arquivo);
        try { Assert.Single(Aplicar("80")); } finally { Directory.Delete(arquivo); }
        Assert.Equal(0, gravacoes);
        Assert.Equal("83", naPlaca);
    }

    [Fact]
    public void Arquivo_ilegivel_volta_ao_neutro_ou_avisa_uma_vez()
    {
        File.WriteAllText(arquivo, "{ cortado");
        Assert.Empty(Aplicar(null, "0"));
        Assert.Equal("0", naPlaca);
        naPlaca = "80";
        File.WriteAllText(arquivo, "{ cortado");
        Assert.Single(Aplicar(null));
        Assert.Empty(Aplicar("75"));
        Assert.Empty(Aplicar(null));
        Assert.Equal("80", naPlaca);
    }
}
