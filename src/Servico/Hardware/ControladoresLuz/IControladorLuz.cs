using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.ControladoresLuz;

interface IControladorLuz : IDisposable
{
    bool Pronto { get; }
    string? Motivo { get; }
    string? Falha { get; }
    bool Abrir();
    // guardar: fica na memória do controlador e vale com o SetupHub fechado.
    List<string> Gravar(IReadOnlyDictionary<string, EfeitoLuz> finais, bool guardar, bool forcar);
    bool Volume(int geral, int esquerda, int direita);
    // Do programa de luz do próprio fabricante, que desfaz a luz do SetupHub.
    IReadOnlyList<string> ServicosConcorrentes { get; }
    IReadOnlyList<string> ProgramasConcorrentes { get; }
    // Como aparece em Aplicativos instalados do Windows.
    string ProgramaDoFabricante { get; }
}

static class ControladorLuzPorFabricante
{
    public static IControladorLuz? Para(Placa p) => (p.Fabricante, p.Luz) switch
    {
        (Fabricante.Msi, { Controlador: ControladorLuzMsi.Nome } l) => new ControladorLuzMsi(l.Usb, l.Saidas),
        (Fabricante.Asus, _) => null,
        (Fabricante.Gigabyte, _) => null,
        (Fabricante.AsRock, _) => null,
        _ => null,
    };
}
