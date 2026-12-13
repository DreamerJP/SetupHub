using SetupHub.Nucleo;

namespace SetupHub.Janela.Agente.PlacasDeVideo;

// Limite de energia e ventoinha da NVIDIA ficam no serviço: o driver só aceita esses ajustes de administrador.
// Por isso esta parte não marca campo nenhum: o serviço preenche os que valem e trava os demais.
sealed class PlacaDeVideoNvidia : IPlacaDeVideo
{
    public string? Motivo => null;
    public bool Abrir() => true;
    public void Ler(LeituraGpu g) { }
    public double? Fps() => null;
    public void Faixas(Faixas f) { }
    public List<string> AplicarGpu(ConfigPlacaDeVideo alvo) => new();
    public List<string> AplicarVentoinha(VentoinhaGpu v) => new();
    public List<string> Aplicar3D(Ajustes3D alvo) => new();
    // A taxa de atualização vai pelo Windows, fora daqui.
    public List<string> AplicarTelas(ConfigTelas c) => new();
    // A volta ao padrão do driver é feita pelo serviço junto com a troca da configuração.
    public bool VoltarFabrica() => true;
    public bool LimparCache() => false;
    public List<AjusteTela> LerTelas() => new();
    public void Dispose() { }
}
