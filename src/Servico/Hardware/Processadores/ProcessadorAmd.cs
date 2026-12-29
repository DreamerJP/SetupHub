using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.Processadores;

// A ferramenta do kit leva 0,7 s por chamada: só roda em ajuste ou consulta, nunca no ciclo de leitura.
sealed partial class ProcessadorAmd : IProcessador
{
    public const string Kit = @"C:\Program Files\AMD\RyzenMasterSDK\AMDRyzenMasterCLI\bin-prebuilt\AMDRyzenMasterCLI.exe";
    readonly string? ferramenta;
    public string? Motivo { get; }
    public bool Disponivel => ferramenta is not null;
    readonly SemaphoreSlim fila = new(1, 1);
    public ConfigProcessador Inicial { get; private set; } = new();
    public bool Lido { get; private set; }
    public ConfigProcessador Gravado { get; private set; } = new();
    public bool? SmtAoReiniciar { get; set; }
    bool? smtEmUso;
    public (ConfigProcessador cfg, List<int?> co)? PartidaGuardada { get; set; }
    public int Nucleos { get; private set; }
    public List<int?> CoInicial { get; private set; } = new();
    public HashSet<string> Recusados { get; } = new();
    public event Action<string>? Recusou;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public ProcessadorAmd()
    {
        ferramenta = File.Exists(Kit) ? Kit : null;
        if (ferramenta is null) Motivo = "o kit AMD Ryzen Master SDK não está instalado";
    }

