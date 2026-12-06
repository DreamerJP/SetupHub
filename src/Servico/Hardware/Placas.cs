using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware;

static class Placas
{
    public static Placa Escolher(Peca placaMae)
    {
        var p = Catalogo().FirstOrDefault(c => c.Fabricante == placaMae.Fabricante && c.Modelo.Equals(placaMae.Modelo, StringComparison.OrdinalIgnoreCase));
        return p ?? new Placa { Nome = placaMae.Modelo, Fabricante = placaMae.Fabricante, Modelo = placaMae.Modelo };
    }

    public static void CompletarPelosSensores(Placa p, Sensores s)
    {
        if (p.Chip.Length > 0 || s.Chip is null) return;
        p.Chip = s.Chip.Name;
        p.Ventoinhas = s.SaidasDeVentoinha().Select((indice, n) => new VentoinhaPlaca { Id = $"fan{n + 1}", Nome = $"Ventoinha {n + 1}", Saida = indice }).ToList();
    }

    static IEnumerable<Placa> Catalogo()
    {
        var montagem = typeof(Placas).Assembly;
        foreach (var nome in montagem.GetManifestResourceNames().Where(n => n.StartsWith("Placas.", StringComparison.Ordinal)))
        {
            Placa? p = null;
            try
            {
                using var leitor = new StreamReader(montagem.GetManifestResourceStream(nome)!);
                p = Json.DeTexto<Placa>(leitor.ReadToEnd());
            }
            catch (Exception e) { Registro.Erro($"Arquivo de placa {nome}", e); }
            if (p is not null) yield return p;
        }
    }
}
