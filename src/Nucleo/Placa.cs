using System.Text.Json.Serialization;

namespace SetupHub.Nucleo;

public sealed class Placa
{
    public string Nome { get; set; } = "";
    public Fabricante Fabricante { get; set; }
    public string Modelo { get; set; } = "";
    // Como a biblioteca de sensores mostra o chip; o controle de ventoinhas só existe para chip com tradutor no serviço.
    public string Chip { get; set; } = "";
    public List<VentoinhaPlaca> Ventoinhas { get; set; } = new();
    public TemperaturasPlaca Temperaturas { get; set; } = new();
    public LuzPlaca? Luz { get; set; }
    [JsonIgnore] public List<SaidaLuzPlaca> SaidasLuz => Luz?.Saidas ?? new();
}

public sealed class VentoinhaPlaca
{
    // "cpu" e "bomba" nunca param; "bomba" fica fora dos níveis.
    public string Id { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Conector { get; set; } = "";
    // Índice no chip, o mesmo da biblioteca de sensores.
    public int Saida { get; set; }
}

// Nome do sensor no chip; vazio quando o chip não diz qual temperatura é qual.
public sealed class TemperaturasPlaca
{
    public string? Sistema { get; set; }
    public string? Vrm { get; set; }
    public string? Chipset { get; set; }
    public string? Soquete { get; set; }
}

public sealed class LuzPlaca
{
    public string Controlador { get; set; } = "";
    public string Usb { get; set; } = "";
    public List<SaidaLuzPlaca> Saidas { get; set; } = new();
}

public sealed class SaidaLuzPlaca
{
    public string Id { get; set; } = "";
    public string Nome { get; set; } = "";
    // rgb: fita de 12 V, uma cor por vez; argb: fita endereçável de 5 V; combinado: conector de fita e ventoinha juntos.
    public string Tipo { get; set; } = "argb";
    public int Area { get; set; }
    // Porta das fitas de segunda geração, que recebem o efeito por um relatório próprio.
    public int? Porta { get; set; }
    public int Leds { get; set; } = 30;
}
