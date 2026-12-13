using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.ChipsVentoinha;

interface IChipVentoinhas
{
    bool Pronto { get; }
    string? Motivo { get; }
    IReadOnlyCollection<string> Saidas { get; }
    void Abrir();
    // guardados: o chip ainda tinha o que o SetupHub gravou antes de uma queda, e os valores vieram do disco.
    (Dictionary<string, string> bios, bool guardados) ValoresDaBios(GuardaVentoinhas g);
    Dictionary<string, string> Marca(IEnumerable<string> assumidas);
    List<string> Gravar(IReadOnlyDictionary<string, int> porcentagens);
    List<string> Devolver(IEnumerable<string> ids, IReadOnlyDictionary<string, string> bios);
}

// Escolhido pelo chip que o arquivo da placa indica; sem tradutor as ventoinhas ficam só em leitura.
static class ChipPorModelo
{
    public static IChipVentoinhas? Para(Placa p, Sensores s) => p.Chip switch
    {
        ChipNct6687.Nome => new ChipNct6687(s, p.Ventoinhas),
        ChipNct6798.Nome => new ChipNct6798(s, p.Ventoinhas),
        _ => null,
    };
}
