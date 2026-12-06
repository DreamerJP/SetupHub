using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace SetupHub.Servico.Hardware;

// O que o driver NVIDIA informa pela biblioteca NVML, que acompanha o driver. Só leitura: as funções de ajuste
// aparecem apenas como presentes ou ausentes, para saber o que o driver instalado permite.
static unsafe class LeituraNvidia
{
    static readonly string[] Bibliotecas =
    {
        "nvml.dll",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvml.dll"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvml.dll"),
    };

    static readonly string[] FuncoesDeAjuste =
    {
        "nvmlDeviceSetPowerManagementLimit", "nvmlDeviceSetGpcClkVfOffset", "nvmlDeviceSetMemClkVfOffset",
        "nvmlDeviceSetFanSpeed_v2", "nvmlDeviceSetDefaultFanSpeed_v2", "nvmlDeviceSetFanControlPolicy",
        "nvmlDeviceSetGpuLockedClocks", "nvmlDeviceSetMemoryLockedClocks", "nvmlDeviceSetTemperatureThreshold",
    };

    const int Sucesso = 0, NaoSuportado = 3;

    public static void Escrever(Utf8JsonWriter w)
    {
        IntPtr lib = IntPtr.Zero;
        foreach (var b in Bibliotecas) if (NativeLibrary.TryLoad(b, out lib)) break;
        w.WriteStartObject();
        if (lib == IntPtr.Zero)
        {
            w.WriteString("situacao", "biblioteca NVML do driver NVIDIA não encontrada");
            w.WriteEndObject();
            return;
        }
        try
        {
            IntPtr F(string nome) => NativeLibrary.TryGetExport(lib, nome, out var p) ? p : IntPtr.Zero;
            var iniciar = (delegate* unmanaged<int>)F("nvmlInit_v2");
            var encerrar = (delegate* unmanaged<int>)F("nvmlShutdown");
            if (iniciar == null) { w.WriteString("situacao", "a NVML do driver não tem a função de início"); return; }
            int r = iniciar();
            if (r != Sucesso) { w.WriteString("situacao", $"a NVML não iniciou (código {r})"); return; }
            try { Placas(w, F); }
            finally { if (encerrar != null) encerrar(); }
        }
        catch (Exception e) { w.WriteString("erro", e.Message); }
        finally
        {
            w.WriteEndObject();
            NativeLibrary.Free(lib);
        }
    }

    static void Placas(Utf8JsonWriter w, Func<string, IntPtr> F)
    {
        w.WriteString("driver", Texto(F("nvmlSystemGetDriverVersion"), null));
        w.WriteStartArray("funcoesDeAjusteNoDriver");
        foreach (var f in FuncoesDeAjuste) if (F(f) != IntPtr.Zero) w.WriteStringValue(f);
        w.WriteEndArray();

        var contar = (delegate* unmanaged<uint*, int>)F("nvmlDeviceGetCount_v2");
        var pegar = (delegate* unmanaged<uint, IntPtr*, int>)F("nvmlDeviceGetHandleByIndex_v2");
        uint n = 0;
        if (contar == null || pegar == null || contar(&n) != Sucesso) { w.WriteString("situacao", "a NVML não listou as placas"); return; }
        w.WriteStartArray("placas");
        for (uint i = 0; i < n; i++)
        {
            IntPtr d;
            if (pegar(i, &d) != Sucesso) continue;
            w.WriteStartObject();
            w.WriteString("nome", Texto(F("nvmlDeviceGetName"), d));
            w.WriteString("vbios", Texto(F("nvmlDeviceGetVbiosVersion"), d));
            Pci(w, F, d);
            Um(w, F, "nvmlDeviceGetPowerUsage", d, "consumoAtualMw");
            Um(w, F, "nvmlDeviceGetPowerManagementLimit", d, "limiteEnergiaAtualMw");
            Um(w, F, "nvmlDeviceGetPowerManagementDefaultLimit", d, "limiteEnergiaPadraoMw");
            Um(w, F, "nvmlDeviceGetEnforcedPowerLimit", d, "limiteEnergiaEmVigorMw");
            Dois(w, F, "nvmlDeviceGetPowerManagementLimitConstraints", d, "faixaLimiteEnergiaMw");
            Tipo(w, F, "nvmlDeviceGetTemperature", d, 0, "temperaturaNucleo");
            foreach (var (tipo, nome) in new[] { (0, "temperaturaDesliga"), (1, "temperaturaReduzClock"), (2, "temperaturaMaximaMemoria"), (3, "temperaturaMaximaNucleo") })
                Tipo(w, F, "nvmlDeviceGetTemperatureThreshold", d, tipo, nome);
            foreach (var (tipo, nome) in new[] { (0, "Nucleo"), (2, "Memoria") })
            {
                Tipo(w, F, "nvmlDeviceGetClockInfo", d, tipo, "clock" + nome + "AtualMhz");
                Tipo(w, F, "nvmlDeviceGetMaxClockInfo", d, tipo, "clock" + nome + "MaximoMhz");
            }
            Assinado(w, F, "nvmlDeviceGetGpcClkVfOffset", d, "deslocamentoClockNucleoMhz");
            DoisAssinados(w, F, "nvmlDeviceGetGpcClkMinMaxVfOffset", d, "faixaDeslocamentoClockNucleoMhz");
            Assinado(w, F, "nvmlDeviceGetMemClkVfOffset", d, "deslocamentoClockMemoriaMhz");
            DoisAssinados(w, F, "nvmlDeviceGetMemClkMinMaxVfOffset", d, "faixaDeslocamentoClockMemoriaMhz");
            Assinado(w, F, "nvmlDeviceGetPerformanceState", d, "estadoDesempenho");
            Ventoinhas(w, F, d);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    static void Ventoinhas(Utf8JsonWriter w, Func<string, IntPtr> F, IntPtr d)
    {
        uint n = 0;
        var contar = (delegate* unmanaged<IntPtr, uint*, int>)F("nvmlDeviceGetNumFans");
        int r = contar == null ? -1 : contar(d, &n);
        if (r != Sucesso) { w.WriteString("ventoinhas", Falha(r)); return; }
        Dois(w, F, "nvmlDeviceGetMinMaxFanSpeed", d, "faixaVentoinhaPorcento");
        var velocidade = (delegate* unmanaged<IntPtr, uint, uint*, int>)F("nvmlDeviceGetFanSpeed_v2");
        var alvo = (delegate* unmanaged<IntPtr, uint, uint*, int>)F("nvmlDeviceGetTargetFanSpeed");
        var politica = (delegate* unmanaged<IntPtr, uint, uint*, int>)F("nvmlDeviceGetFanControlPolicy_v2");
        w.WriteStartArray("ventoinhas");
        for (uint i = 0; i < n; i++)
        {
            w.WriteStartObject();
            uint v = 0;
            r = velocidade == null ? -1 : velocidade(d, i, &v);
            if (r == Sucesso) w.WriteNumber("porcento", v); else w.WriteString("porcento", Falha(r));
            r = alvo == null ? -1 : alvo(d, i, &v);
            if (r == Sucesso) w.WriteNumber("alvoPorcento", v); else w.WriteString("alvoPorcento", Falha(r));
            r = politica == null ? -1 : politica(d, i, &v);
            if (r == Sucesso) w.WriteString("controle", v == 0 ? "automático" : "manual"); else w.WriteString("controle", Falha(r));
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    // O identificador do subsistema diz o fabricante da placa (ASUS, MSI, Gigabyte etc.), além do modelo do chip.
    static void Pci(Utf8JsonWriter w, Func<string, IntPtr> F, IntPtr d)
    {
        var ler = (delegate* unmanaged<IntPtr, byte*, int>)F("nvmlDeviceGetPciInfo_v3");
        var b = stackalloc byte[68];
        int r = ler == null ? -1 : ler(d, b);
        if (r != Sucesso) { w.WriteString("pci", Falha(r)); return; }
        w.WriteString("pciDispositivo", $"{*(uint*)(b + 28):X8}");
        w.WriteString("pciSubsistema", $"{*(uint*)(b + 32):X8}");
    }

    static string Texto(IntPtr funcao, IntPtr? d)
    {
        if (funcao == IntPtr.Zero) return Falha(-1);
        var b = stackalloc byte[96];
        int r = d is IntPtr placa
            ? ((delegate* unmanaged<IntPtr, byte*, uint, int>)funcao)(placa, b, 96)
            : ((delegate* unmanaged<byte*, uint, int>)funcao)(b, 96);
        return r == Sucesso ? Marshal.PtrToStringUTF8((IntPtr)b) ?? "" : Falha(r);
    }

    static void Um(Utf8JsonWriter w, Func<string, IntPtr> F, string funcao, IntPtr d, string nome)
    {
        var f = (delegate* unmanaged<IntPtr, uint*, int>)F(funcao);
        uint v = 0;
        int r = f == null ? -1 : f(d, &v);
        if (r == Sucesso) w.WriteNumber(nome, v); else w.WriteString(nome, Falha(r));
    }

    static void Assinado(Utf8JsonWriter w, Func<string, IntPtr> F, string funcao, IntPtr d, string nome)
    {
        var f = (delegate* unmanaged<IntPtr, int*, int>)F(funcao);
        int v = 0;
        int r = f == null ? -1 : f(d, &v);
        if (r == Sucesso) w.WriteNumber(nome, v); else w.WriteString(nome, Falha(r));
    }

    static void Tipo(Utf8JsonWriter w, Func<string, IntPtr> F, string funcao, IntPtr d, int tipo, string nome)
    {
        var f = (delegate* unmanaged<IntPtr, int, uint*, int>)F(funcao);
        uint v = 0;
        int r = f == null ? -1 : f(d, tipo, &v);
        if (r == Sucesso) w.WriteNumber(nome, v); else w.WriteString(nome, Falha(r));
    }

    static void Dois(Utf8JsonWriter w, Func<string, IntPtr> F, string funcao, IntPtr d, string nome)
    {
        var f = (delegate* unmanaged<IntPtr, uint*, uint*, int>)F(funcao);
        uint a = 0, b = 0;
        int r = f == null ? -1 : f(d, &a, &b);
        if (r == Sucesso) w.WriteString(nome, $"{a} a {b}"); else w.WriteString(nome, Falha(r));
    }

    static void DoisAssinados(Utf8JsonWriter w, Func<string, IntPtr> F, string funcao, IntPtr d, string nome)
    {
        var f = (delegate* unmanaged<IntPtr, int*, int*, int>)F(funcao);
        int a = 0, b = 0;
        int r = f == null ? -1 : f(d, &a, &b);
        if (r == Sucesso) w.WriteString(nome, $"{a} a {b}"); else w.WriteString(nome, Falha(r));
    }

    static string Falha(int r) => r switch
    {
        -1 => "função ausente neste driver",
        NaoSuportado => "não suportado por esta placa",
        4 => "sem permissão",
        _ => $"não informado (código {r})",
    };
}
