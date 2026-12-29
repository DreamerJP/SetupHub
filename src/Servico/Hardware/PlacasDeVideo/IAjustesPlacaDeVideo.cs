using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.PlacasDeVideo;

// Ajustes da placa de vídeo que o driver só aceita de administrador e por isso rodam no serviço. Os que o driver
// aceita na conta do usuário ficam com a janela (Janela/Agente/PlacasDeVideo).
interface IAjustesPlacaDeVideo : IDisposable
{
    bool Pronto { get; }
    string? Motivo { get; }
    void Abrir();
    bool Responde();
    void Faixas(Faixas f);
    List<string> AplicarGpu(ConfigPlacaDeVideo alvo);
    string? Ventoinha(VentoinhaGpu v);
    // O driver pode voltar ao padrão sozinho (reinstalação, recarga): confere e reaplica o último pedido.
    void Conferir();
    List<string> Devolver();
}

static class AjustesPlacaDeVideoPorFabricante
{
    public static IAjustesPlacaDeVideo? Para(Peca placa) => placa.Fabricante switch
    {
        Fabricante.Nvidia => new AjustesNvidia { Placa = placa.Modelo },
        // AMD: todos os ajustes pela janela, na sessão do usuário.
        Fabricante.Amd => null,
        Fabricante.Intel => null,
        _ => null,
    };
}
