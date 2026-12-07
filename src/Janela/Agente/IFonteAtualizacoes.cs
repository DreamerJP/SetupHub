using SetupHub.Nucleo;

namespace SetupHub.Janela.Agente;

interface IFonteAtualizacoes
{
    string Pagina { get; }
    Task<List<Atualizacao>> Buscar(IntPtr janela, string biosInstalada, string dataBios);
}

static class FonteAtualizacoesPorFabricante
{
    public static IFonteAtualizacoes? Para(Peca placaMae) => placaMae.Fabricante switch
    {
        Fabricante.Msi when placaMae.Modelo.Length > 0 => new AtualizacoesMsi(placaMae),
        Fabricante.Asus when placaMae.Modelo.Length > 0 => new AtualizacoesAsus(placaMae),
        Fabricante.Gigabyte => null,
        Fabricante.AsRock => null,
        _ => null,
    };
}
