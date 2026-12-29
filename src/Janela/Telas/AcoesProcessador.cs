using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

static class AcoesProcessador
{
    public static readonly (string Id, string Nome, string Efeito)[] Modos = { ("eco", "Eco", "Menor temperatura e ruído"), ("padrao", "Padrão", "Limites de fábrica"), ("maximo", "Máximo", "Limite da placa-mãe") };

    static Faixa? Ppt(Faixas? fx) => fx?.Campos.GetValueOrDefault("processador.ppt") is { Disponivel: true } f ? f : null;

    // Nulo quando o processador não informa ou não aceita.
    public static double? Limite(string modo, Faixas? fx) => Ppt(fx) is not { } f ? null : modo switch
    {
        "eco" => Padroes.Eco(fx),
        "maximo" => f.Max > (f.Padrao ?? f.Max) ? f.Max : null,
        _ => f.Padrao,
    };

    public static bool TemEscolha(Faixas? fx) => Ppt(fx) is not null && (Limite("eco", fx) ?? Limite("maximo", fx)) is not null;

    public static string? Ativo() => Padroes.ModoPpt(App.Lig.Config?.Processador.Ppt, App.Lig.Faixas);

    public static Task Aplicar(string modo)
    {
        int? ppt = modo == "padrao" ? null : (int?)Limite(modo, App.Lig.Faixas);
        return Tela.Gravar(c => { c.Processador.Ppt = ppt; c.Processador.Tdc = null; c.Processador.Edc = null; }, modo == "padrao" ? "Processador nos limites de fábrica." : $"Limite de consumo em {ppt} W.");
    }
}
