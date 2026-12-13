using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.PlacasDeVideo;

// Ajustes da placa de vídeo que o driver só aceita de administrador e por isso rodam no serviço. Os que o driver
// aceita na conta do usuário ficam com a janela (Janela/Agente/PlacasDeVideo).
interface IAjustesPlacaDeVideo : IDisposable
{
    bool Pronto { get; }
    string? Motivo { get; }
    void Abrir();
    // Preenche só os campos que este lado aplica, e marca a área como lida quando algum deles vale.
    void Faixas(Faixas f);
    List<string> AplicarGpu(ConfigPlacaDeVideo alvo);
    // Chamado a cada segundo: segue a curva ou devolve a ventoinha ao driver. Devolve a falha atual, se houver.
    string? Ventoinha(VentoinhaGpu v);
    // O driver pode voltar ao padrão sozinho (reinstalação, recarga): confere e reaplica o último pedido.
    void Conferir();
    List<string> Devolver();
}

static class AjustesPlacaDeVideoPorFabricante
{
    public static IAjustesPlacaDeVideo? Para(Peca placa) => placa.Fabricante switch
    {
        Fabricante.Nvidia => new AjustesNvidia(),
        // AMD: todos os ajustes pela janela, na sessão do usuário.
        Fabricante.Amd => null,
        Fabricante.Intel => null,
        _ => null,
    };
}
