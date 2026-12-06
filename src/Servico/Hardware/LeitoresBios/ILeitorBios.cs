using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.LeitoresBios;

interface ILeitorBios
{
    Task<List<OpcaoBios>> Ler(CancellationToken ct = default);
    // O texto exportado é interpretado de novo a cada partida: a leitura guardada não fica presa a uma interpretação antiga.
    List<OpcaoBios> Interpretar(string[] linhas);
}

static class LeitorBiosPorFabricante
{
    public static ILeitorBios? Para(PecasPc p) => p.Bios.Fabricante switch
    {
        Fabricante.Ami => new LeitorBiosAmi(p),
        Fabricante.Insyde => null,
        Fabricante.Phoenix => null,
        _ => null,
    };
}
