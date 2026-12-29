namespace SetupHub.Nucleo;

// Em disco porque o driver mantém o valor gravado entre uma abertura da janela e outra: lido de novo, ele passaria por original.
public sealed class OriginaisDeVideo
{
    public string Placa { get; set; } = "";
    public Dictionary<string, string> Valores { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore] public bool Mudou { get; private set; }

    public bool Tem(string chave) => Valores.ContainsKey(chave);
    public void Guardar(string chave, string valor) { if (Valores.TryAdd(chave, valor)) Mudou = true; }
    public void Tirar(string chave) { if (Valores.Remove(chave)) Mudou = true; }
    public void TirarGrupo(string prefixo) { foreach (var k in Valores.Keys.Where(k => k.StartsWith(prefixo, StringComparison.Ordinal)).ToList()) Tirar(k); }

    public void Aplicar(List<string> falhas, string chave, string nome, string? desejado, Func<string?> ler, Func<string, int> gravar, string? fabrica = null)
    {
        bool volta = desejado is null;
        if (volta && !Tem(chave)) return;
        var atual = ler();
        if (atual is null)
        {
            if (!volta && desejado != "false") falhas.Add($"{nome} (a placa não aceita este ajuste)");
            return;
        }
        var valor = desejado ?? Valores[chave];
        if (atual == valor)
        {
            if (volta) Tirar(chave);
            else if (fabrica is not null && fabrica != valor) Guardar(chave, fabrica);
            return;
        }
        int r = gravar(valor);
        if (r is < 0 or > 2 || ler() != valor) { falhas.Add($"{nome} ({MotivoDoDriver(r)})"); return; }
        if (volta) Tirar(chave); else Guardar(chave, fabrica ?? atual);
    }

    // O original vai para o disco antes de o valor novo ir para a placa: uma queda entre os dois faria o valor novo passar por original.
    public static List<string> AplicarComGarantia(string arquivo, string placa, IReadOnlyList<(string Chave, string Nome, string? Desejado, string? Neutro, Func<string?> Ler, Func<string, int> Gravar)> ajustes)
    {
        var falhas = new List<string>();
        if (ajustes.Count == 0) return falhas;
        OriginaisDeVideo originais;
        try
        {
            try { originais = File.Exists(arquivo) ? Json.DeTexto<OriginaisDeVideo>(File.ReadAllText(arquivo)) ?? new() : new(); }
            catch (System.Text.Json.JsonException)
            {
                File.Delete(arquivo);
                originais = new OriginaisDeVideo { Placa = placa };
                foreach (var a in ajustes)
                    if (a.Neutro is not null) originais.Guardar(a.Chave, a.Neutro);
                    else falhas.Add($"{a.Nome}: o valor original guardado se perdeu, e o que está na placa agora passa a valer como original");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            falhas.Add($"{string.Join(", ", ajustes.Select(a => a.Nome))}: os valores originais guardados não puderam ser lidos ({e.Message}), e nada foi gravado");
            return falhas;
        }
        if (originais.Placa != placa) originais = new OriginaisDeVideo { Placa = placa };
        foreach (var a in ajustes)
        {
            try
            {
                originais.Aplicar(falhas, a.Chave, a.Nome, a.Desejado, a.Ler, v =>
                {
                    if (a.Desejado is not null && !originais.Tem(a.Chave)) originais.Guardar(a.Chave, a.Ler() ?? throw new ErroSetupHub("o valor original não foi lido"));
                    originais.Gravar(arquivo);
                    return a.Gravar(v);
                });
                originais.Gravar(arquivo);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or ErroSetupHub) { falhas.Add($"{a.Nome}: o valor original não ficou guardado ({e.Message})"); }
        }
        return falhas;
    }

    // Códigos de ADLX_RESULT; 1 e 2 também são sucesso.
    public static string MotivoDoDriver(int r) => r switch
    {
        0 or 1 or 2 => "o driver aceitou, mas não aplicou",
        3 => "o driver recusou a mudança",
        4 => "o driver não aceita este valor",
        12 => "a placa não aceita este ajuste",
        13 or 15 => "a placa de vídeo está ocupada no momento",
        _ => $"o driver respondeu com o código {r}",
    };

    public static OriginaisDeVideo Ler(string arquivo, string placa)
    {
        try
        {
            if (File.Exists(arquivo) && Json.DeTexto<OriginaisDeVideo>(File.ReadAllText(arquivo)) is { } o && o.Placa == placa) return o;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
        return new OriginaisDeVideo { Placa = placa };
    }

    public void Gravar(string arquivo)
    {
        if (!Mudou) return;
        ArquivoInteiro.Gravar(arquivo, Json.Texto(this, true));
        Mudou = false;
    }
}
