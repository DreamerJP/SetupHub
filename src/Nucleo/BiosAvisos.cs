namespace SetupHub.Nucleo;

// Só o que, na BIOS, atrapalha o SetupHub: com tudo normal a lista sai vazia.
public static class BiosAvisos
{
    const StringComparison Sem = StringComparison.OrdinalIgnoreCase;

    sealed record Aviso(string Opcao, Func<string, bool> Atrapalha, string Texto);

    // As opções têm o nome que cada fabricante dá na própria BIOS.
    static IEnumerable<Aviso> DaPlaca(Fabricante f) => f switch
    {
        Fabricante.Msi => new[]
        {
            new Aviso("MSI Driver Utility Installer", v => v.StartsWith("Enable", Sem), "Instalador automático da MSI ligado: a placa instala pelo Windows o utilitário da MSI, que oferece o MSI Center."),
            new Aviso("Game Boost", v => !v.Equals("Auto", Sem) && !v.StartsWith("Disable", Sem), "Game Boost ligado: a BIOS faz overclock automático, que vira o padrão do processador no SetupHub."),
        },
        Fabricante.Asus => Array.Empty<Aviso>(),
        Fabricante.Gigabyte => Array.Empty<Aviso>(),
        Fabricante.AsRock => Array.Empty<Aviso>(),
        _ => Array.Empty<Aviso>(),
    };

    static IEnumerable<Aviso> DoProcessador(Fabricante f) => f switch
    {
        Fabricante.Amd => new[]
        {
            new Aviso("Global C-state Control", v => v.StartsWith("Disable", Sem), "Estados de descanso do processador desligados: os planos Economia e Equilibrado economizam bem menos."),
        },
        Fabricante.Intel => Array.Empty<Aviso>(),
        _ => Array.Empty<Aviso>(),
    };

    static IEnumerable<Aviso> Para(PecasPc p) => DaPlaca(p.PlacaMae.Fabricante).Concat(DoProcessador(p.Processador.Fabricante));

    public static bool Afeta(string nome, PecasPc p) => Para(p).Any(a => nome.Trim().Equals(a.Opcao, Sem));

    static bool Mudada(OpcaoBios o) => o.Padrao.Length > 0 && !o.Padrao.Equals(o.Valor, Sem);

    // A BIOS repete o mesmo ajuste em vários menus; entre as cópias, a mudada é a que o usuário mexeu.
    static string? Valor(List<OpcaoBios> ops, string nome)
    {
        var l = ops.Where(o => o.Nome.Trim().Equals(nome, Sem)).ToList();
        return (l.FirstOrDefault(Mudada) ?? l.FirstOrDefault())?.Valor;
    }

    public static List<string> Lista(List<OpcaoBios> ops, PecasPc p) =>
        Para(p).Where(a => Valor(ops, a.Opcao) is string v && a.Atrapalha(v)).Select(a => a.Texto).ToList();
}
