using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.Processadores;

sealed class ProcessadorSemAjustes : IProcessador
{
    public ProcessadorSemAjustes(string motivo) { Motivo = motivo; }

    public bool Disponivel => false;
    public string Motivo { get; }
    public bool Lido => false;
    public int Nucleos => 0;
    public ConfigProcessador Inicial { get; } = new();
    public List<int?> CoInicial { get; } = new();
    public ConfigProcessador Gravado { get; } = new();
    public bool? SmtAoReiniciar { get; set; }
    public (ConfigProcessador cfg, List<int?> co)? PartidaGuardada { get; set; }
    public HashSet<string> Recusados { get; } = new();
    public event Action<string>? Recusou { add { } remove { } }

    public Task LerFaixas(Faixas f) { IProcessador.Marcar(f, Motivo); return Task.CompletedTask; }
    public Task<List<string>> Aplicar(ConfigProcessador alvo) => Task.FromResult(new List<string> { "processador: " + Motivo });
    public Task<bool> CoNucleo(int nucleo, int valor) => throw new ErroSetupHub("Processador: " + Motivo);
    public Task<List<int?>> LerCo() => throw new ErroSetupHub("Processador: " + Motivo);
    public Task<(string perfil, List<string> tempos)?> LerMemoria() => Task.FromResult<(string, List<string>)?>(null);
}
