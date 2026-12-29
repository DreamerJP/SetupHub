using System.Globalization;

namespace SetupHub.Nucleo;

// Identificadores de NvApiDriverSettings.h. O "Ultra" da baixa latência, a nitidez e a escala de imagem da NVIDIA não têm identificador público.
public sealed class AjustesDrs(Func<uint, uint?> ler, Func<uint, uint, int> gravar) : IDriverGrafico
{
    public const uint QuadrosNaFila = 0x007BA09E, ModoDeEnergia = 0x1057EB71, SincroniaVertical = 0x00A879CF,
        FiltroModo = 0x10D2BB16, FiltroNivel = 0x101E61A9, LimiteDeQuadros = 0x10835002;
    public const int MenorLimite = 20;
    const uint FiltroSemNivel = 1;
    const int LimiteSemValor = 60, FiltroMaximo = 16;
    const int NaoAceita = 12, ValorInvalido = 4;

    public static readonly Dictionary<string, (uint Id, (string Texto, uint Valor)[] Valores)> Opcoes = new()
    {
        ["antiLag"] = (QuadrosNaFila, new[] { ("false", 0u), ("true", 1u) }),
        ["modoEnergia"] = (ModoDeEnergia, new[] { ("normal", 5u), ("adaptativo", 0u), ("maximo", 1u) }),
        ["vsync"] = (SincroniaVertical, new[] { ("sempre-desligado", 0x08416747u), ("desligado-salvo-app", 0x60925292u), ("sempre-ligado", 0x47814940u) }),
        ["anisotropica"] = (FiltroModo, new[] { ("false", 0u), ("true", 1u) }),
    };

    public string? Ler(string campo)
    {
        if (campo == "anisotropicaNivel") return ler(FiltroNivel) is uint n ? Num(n) : null;
        if (!Opcoes.TryGetValue(campo, out var o) || ler(o.Id) is not uint v) return null;
        // Valor escolhido fora do SetupHub e sem nome aqui: guardado como número, para voltar igual.
        return o.Valores.FirstOrDefault(x => x.Valor == v).Texto ?? "#" + Num(v);
    }

    public int Gravar(string campo, string valor)
    {
        if (campo == "anisotropicaNivel") return gravar(FiltroNivel, uint.Parse(valor, CultureInfo.InvariantCulture));
        if (!Opcoes.TryGetValue(campo, out var o)) return NaoAceita;
        uint v;
        if (valor.StartsWith('#')) v = uint.Parse(valor.AsSpan(1), CultureInfo.InvariantCulture);
        else if (o.Valores.Any(x => x.Texto == valor)) v = o.Valores.First(x => x.Texto == valor).Valor;
        else return ValorInvalido;
        int r = gravar(o.Id, v);
        if (r == 0 && campo == "anisotropica" && valor == "false") r = gravar(FiltroNivel, FiltroSemNivel);
        return r;
    }

    // O limite de quadros é um número só, em que zero desliga: separado em ligado e valor, o original se perderia ao desligar.
    public List<string> Aplicar(Ajustes3D pedido, OriginaisDeVideo originais)
    {
        var resto = Json.Copia(pedido);
        resto.Frtc = null; resto.FrtcFps = null;
        var falhas = AjustesGraficos.Aplicar(this, resto, originais).Select(x => x.Replace(AjustesGraficos.Recurso("antiLag").Nome, "baixa latência")).ToList();
        var limite = pedido.Frtc switch { true => Num((uint)(pedido.FrtcFps ?? LimiteSemValor)), false => "0", _ => null };
        originais.Aplicar(falhas, "graficos.limite", AjustesGraficos.Recurso("frtc").Nome, limite,
            () => ler(LimiteDeQuadros) is uint q ? Num(q) : null, v => gravar(LimiteDeQuadros, uint.Parse(v, CultureInfo.InvariantCulture)));
        return falhas;
    }

    static uint? Numero(string campo, string valor) => valor.StartsWith('#') ? uint.Parse(valor.AsSpan(1), CultureInfo.InvariantCulture)
        : Opcoes[campo].Valores.Where(x => x.Texto == valor).Select(x => (uint?)x.Valor).FirstOrDefault();

    public static Dictionary<uint, uint> Numeros(Ajustes3D a)
    {
        var r = new Dictionary<uint, uint>();
        foreach (var (campo, valor) in AjustesGraficos.Valores(a))
            if (Opcoes.TryGetValue(campo, out var o) && Numero(campo, valor) is uint v) r[o.Id] = v;
        if (a.Anisotropica == true) r[FiltroNivel] = (uint)(a.AnisotropicaNivel ?? FiltroMaximo);
        if (a.Frtc is bool limite) r[LimiteDeQuadros] = limite ? (uint)(a.FrtcFps ?? LimiteSemValor) : 0;
        return r;
    }

    // Os valores que o perfil global tinha antes do SetupHub, dos ajustes que ele mudou.
    public static Dictionary<uint, uint> Originais(OriginaisDeVideo originais)
    {
        var r = new Dictionary<uint, uint>();
        foreach (var (campo, o) in Opcoes)
            if (originais.Valores.TryGetValue("graficos." + campo, out var valor) && Numero(campo, valor) is uint v) r[o.Id] = v;
        if (originais.Valores.TryGetValue("graficos.anisotropicaNivel", out var nivel)) r[FiltroNivel] = uint.Parse(nivel, CultureInfo.InvariantCulture);
        if (originais.Valores.TryGetValue("graficos.limite", out var fps)) r[LimiteDeQuadros] = uint.Parse(fps, CultureInfo.InvariantCulture);
        return r;
    }

    static string Num(uint v) => v.ToString(CultureInfo.InvariantCulture);
}
