using SetupHub.Nucleo;

namespace SetupHub.Janela.Agente.PlacasDeVideo;

// Pelo driver do fabricante, na sessão do usuário; as leituras de temperatura e consumo vêm do serviço para qualquer placa.
interface IPlacaDeVideo : IDisposable
{
    string? Motivo { get; }
    bool Abrir();
    bool Reabrir() => true;
    bool DesligaLimiteNaoPedido => true;
    void Ler(LeituraGpu g);
    double? Fps();
    void Faixas(Faixas f);
    List<string> AplicarGpu(ConfigPlacaDeVideo alvo);
    List<string> AplicarVentoinha(VentoinhaGpu v);
    List<string> Aplicar3D(Ajustes3D alvo);
    // Só na placa cujo driver lê os ajustes ao abrir o programa.
    List<string> AplicarJogos(List<JogoNoDriver> jogos, int? limiteGeral, bool rivaTuner) => new();
    List<string> AplicarTelas(ConfigTelas c);
    bool VoltarFabrica();
    bool LimparCache();
    List<AjusteTela> LerTelas();
    string? CriarResolucao(string tela, int largura, int altura, int hz) => SemResolucoes;
    string? ExcluirResolucao(string tela, int largura, int altura, int hz) => SemResolucoes;
    const string SemResolucoes = "criar resoluções ainda não tem suporte para esta placa de vídeo";

    static readonly string[] Campos =
    {
        "placaDeVideo.modo", "placaDeVideo.clockMin", "placaDeVideo.clockMax", "placaDeVideo.tensao", "placaDeVideo.limiteEnergia", "placaDeVideo.clockMemoria", "placaDeVideo.temperaturaAlvo", "placaDeVideo.memoriaRapida",
        "ventoinhas.gpu.velocidade", "ventoinhas.gpu.temperatura", "ventoinhas.gpu.paradaEmRepouso", "ventoinhas.gpu.ruidoMinimo",
    };

    // "placaDeVideo.ajustes" diz à janela se a área inteira existe; os demais travam campo a campo.
    static void Marcar(Faixas f, string motivo)
    {
        f.Campos["placaDeVideo.ajustes"] = new Nucleo.Faixa { Disponivel = false, Motivo = motivo };
        foreach (var k in Campos) f.Campos[k] = new Nucleo.Faixa { Disponivel = false, Motivo = motivo };
    }
}

static class PlacaDeVideoPorFabricante
{
    public static IPlacaDeVideo Para(Peca placa) => placa.Fabricante switch
    {
        Fabricante.Amd => new PlacaDeVideoAmd(),
        Fabricante.Nvidia => new PlacaDeVideoNvidia(),
        Fabricante.Intel => new PlacaDeVideoSemAjustes("os ajustes de placa de vídeo Intel ainda não têm suporte"),
        _ => new PlacaDeVideoSemAjustes("o fabricante da placa de vídeo não foi reconhecido"),
    };
}
