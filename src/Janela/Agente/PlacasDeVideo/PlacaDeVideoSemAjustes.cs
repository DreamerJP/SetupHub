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
    public List<string> AplicarGpu(ConfigPlacaDeVideo alvo) => Falha(alvo, new ConfigPlacaDeVideo());
    public List<string> AplicarVentoinha(VentoinhaGpu v) => Falha(v, new VentoinhaGpu());
    public List<string> Aplicar3D(Ajustes3D alvo) => Falha(alvo, new Ajustes3D());
    // A taxa de atualização vai pelo Windows, fora daqui.
    public List<string> AplicarTelas(ConfigTelas c) =>
        Falha(c.Lista.Select(t => { var x = Json.Copia(t); x.Id = ""; x.Nome = ""; x.Hz = null; return x; }).ToList(), c.Lista.Select(_ => new AjusteTela()).ToList());
    public bool VoltarFabrica() => false;
    public bool LimparCache() => false;
    public List<AjusteTela> LerTelas() => new();
    public void Dispose() { }

    // Pedido sem nenhum valor não é falha: nada havia para aplicar.
    List<string> Falha<T>(T pedido, T vazio) => Json.Texto(pedido) == Json.Texto(vazio) ? new() : new() { "placa de vídeo: " + Motivo };
}
