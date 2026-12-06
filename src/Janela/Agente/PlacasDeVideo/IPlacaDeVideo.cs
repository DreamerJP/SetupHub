using SetupHub.Nucleo;

namespace SetupHub.Janela.Agente.PlacasDeVideo;

// Pelo driver do fabricante, na sessão do usuário; as leituras de temperatura e consumo vêm do serviço para qualquer placa.
interface IPlacaDeVideo : IDisposable
{
    string? Motivo { get; }
    bool Abrir();
    void Ler(LeituraGpu g);
    double? Fps();
    void Faixas(Faixas f);
    List<string> AplicarGpu(ConfigPlacaDeVideo alvo);
    List<string> AplicarVentoinha(VentoinhaGpu v);
    List<string> Aplicar3D(Ajustes3D alvo);
    List<string> AplicarTelas(ConfigTelas c);
    bool VoltarFabrica();
    bool LimparCache();
    List<AjusteTela> LerTelas();

    static readonly string[] Campos =
    {
        "placaDeVideo.clockMin", "placaDeVideo.clockMax", "placaDeVideo.tensao", "placaDeVideo.limiteEnergia", "placaDeVideo.clockMemoria", "placaDeVideo.memoriaRapida",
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
        Fabricante.Nvidia => new PlacaDeVideoSemAjustes("os ajustes de placa de vídeo NVIDIA ainda não têm suporte"),
        Fabricante.Intel => new PlacaDeVideoSemAjustes("os ajustes de placa de vídeo Intel ainda não têm suporte"),
        _ => new PlacaDeVideoSemAjustes("o fabricante da placa de vídeo não foi reconhecido"),
    };
}
