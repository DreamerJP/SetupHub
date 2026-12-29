using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.Processadores;

interface IProcessador
{
    bool Disponivel { get; }
    string? Motivo { get; }
    // Gravar antes da primeira leitura não teria para onde voltar: "padrão" ainda não é conhecido.
    bool Lido { get; }
    int Nucleos { get; }
    // O que a BIOS deixou ao ligar: é o que "padrão" devolve.
    ConfigProcessador Inicial { get; }
    List<int?> CoInicial { get; }
    // Vazio no que ainda está como a BIOS deixou.
    ConfigProcessador Gravado { get; }
    // O que a BIOS já tem gravado para a próxima partida; nulo sem mudança à espera. O kit não informa: o serviço guarda.
    bool? SmtAoReiniciar { get; set; }
    (ConfigProcessador cfg, List<int?> co)? PartidaGuardada { get; set; }
    HashSet<string> Recusados { get; }
    event Action<string>? Recusou;
    Task LerFaixas(Faixas f);
    // Nulo devolve o valor que a BIOS deixou ao ligar.
    Task<List<string>> Aplicar(ConfigProcessador alvo);
    Task<bool> CoNucleo(int nucleo, int valor);
    Task<List<int?>> LerCo();
    Task<(string perfil, List<string> tempos)?> LerMemoria();

    static readonly string[] Campos = { "ppt", "pptEco", "tdc", "edc", "coTodos", "limiteTemperatura", "fmaxDeslocamento", "fmax", "nucleosEstacionados", "pboEscala", "eco", "x3dJogo", "smt" };

    // "processador.ajustes" diz à janela se a área inteira existe; os demais travam campo a campo.
    static void Marcar(Faixas f, string motivo)
    {
        f.Campos["processador.ajustes"] = new Faixa { Disponivel = false, Motivo = motivo };
        foreach (var k in Campos) f.Campos["processador." + k] = new Faixa { Disponivel = false, Motivo = motivo };
    }
}

static class ProcessadorPorFabricante
{
    public static IProcessador Para(Peca processador) => processador.Fabricante switch
    {
        Fabricante.Amd => new ProcessadorAmd(),
        Fabricante.Intel => new ProcessadorSemAjustes("os ajustes de processador Intel ainda não têm suporte"),
        _ => new ProcessadorSemAjustes("o fabricante do processador não foi reconhecido"),
    };
}