    async Task<string> Chamar(params string[] args)
    {
        if (ferramenta is null) throw new ErroSetupHub("Processador: " + Motivo);
        await fila.WaitAsync();
        try
        {
            var psi = new ProcessStartInfo(ferramenta)
            {
                WorkingDirectory = Path.GetDirectoryName(ferramenta)!,
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            // A ferramenta acha o driver por esta variável, criada pelo instalador do kit; serviço aberto antes dele só a enxerga depois de reiniciar o Windows.
            psi.Environment["AMDRMSDKPATH"] = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ferramenta)!, "..", "..")) + Path.DirectorySeparatorChar;
            psi.ArgumentList.Add("--api");
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi) ?? throw new ErroSetupHub("A ferramenta do kit da AMD não abriu.");
            var saida = p.StandardOutput.ReadToEndAsync();
            var erro = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(30000)) { try { p.Kill(true); } catch { } throw new ErroSetupHub("A ferramenta do kit da AMD não respondeu em 30 s."); }
            await Task.WhenAll(saida, erro);
            return saida.Result.Replace("\r", "");
        }
        finally { fila.Release(); }
    }

    static int? Inteiro(double? v) => v is double d ? (int)Math.Round(d) : null;

    static double? Palavra(string texto, string rotulo)
    {
        foreach (var linha in texto.Split('\n'))
        {
            var p = System.Text.RegularExpressions.Regex.Match(linha, $@"\b{rotulo}\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!p.Success) continue;
            var m = NumeroRegex().Match(linha, p.Index + p.Length);
            if (m.Success && double.TryParse(m.Value, NumberStyles.Float, Inv, out var v)) return v;
        }
        return null;
    }

    // Valor depois da linha de pontos: "GetPMTableData ..... PPT Current Limit : 300.000000 W".
    static double? Numero(string texto, string rotulo)
    {
        foreach (var linha in texto.Split('\n'))
        {
            int i = linha.IndexOf(rotulo, StringComparison.Ordinal);
            if (i < 0) continue;
            var m = NumeroRegex().Match(linha, i + rotulo.Length);
            if (m.Success && double.TryParse(m.Value, NumberStyles.Float, Inv, out var v)) return v;
        }
        return null;
    }

    static string Resultado(string texto, string api)
    {
        foreach (var linha in texto.Split('\n'))
            if (linha.StartsWith(api, StringComparison.Ordinal))
            {
                int p = linha.LastIndexOf("..", StringComparison.Ordinal);
                return p >= 0 ? linha[(p + 2)..].Trim().TrimStart('.').Trim() : linha[api.Length..].Trim();
            }
        return texto.Trim();
    }

    static bool Falhou(string r) => r.Contains("Failure", StringComparison.OrdinalIgnoreCase) || r.Contains("Unsupported", StringComparison.OrdinalIgnoreCase)
        || r.Contains("Invalid", StringComparison.OrdinalIgnoreCase) || r.Contains("not implemented", StringComparison.OrdinalIgnoreCase) || r.Contains("Deprecated", StringComparison.OrdinalIgnoreCase)
        || r.Contains("Error", StringComparison.OrdinalIgnoreCase) || r.Contains("not supported", StringComparison.OrdinalIgnoreCase);

    const string Bloqueado = "o kit da AMD não permite alterar este valor neste PC";

    // Motivo nulo: faixa lida e gravável.
    async Task<(double min, double max, double passo, string? motivo)> MinMax(int parametro, string semFaixa)
    {
        try
        {
            var r = await Chamar("GetMinMaxStepBuffer", parametro.ToString(Inv));
            if (r.Contains("IsWritable = No", StringComparison.Ordinal)) return (0, 0, 1, Bloqueado);
            // O nome do comando ("GetMinMaxStepBuffer") também contém Min e Max: só vale a palavra solta.
            var mn = Palavra(r, "Min"); var mx = Palavra(r, "Max"); var st = Palavra(r, "Step");
            if (mn is not null && mn == mx) Registro.Aviso($"Kit da AMD, faixa {parametro} sem largura: " + Regex.Replace(r, @"\s+", " ").Trim());
            if (mn is null || mx is null || mx < mn) return (0, 0, 1, semFaixa);
            return (mn.Value, mx.Value, st is > 0 ? st.Value : 1, null);
        }
        catch (Exception e) { return (0, 0, 1, semFaixa + ": " + e.Message); }
    }

    public async Task LerFaixas(Faixas f)
    {
        if (!Disponivel) { IProcessador.Marcar(f, Motivo!); return; }
        try
        {
            var tabela = await Chamar("GetPMTableData");
            // Sem PBO o kit recusa Curve Optimizer e escala do PBO, mesmo informando faixa para eles.
            bool comPbo = Resultado(await Chamar("IsPBOSupported"), "IsPBOSupported").Contains("Yes");
            const string semPbo = "o PBO não é aceito neste processador ou nesta placa";
            var co = await Chamar("GetCurveOptimizerStatus");
            var nucleos = Numero(await Chamar("GetCoreCount"), "GetCoreCount");
            Nucleos = (int)(nucleos ?? 0);
            f.Nucleos = Nucleos;
            var pbo = Resultado(await Chamar("GetPBOScalarStatus"), "GetPBOScalarStatus");
            var eco = Resultado(await Chamar("GetEcoModeStatus"), "GetEcoModeStatus");
            var jogo = Resultado(await Chamar("GetGamingMode"), "GetGamingMode");
            var smtDisp = Resultado(await Chamar("IsSMTToggleAvailable"), "IsSMTToggleAvailable");
            var smt = Resultado(await Chamar("IsSMTEnabled"), "IsSMTEnabled");
            smtEmUso = smt.Contains("Yes") ? true : smt.Contains("No") ? false : null;
            if (SmtAoReiniciar == smtEmUso) SmtAoReiniciar = null;
            var park = Resultado(await Chamar("GetCorePark"), "GetCorePark");

            double? pptFab = Numero(tabela, "PPT Fused Limit"), pptAtual = Numero(tabela, "PPT Current Limit");
            double? tdcFab = Numero(tabela, "TDC Fused Limit"), tdcAtual = Numero(tabela, "TDC Current Limit");
            double? edcFab = Numero(tabela, "EDC Fused Limit"), edcAtual = Numero(tabela, "EDC Current Limit");
            double? htc = Numero(tabela, "cHTC Current Limit");
            double? fmaxFab = Numero(tabela, "CCLK Fmax Fused Value"), fmaxAtual = Numero(tabela, "CCLK Fmax Current Value");

            // O kit responde em mW e mA.
            var mmPpt = await MinMax(53, "o kit não informou a faixa do PPT");
            var mmTdc = await MinMax(52, "o kit não informou a faixa do TDC");
            var mmEdc = await MinMax(51, "o kit não informou a faixa do EDC");
            var mmCo = comPbo ? await MinMax(63, "o kit não informou a faixa do Curve Optimizer") : (0d, 0d, 1d, (string?)semPbo);
            var mmHtc = await MinMax(82, "o kit não informou a faixa do limite de temperatura");
            var mmFmax = await MinMax(65, "o kit não informou a faixa do clock máximo");
            var mmPark = await MinMax(12, "o kit não informou a faixa do estacionamento");
            static Faixa Montar((double min, double max, double passo, string? motivo) mm, double div, double? padrao, double? atual, string unidade) => mm.motivo is not null
                ? new Faixa { Disponivel = false, Motivo = mm.motivo, Unidade = unidade, Padrao = padrao, Atual = atual }
                : new Faixa { Min = Math.Round(mm.min / div), Max = Math.Round(mm.max / div), Passo = Math.Max(1, Math.Round(mm.passo / div)), Padrao = padrao, Atual = atual, Unidade = unidade };
            // Acima do limite de fábrica é PBO: sem ele a faixa termina no de fábrica.
            Faixa Teto(Faixa x, double? fabrica)
            {
                if (!comPbo && x.Disponivel && fabrica is double v) x.Max = Math.Max(x.Min, Math.Min(x.Max, v));
                return x;
            }
            f.Campos["processador.ppt"] = Teto(Montar(mmPpt, 1000, pptFab, pptAtual, "W"), pptFab);
            // Modo Eco da AMD no AM5: 65 W de TDP, 88 W de PPT; quem já sai de fábrica nesse limite desce para 45 W, 61 W de PPT.
            var ppt = f.Campos["processador.ppt"];
            f.Campos["processador.pptEco"] = ppt.Disponivel
                ? new Faixa { Atual = Math.Clamp(pptFab is double pf && pf <= 88 ? 61 : 88, ppt.Min, ppt.Max), Unidade = "W" }
                : new Faixa { Disponivel = false, Motivo = ppt.Motivo, Unidade = "W" };
            f.Campos["processador.tdc"] = Teto(Montar(mmTdc, 1000, tdcFab, tdcAtual, "A"), tdcFab);
            f.Campos["processador.edc"] = Teto(Montar(mmEdc, 1000, edcFab, edcAtual, "A"), edcFab);
            var fco = Montar(mmCo, 1, 0, CoTodos(co), "");
            // O kit aceita até -255, valor que não sobe estável em nenhum Zen 5: a faixa útil é de -50 a +30.
            if (fco.Disponivel) { fco.Min = Math.Max(fco.Min, -50); fco.Max = Math.Min(fco.Max, 30); }
            f.Campos["processador.coTodos"] = fco;
            // O kit não informa o limite de fábrica à parte: ele é o fim da faixa aceita ou, sem faixa, o que está em uso.
            f.Campos["processador.limiteTemperatura"] = Montar(mmHtc, 1, mmHtc.motivo is null ? mmHtc.max : htc, htc, "°C");
            f.Campos["processador.fmaxDeslocamento"] = Teto(Montar(mmFmax, 1, 0, fmaxAtual - fmaxFab, "MHz"), 0);
            f.Campos["processador.fmax"] = new Faixa { Disponivel = fmaxAtual is > 0, Motivo = "o kit não informou o clock máximo", Padrao = fmaxFab, Atual = fmaxAtual, Unidade = "MHz" };
            f.Campos["processador.nucleosEstacionados"] = Montar(mmPark, 1, 0, Numero(park, ""), "núcleos");
            f.Campos["processador.pboEscala"] = new Faixa { Disponivel = comPbo && !Falhou(pbo), Motivo = comPbo ? "o kit não aceita a escala do PBO nesta máquina" : semPbo, Atual = pbo.Contains("Enable") ? 1 : 0 };
            f.Campos["processador.eco"] = new Faixa { Disponivel = !Falhou(eco) && eco.Contains("supported? : Yes"), Motivo = "o modo Eco não é aceito por este processador pelo kit", Atual = eco.Contains("Enabled") ? 1 : 0 };
            f.Campos["processador.x3dJogo"] = new Faixa { Disponivel = !Falhou(jogo), Motivo = "o kit não aceita o X3D Gaming Mode nesta máquina", Atual = jogo.Contains("Enabled") ? 1 : 0 };
            f.Campos["processador.smt"] = new Faixa { Disponivel = smtDisp.Contains("Yes"), Motivo = "o kit não aceita ligar e desligar o SMT", Atual = smtEmUso is bool ligado ? ligado ? 1 : 0 : null, AoReiniciar = SmtAoReiniciar is bool novo ? novo ? 1 : 0 : null };
            foreach (var k in new[] { "processador.pboEscala", "processador.eco", "processador.x3dJogo", "processador.smt" })
                if (f.Campos[k].Disponivel) f.Campos[k].Motivo = null;
            f.Campos["processador.ajustes"] = new Faixa();
            f.OpcoesProcessador = f.Campos.Where(kv => kv.Key.StartsWith("processador.") && kv.Key != "processador.ajustes" && kv.Value.Disponivel).Select(kv => kv.Key[12..]).ToList();

            var agora = new ConfigProcessador
            {
                Ppt = Inteiro(pptAtual), Tdc = Inteiro(tdcAtual), Edc = Inteiro(edcAtual), LimiteTemperatura = Inteiro(htc),
                CoTodos = CoTodos(co), FmaxDeslocamento = fmaxAtual is not null && fmaxFab is not null ? (int)(fmaxAtual - fmaxFab) : null,
                PboEscala = f.Campos["processador.pboEscala"].Disponivel ? pbo.Contains("Enable") : null,
            };
            var coAgora = CoPorNucleo(co, Nucleos);
            if (PartidaGuardada is { } pg)
            {
                // Mesma sessão do Windows: o que está no processador agora foi gravado pelo SetupHub, não é de fábrica.
                Inicial = Json.Copia(pg.cfg);
                CoInicial = pg.co.ToList();
                Gravado = agora;
                Gravado.CoNucleos = coAgora;
            }
            else { Inicial = agora; CoInicial = coAgora; }
            Lido = true;
            if (!f.AreasLidas.Contains("processador")) f.AreasLidas.Add("processador");
            Registro.Info($"Processador: PPT {pptAtual:0} W (fábrica {pptFab:0}), TDC {tdcAtual:0} A, EDC {edcAtual:0} A, Curve Optimizer {(CoTodos(co) is int c0 ? c0.ToString(Inv) : "desligado")}, {Nucleos} núcleos.");
        }
        catch (Exception e)
        {
            IProcessador.Marcar(f, "o kit da AMD não respondeu: " + e.Message);
            Registro.Erro("Leitura das faixas do processador", e);
        }
    }

    public async Task<(string perfil, List<string> tempos)?> LerMemoria()
    {
        if (!Disponivel) return null;
        var clk = await Chamar("GetCurrentMemClock");
        var tempos = new List<string>();
        foreach (var (api, nome) in new[] { ("GetMemCtrlTcl", "CL"), ("GetMemCtrlTrcdrd", "tRCD"), ("GetMemCtrlTrp", "tRP"), ("GetMemCtrlTras", "tRAS") })
        {
            var m = Regex.Match(await Chamar(api), @"\.\.\s*(\d+)\s*$", RegexOptions.Multiline);
            if (m.Success) tempos.Add($"{nome} {m.Groups[1].Value}");
        }
        var mhz = Regex.Match(clk, @"([\d.]+)\s*MHz");
        var perfil = mhz.Success && double.TryParse(mhz.Groups[1].Value, NumberStyles.Float, Inv, out var f) ? $"{f * 2:0} MT/s" : "";
        return (perfil, tempos);
    }

    // Saída do kit: "All Core Mode, PSM Offset Value : -5", "... All PSM values are zero" ou "PSM Offset of Core  3 :... -12" por núcleo.
    static int? CoTodos(string status)
    {
        if (status.Contains("All PSM values are zero", StringComparison.OrdinalIgnoreCase)) return 0;
        var m = CoRegex().Match(status);
        return status.Contains("All Core", StringComparison.OrdinalIgnoreCase) && m.Success ? int.Parse(m.Groups[1].Value, Inv) : null;
    }

    static List<int?> CoPorNucleo(string status, int n)
    {
        var r = new List<int?>();
        var todos = CoTodos(status);
        if (todos is not null) { for (int i = 0; i < n; i++) r.Add(todos); return r; }
        for (int i = 0; i < n; i++) r.Add(null);
        foreach (Match m in CoNucleoRegex().Matches(status))
        {
            int i = int.Parse(m.Groups[1].Value, Inv);
            if (i >= 0 && i < n) r[i] = int.Parse(m.Groups[2].Value, Inv);
        }
        return r;
    }

    // Nulo devolve o valor que a BIOS deixou ao ligar.
    public async Task<List<string>> Aplicar(ConfigProcessador alvo)
    {
        var falhas = new List<string>();
        if (!Disponivel) { falhas.Add("processador: " + Motivo); return falhas; }
        async Task Passo(string nome, Func<Task<bool>> f)
        {
            try { if (!await f()) falhas.Add(nome); else Registro.Info($"Processador: {nome} gravado e conferido."); }
            catch (Exception e) { falhas.Add($"{nome} ({e.Message})"); }
        }

        int? Valor(int? desejado, int? inicial) => desejado ?? inicial;

        if (Valor(alvo.Ppt, Inicial.Ppt) is int ppt && ppt != (Gravado.Ppt ?? Inicial.Ppt))
            await Passo($"limite PPT {ppt} W", async () => { await Chamar("SetPPTLimit", ppt.ToString(Inv)); var v = Numero(await Chamar("GetPMTableData"), "PPT Current Limit"); bool ok = v is not null && Math.Abs(v.Value - ppt) < 1.5; if (ok) Gravado.Ppt = ppt; return ok; });
        if (Valor(alvo.Tdc, Inicial.Tdc) is int tdc && tdc != (Gravado.Tdc ?? Inicial.Tdc))
            await Passo($"limite TDC {tdc} A", async () => { await Chamar("SetTDCLimit", tdc.ToString(Inv)); var v = Numero(await Chamar("GetPMTableData"), "TDC Current Limit"); bool ok = v is not null && Math.Abs(v.Value - tdc) < 1.5; if (ok) Gravado.Tdc = tdc; return ok; });
        if (Valor(alvo.Edc, Inicial.Edc) is int edc && edc != (Gravado.Edc ?? Inicial.Edc))
            await Passo($"limite EDC {edc} A", async () => { await Chamar("SetEDCLimit", edc.ToString(Inv)); var v = Numero(await Chamar("GetPMTableData"), "EDC Current Limit"); bool ok = v is not null && Math.Abs(v.Value - edc) < 1.5; if (ok) Gravado.Edc = edc; return ok; });
        if (Valor(alvo.LimiteTemperatura, Inicial.LimiteTemperatura) is int htc && htc != (Gravado.LimiteTemperatura ?? Inicial.LimiteTemperatura))
            await Passo($"limite de temperatura {htc} °C", async () => { await Chamar("SetcHTCLimit", htc.ToString(Inv)); var v = Numero(await Chamar("GetPMTableData"), "cHTC Current Limit"); bool ok = v is not null && Math.Abs(v.Value - htc) < 1.5; if (ok) Gravado.LimiteTemperatura = htc; return ok; });
        if (!Recusados.Contains("fmaxDeslocamento") && Valor(alvo.FmaxDeslocamento, Inicial.FmaxDeslocamento) is int fm && fm != (Gravado.FmaxDeslocamento ?? Inicial.FmaxDeslocamento))
            await Passo("clock máximo", async () =>
            {
                var r = Resultado(await Chamar("SetAutoOverClockCPU", fm.ToString(Inv)), "SetAutoOverClockCPU");
                if (Falhou(r))
                {
                    // Só "Unsupported Function" vale como recusa permanente; as outras falhas podem ser passageiras.
                    if (r.Contains("Unsupported", StringComparison.OrdinalIgnoreCase) && Recusados.Add("fmaxDeslocamento")) Recusou?.Invoke("fmaxDeslocamento");
                    throw new ErroSetupHub("o kit da AMD respondeu: " + (r.Length > 0 ? r : "nada"));
                }
                Gravado.FmaxDeslocamento = fm;
                return true;
            });
        if ((alvo.PboEscala ?? Inicial.PboEscala) is bool pbo && pbo != (Gravado.PboEscala ?? Inicial.PboEscala))
            await Passo("escala do PBO", async () => { await Chamar("EnableDisablePBOScalar", pbo ? "1" : "0"); var r = Resultado(await Chamar("GetPBOScalarStatus"), "GetPBOScalarStatus"); bool ok = r.Contains(pbo ? "Enable" : "Disable"); if (ok) Gravado.PboEscala = pbo; return ok; });

        // Curve Optimizer: por núcleo quando há valor próprio em algum núcleo, senão o de todos.
        var desejadoCo = new List<int?>();
        for (int i = 0; i < Nucleos; i++) desejadoCo.Add(i < alvo.CoNucleos.Count && alvo.CoNucleos[i] is int v ? v : alvo.CoTodos ?? (i < CoInicial.Count ? CoInicial[i] : null));
        var gravadoCo = new List<int?>();
        for (int i = 0; i < Nucleos; i++) gravadoCo.Add(i < Gravado.CoNucleos.Count && Gravado.CoNucleos[i] is int g ? g : i < CoInicial.Count ? CoInicial[i] : null);
        if (Nucleos > 0 && !desejadoCo.SequenceEqual(gravadoCo))
        {
            await Passo("Curve Optimizer", async () =>
            {
                if (desejadoCo.All(x => x == desejadoCo[0]) && desejadoCo[0] is int todos)
                    await Chamar("SetCurveOptimizerForAllCores", todos.ToString(Inv));
                else
                    for (int i = 0; i < Nucleos; i++)
                        if (desejadoCo[i] is int v && v != gravadoCo[i]) await Chamar("SetCurveOptimizerForEachCore", "0", i.ToString(Inv), v.ToString(Inv));
                var lido = CoPorNucleo(await Chamar("GetCurveOptimizerStatus"), Nucleos);
                bool ok = lido.Count == Nucleos && Enumerable.Range(0, Nucleos).All(i => desejadoCo[i] is null || lido[i] == desejadoCo[i]);
                if (ok) Gravado.CoNucleos = desejadoCo.ToList();
                return ok;
            });
        }
        // O kit só grava o contrário do que está em uso: mudança já à espera do reinício não tem como ser desfeita antes dele.
        if (alvo.Smt is bool smt && smt != smtEmUso && SmtAoReiniciar is null)
            await Passo("SMT", async () =>
            {
                var r = Resultado(await Chamar("EnableDisableSMT", smt ? "1" : "0"), "EnableDisableSMT");
                if (!r.Contains("Reboot", StringComparison.OrdinalIgnoreCase)) throw new ErroSetupHub("o kit da AMD respondeu: " + (r.Length > 0 ? r : "nada"));
                SmtAoReiniciar = smt;
                return true;
            });
        if (alvo.X3dJogo is bool x3 && x3 != Gravado.X3dJogo)
            await Passo("X3D Gaming Mode", async () => { var r = Resultado(await Chamar("SetGamingMode", x3 ? "1" : "0"), "SetGamingMode"); bool ok = !Falhou(r); if (ok) Gravado.X3dJogo = x3; return ok; });
        if (alvo.Eco is bool eco && eco != Gravado.Eco)
            await Passo("modo Eco", async () => { var r = Resultado(await Chamar("SetEcoMode", eco ? "1" : "0"), "SetEcoMode"); bool ok = !Falhou(r); if (ok) Gravado.Eco = eco; return ok; });
        if (Valor(alvo.NucleosEstacionados, 0) is int park && park != (Gravado.NucleosEstacionados ?? 0))
            await Passo("estacionamento de núcleos", async () => { var r = Resultado(await Chamar("SetCorePark", park.ToString(Inv)), "SetCorePark"); bool ok = !Falhou(r); if (ok) Gravado.NucleosEstacionados = park; return ok; });
        return falhas;
    }

    public async Task<bool> CoNucleo(int nucleo, int valor)
    {
        await Chamar("SetCurveOptimizerForEachCore", "0", nucleo.ToString(Inv), valor.ToString(Inv));
        var lido = CoPorNucleo(await Chamar("GetCurveOptimizerStatus"), Nucleos);
        bool ok = nucleo < lido.Count && lido[nucleo] == valor;
        if (ok)
        {
            while (Gravado.CoNucleos.Count < Nucleos) Gravado.CoNucleos.Add(Gravado.CoNucleos.Count < CoInicial.Count ? CoInicial[Gravado.CoNucleos.Count] : null);
            Gravado.CoNucleos[nucleo] = valor;
        }
        return ok;
    }

    public async Task<List<int?>> LerCo() => CoPorNucleo(await Chamar("GetCurveOptimizerStatus"), Nucleos);

    [GeneratedRegex(@"-?\d+(\.\d+)?")] private static partial Regex NumeroRegex();
    [GeneratedRegex(@"Offset Value\s*:\s*(-?\d+)")] private static partial Regex CoRegex();
    [GeneratedRegex(@"PSM Offset of Core\s+(\d+)\s*:\.*\s*(-?\d+)")] private static partial Regex CoNucleoRegex();
}
