using SetupHub.Nucleo;

namespace SetupHub.Janela.Agente.PlacasDeVideo;

sealed class PlacaDeVideoSemAjustes : IPlacaDeVideo
{
    public PlacaDeVideoSemAjustes(string motivo) { Motivo = motivo; }

    public string Motivo { get; }
    public bool Abrir() => false;
    public void Ler(LeituraGpu g) { }
    public double? Fps() => null;
    public void Faixas(Faixas f) => IPlacaDeVideo.Marcar(f, Motivo);
    // Sem falha: perfis e padrões guardam valores de placa de vídeo para qualquer placa, e aqui eles só ficam sem efeito.
    // Mudança pedida de propósito já é recusada antes, na conferência da configuração.
    public List<string> AplicarGpu(ConfigPlacaDeVideo alvo) => new();
    public List<string> AplicarVentoinha(VentoinhaGpu v) => new();
    public List<string> Aplicar3D(Ajustes3D alvo) => new();
    // A taxa de atualização vai pelo Windows, fora daqui.
    public List<string> AplicarTelas(ConfigTelas c) => new();
    public bool VoltarFabrica() => false;
    public bool LimparCache() => false;
    public List<AjusteTela> LerTelas() => new();
    public void Dispose() { }
}
