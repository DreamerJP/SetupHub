using System.Globalization;
using System.Runtime.InteropServices;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Agente.PlacasDeVideo;

// Kit ADLX do driver da AMD: chama direto a tabela de funções de cada interface, sem biblioteca intermediária.
sealed unsafe class PlacaDeVideoAmd : IPlacaDeVideo, IDriverGrafico
{
    [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr LoadLibraryA(string f);
    [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr m, string n);
    [DllImport("kernel32")] static extern bool FreeLibrary(IntPtr m);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string f);
    [StructLayout(LayoutKind.Sequential)] struct Faixa { public int Min, Max, Passo; }

    const string Biblioteca = "amdadlx64.dll";
    static bool encerrada;
    IntPtr dll, sys, gpu, tuning, s3d, dsrv, dsrv3, perf, multimidia;
    int s3dVersao;
    IntPtr gfx, vram, fan, power, pronto;
    int gfxVersao, vramVersao, fanVersao, powerVersao;
    readonly object trava = new();
    public bool Aberto { get; private set; }
    public string? Motivo { get; private set; }
    public string NomeGpu { get; private set; } = "";
    public string Driver { get; private set; } = "";
    public int VramMb { get; private set; }

    OriginaisDeVideo originais = new();
    Ajustes3D? pedido3D;
    ConfigTelas? pedidoTelas;
    VentoinhaGpu? pedidoVentoinha;

    static IntPtr Slot(IntPtr o, int i) => Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * IntPtr.Size);
    static int Rel(IntPtr o) => o == IntPtr.Zero ? 0 : ((delegate* unmanaged[Stdcall]<IntPtr, int>)Slot(o, 1))(o);
    static int Qi(IntPtr o, string iid, out IntPtr r)
    {
        IntPtr x = IntPtr.Zero; int res;
        fixed (char* p = iid) res = ((delegate* unmanaged[Stdcall]<IntPtr, char*, IntPtr*, int>)Slot(o, 2))(o, p, &x);
        r = x; return res;
    }
    static int Ptr(IntPtr o, int i, out IntPtr r) { IntPtr x = IntPtr.Zero; int res = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(o, i))(o, &x); r = x; return res; }
    static int PtrDe(IntPtr o, int i, IntPtr arg, out IntPtr r) { IntPtr x = IntPtr.Zero; int res = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)Slot(o, i))(o, arg, &x); r = x; return res; }
    static bool Bool(IntPtr o, int i) { byte b = 0; return o != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, byte*, int>)Slot(o, i))(o, &b) == 0 && b != 0; }
    static bool BoolDe(IntPtr o, int i, IntPtr arg) { byte b = 0; return o != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, byte*, int>)Slot(o, i))(o, arg, &b) == 0 && b != 0; }
    static int SetBool(IntPtr o, int i, bool v) => ((delegate* unmanaged[Stdcall]<IntPtr, byte, int>)Slot(o, i))(o, (byte)(v ? 1 : 0));
    static int? Int(IntPtr o, int i) { int v = 0; return o != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(o, i))(o, &v) == 0 ? v : null; }
    static int SetInt(IntPtr o, int i, int v) => ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Slot(o, i))(o, v);
    static double? Dbl(IntPtr o, int i) { double v = 0; return o != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, double*, int>)Slot(o, i))(o, &v) == 0 ? v : null; }
    static Faixa? Rng(IntPtr o, int i) { Faixa f = default; return o != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, Faixa*, int>)Slot(o, i))(o, &f) == 0 ? f : null; }
    static int Acao(IntPtr o, int i) => ((delegate* unmanaged[Stdcall]<IntPtr, int>)Slot(o, i))(o);
    static uint Tamanho(IntPtr lista) => ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Slot(lista, 3))(lista);
    static int Item(IntPtr lista, int slot, uint i, out IntPtr r) { IntPtr x = IntPtr.Zero; int res = ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Slot(lista, slot))(lista, i, &x); r = x; return res; }
    static string? Texto(IntPtr o, int i) { sbyte* s = null; return o != IntPtr.Zero && ((delegate* unmanaged[Stdcall]<IntPtr, sbyte**, int>)Slot(o, i))(o, &s) == 0 && s != null ? new string(s) : null; }

    public bool Abrir()
    {
        lock (trava)
        {
            if (Aberto) return true;
            try
            {
                if (!SaiuDaMemoria()) { Motivo = "o driver da AMD ainda está usando o kit ADLX"; return false; }
                dll = LoadLibraryA(Biblioteca);
                if (dll == IntPtr.Zero) { Motivo = "o kit ADLX não está instalado (driver da AMD ausente)"; return false; }
                var qv = (delegate* unmanaged[Cdecl]<ulong*, int>)GetProcAddress(dll, "ADLXQueryFullVersion");
                var ini = (delegate* unmanaged[Cdecl]<ulong, IntPtr*, int>)GetProcAddress(dll, "ADLXInitialize");
                ulong ver = 0; qv(&ver);
                IntPtr s = IntPtr.Zero;
                int r = ini(ver, &s);
                if (r != 0 || s == IntPtr.Zero) { Motivo = $"o kit ADLX não iniciou (código {r})"; return false; }
                sys = s;
                if (Ptr(sys, 1, out var lista) != 0 || Tamanho(lista) == 0) { Motivo = "nenhuma placa de vídeo AMD encontrada"; return false; }
                Item(lista, 11, 0, out gpu);
                Rel(lista);
                NomeGpu = Texto(gpu, 7) ?? "";
                VramMb = Total(gpu);
                Ptr(sys, 8, out tuning);
                Ptr(sys, 7, out s3d);
                for (int v = 3; v >= 1 && s3d != IntPtr.Zero && s3dVersao == 0; v--)
                    if (Qi(s3d, "IADLX3DSettingsServices" + v, out var novo) == 0) { Rel(s3d); s3d = novo; s3dVersao = v; }
                if (Qi(sys, "IADLXSystem2", out var sys2) == 0) { Ptr(sys2, 4, out multimidia); Rel(sys2); }
                Ptr(sys, 3, out dsrv);
                if (dsrv != IntPtr.Zero) Qi(dsrv, "IADLXDisplayServices3", out dsrv3);
                Ptr(sys, 9, out perf);
                AbrirAjustes();
                Driver = LerDriver();
                if (originais.Placa != NomeGpu) originais = OriginaisDeVideo.Ler(Caminhos.OriginaisDeVideo, NomeGpu);
                Aberto = true;
                Motivo = null;
                return true;
            }
            catch (Exception e) { Motivo = "falha no kit ADLX: " + e.Message; return false; }
        }
    }

    // Iniciar o ADLX de novo sem que a biblioteca tenha saído da memória derruba o processo, e FreeLibrary não a tira enquanto outra parte do driver a segura.
    static bool SaiuDaMemoria()
    {
        for (int espera = 0; encerrada; espera += 20)
        {
            if (GetModuleHandleW(Biblioteca) == IntPtr.Zero) encerrada = false;
            else if (espera >= 2000) return false;
            else Thread.Sleep(20);
        }
        return true;
    }

    static int Total(IntPtr g) { uint v = 0; return ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Slot(g, 11))(g, &v) == 0 ? (int)v : 0; }

    string LerDriver()
    {
        try
        {
            using var classe = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(AdaptadoresVideo.ChaveClasse);
            if (classe is null) return "";
            var presentes = AdaptadoresVideo.Presentes();
            foreach (var sub in classe.GetSubKeyNames())
            {
                if (presentes?.Contains(sub) == false) continue;
                using var k = classe.OpenSubKey(sub);
                if (k?.GetValue("DriverDesc")?.ToString() != NomeGpu) continue;
                var pacote = k.GetValue("RadeonSoftwareVersion")?.ToString();
                var driver = k.GetValue("DriverVersion")?.ToString();
                return string.IsNullOrEmpty(pacote) ? driver ?? "" : $"{pacote} ({driver})";
            }
        }
        catch (Exception e) { RegistroJanela.Erro("Versão do driver da placa de vídeo", e); }
        return "";
    }

    void AbrirAjustes()
    {
        if (tuning == IntPtr.Zero) return;
        if (BoolDe(tuning, 7, gpu) && PtrDe(tuning, 13, gpu, out var pr) == 0)
        {
            Qi(pr, "IADLXGPUPresetTuning", out pronto);
            Rel(pr);
        }
        if (BoolDe(tuning, 8, gpu) && PtrDe(tuning, 14, gpu, out var g) == 0)
        {
            if (Qi(g, "IADLXManualGraphicsTuning2_1", out gfx) == 0) gfxVersao = 21;
            else if (Qi(g, "IADLXManualGraphicsTuning2", out gfx) == 0) gfxVersao = 2;
            Rel(g);
        }
        if (BoolDe(tuning, 9, gpu) && PtrDe(tuning, 15, gpu, out var v) == 0)
        {
            if (Qi(v, "IADLXManualVRAMTuning2_1", out vram) == 0) vramVersao = 21;
            else if (Qi(v, "IADLXManualVRAMTuning2", out vram) == 0) vramVersao = 2;
            Rel(v);
        }
        if (BoolDe(tuning, 10, gpu) && PtrDe(tuning, 16, gpu, out var fa) == 0)
        {
            if (Qi(fa, "IADLXManualFanTuning1", out fan) == 0) fanVersao = 1;
            else if (Qi(fa, "IADLXManualFanTuning", out fan) == 0) fanVersao = 0;
            Rel(fa);
        }
        if (BoolDe(tuning, 11, gpu) && PtrDe(tuning, 17, gpu, out var po) == 0)
        {
            if (Qi(po, "IADLXManualPowerTuning1", out power) == 0) powerVersao = 1;
            else if (Qi(po, "IADLXManualPowerTuning", out power) == 0) powerVersao = 0;
            Rel(po);
        }
    }

    public void Ler(LeituraGpu g)
    {
        lock (trava)
        {
            if (!Aberto || perf == IntPtr.Zero) return;
            if (PtrDe(perf, 18, gpu, out var m) != 0 || m == IntPtr.Zero) return;
            try
            {
                g.Nome = NomeGpu;
                g.Uso = Dbl(m, 4);
                g.Clock = Int(m, 5);
                g.ClockMemoria = Int(m, 6);
                g.Temp = Dbl(m, 7);
                g.TempQuente = Dbl(m, 8);
                g.ConsumoTotal = Dbl(m, 10);
                g.Consumo = Dbl(m, 9) ?? g.ConsumoTotal;
                g.FanRpm = Int(m, 11);
                var vr = Int(m, 12);
                if (vr is int mb) { g.VramUsada = mb / 1024.0; g.VramTotal = VramMb / 1024.0; }
                var t = Int(m, 13); if (t is int mv) g.Tensao = mv / 1000.0;
                g.TempEntrada = Dbl(m, 14);
                if (Qi(m, "IADLXGPUMetrics1", out var m1) == 0) { g.TempMemoria = Dbl(m1, 15); Rel(m1); }
                if (Qi(m, "IADLXGPUMetrics3", out var m3) == 0) { var d = Int(m3, 19); if (d is int duty && duty >= 0) g.FanPorcentagem = duty; Rel(m3); }
                if (g.TempMemoria is <= 0) g.TempMemoria = null;
                if (g.TempEntrada is <= 0) g.TempEntrada = null;
            }
            finally { Rel(m); }
        }
    }

    // Teto do contador do driver, devolvido durante o carregamento dos jogos.
    const int TetoFps = 9999;

    public double? Fps()
    {
        lock (trava)
        {
            if (!Aberto || perf == IntPtr.Zero) return null;
            if (Ptr(perf, 20, out var f) != 0 || f == IntPtr.Zero) return null;
            try { var v = Int(f, 4); return v is > 0 and < TetoFps ? v : null; } finally { Rel(f); }
        }
    }

    static void Por(Faixas f, string chave, Faixa? r, int? atual, int? padrao, string unidade, string sem)
    {
        f.Campos[chave] = r is Faixa x && x.Max >= x.Min
            ? new Nucleo.Faixa { Min = x.Min, Max = x.Max, Passo = Math.Max(1, x.Passo), Atual = atual, Padrao = padrao, Unidade = unidade }
            : new Nucleo.Faixa { Disponivel = false, Motivo = sem, Unidade = unidade };
    }

    static void Opcao(Faixas f, string chave, bool sup, double? atual, string sem) =>
        f.Campos[chave] = new Nucleo.Faixa { Disponivel = sup, Motivo = sup ? null : sem, Min = 0, Max = 1, Atual = atual };

    public void Faixas(Faixas f)
    {
        lock (trava)
        {
            if (!Aberto)
            {
                IPlacaDeVideo.Marcar(f, Motivo ?? "o kit ADLX não abriu");
                return;
            }
            f.AjustesDeVideo = true;
            f.Campos["placaDeVideo.ajustes"] = new Nucleo.Faixa();
            var info = new InfoGpu { Nome = NomeGpu, Driver = Driver, VramMb = VramMb, DeFabrica = BoolDe(tuning, 4, gpu) };
            const string semGpu = "o driver não informou esta faixa";
            Por(f, "placaDeVideo.clockMin", gfx != IntPtr.Zero ? Rng(gfx, 3) : null, Int(gfx, 4), gfxVersao == 21 ? Int(gfx, 12) : null, "MHz", semGpu);
            Por(f, "placaDeVideo.clockMax", gfx != IntPtr.Zero ? Rng(gfx, 6) : null, Int(gfx, 7), gfxVersao == 21 ? Int(gfx, 13) : null, "MHz", semGpu);
            Por(f, "placaDeVideo.tensao", gfx != IntPtr.Zero ? Rng(gfx, 9) : null, Int(gfx, 10), gfxVersao == 21 ? Int(gfx, 14) : null, "mV", semGpu);
            Por(f, "placaDeVideo.limiteEnergia", power != IntPtr.Zero ? Rng(power, 3) : null, Int(power, 4), powerVersao == 1 ? Int(power, 10) : 0, "%", semGpu);
            Por(f, "placaDeVideo.clockMemoria", vram != IntPtr.Zero ? Rng(vram, 7) : null, Int(vram, 8), vramVersao == 21 ? Int(vram, 10) : null, "MHz", semGpu);
            f.Campos["placaDeVideo.temperaturaAlvo"] = new Nucleo.Faixa { Disponivel = false, Motivo = "este ajuste ainda não tem suporte em placa AMD" };
            bool tempos = vram != IntPtr.Zero && Bool(vram, 3);
            Opcao(f, "placaDeVideo.memoriaRapida", tempos, tempos && TempoMemoria() is bool tr ? (tr ? 1 : 0) : null, "o driver não aceita mudar os tempos da memória");
            if (fan != IntPtr.Zero)
            {
                Faixa vel = default, temp = default;
                bool ok = ((delegate* unmanaged[Stdcall]<IntPtr, Faixa*, Faixa*, int>)Slot(fan, 3))(fan, &vel, &temp) == 0;
                f.Campos["ventoinhas.gpu.velocidade"] = ok ? new Nucleo.Faixa { Min = vel.Min, Max = vel.Max, Passo = Math.Max(1, vel.Passo), Unidade = "%" } : new Nucleo.Faixa { Disponivel = false, Motivo = semGpu };
                f.Campos["ventoinhas.gpu.temperatura"] = ok ? new Nucleo.Faixa { Min = temp.Min, Max = temp.Max, Passo = Math.Max(1, temp.Passo), Unidade = "°C" } : new Nucleo.Faixa { Disponivel = false, Motivo = semGpu };
                Opcao(f, "ventoinhas.gpu.paradaEmRepouso", Bool(fan, 8), Bool(fan, 9) ? 1 : 0, "o driver não aceita a ventoinha parada em repouso");
                if (Bool(fan, 11)) Por(f, "ventoinhas.gpu.ruidoMinimo", Rng(fan, 12), Int(fan, 13), fanVersao == 1 ? Int(fan, 24) : null, "MHz", semGpu);
                else f.Campos["ventoinhas.gpu.ruidoMinimo"] = new Nucleo.Faixa { Disponivel = false, Motivo = "o driver não aceita o limite mínimo de ruído" };
                info.Suporta.Add("ventoinha");
                var doDriver = originais.Valores.TryGetValue("ventoinhas.gpu.curva", out var original) ? PontosDe(original) : LerCurva(4);
                if (doDriver is { Count: > 1 } && doDriver.Any(p => p.P > 0)) info.CurvaVentoinha = doDriver;
            }
            // O fim da faixa já inclui o acréscimo máximo do limite de energia.
            var acrescimo = power != IntPtr.Zero ? Rng(power, 3) : null;
            f.Campos["placaDeVideo.consumoMaximo"] = MaximoDaMedida(9, 22) is int w
                ? new Nucleo.Faixa { Min = 0, Max = w, Padrao = Math.Round(w / (1 + Math.Max(0, acrescimo?.Max ?? 0) / 100.0)), Unidade = "W" }
                : new Nucleo.Faixa { Disponivel = false, Motivo = semGpu, Unidade = "W" };
            f.Campos["placaDeVideo.limiteQuente"] = MaximoDaMedida(7, 17) is int quente
                ? new Nucleo.Faixa { Max = quente, Atual = quente, Unidade = "°C" }
                : new Nucleo.Faixa { Disponivel = false, Motivo = "o driver não informou o limite de temperatura", Unidade = "°C" };
            Opcao(f, "placaDeVideo.modo", ModoEficiencia is not null, LerModo() == "eficiencia" ? 1 : 0, "esta placa não tem modo de eficiência no driver");
            if (gfx != IntPtr.Zero) info.Suporta.Add("clock");
            if (power != IntPtr.Zero) info.Suporta.Add("energia");
            if (vram != IntPtr.Zero) info.Suporta.Add("memoria");
            f.Gpu = info;
            if (!f.AreasLidas.Contains("placaDeVideo")) f.AreasLidas.Add("placaDeVideo");
            Faixas3D(f);
            FaixasTelas(f);
        }
    }

    // Slots do suporte às medidas: 7 e 17 são o ponto mais quente, 9 e 22 o consumo da placa inteira.
    int? MaximoDaMedida(int suporte, int faixa)
    {
        if (perf == IntPtr.Zero || PtrDe(perf, 21, gpu, out var sup) != 0 || sup == IntPtr.Zero) return null;
        try
        {
            if (!Bool(sup, suporte)) return null;
            int min = 0, max = 0;
            return ((delegate* unmanaged[Stdcall]<IntPtr, int*, int*, int>)Slot(sup, faixa))(sup, &min, &max) == 0 && max > 0 ? max : null;
        }
        finally { Rel(sup); }
    }

    bool? TempoMemoria()
    {
        int d = 0;
        if (((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(vram, 5))(vram, &d) != 0) return null;
        return d is 1 or 2;
    }

    IntPtr Obter3D(int slot, bool comGpu = true)
    {
        int versao = slot >= 19 ? 3 : slot == 18 ? 2 : slot == 17 ? 1 : 0;
        if (s3d == IntPtr.Zero || s3dVersao < versao) return IntPtr.Zero;
        IntPtr x;
        int r = comGpu ? PtrDe(s3d, slot, gpu, out x) : Ptr(s3d, slot, out x);
        return r == 0 ? x : IntPtr.Zero;
    }

    IntPtr OpcoesAfmf()
    {
        var o = Obter3D(17, false);
        if (o == IntPtr.Zero) return IntPtr.Zero;
        int r = Qi(o, "IADLX3DAMDFluidMotionFrames1", out var x);
        Rel(o);
        return r == 0 ? x : IntPtr.Zero;
    }

    IntPtr AmpliacaoDeVideo() => multimidia != IntPtr.Zero && PtrDe(multimidia, 4, gpu, out var x) == 0 ? x : IntPtr.Zero;

    sealed record Acesso(Func<PlacaDeVideoAmd, IntPtr> Abrir, int Suporte, int Ler, int Gravar, string[]? Nomes = null, int Faixa = 0, string Unidade = "");

    static readonly string[] Ligavel = { "false", "true" };

    static readonly Dictionary<string, Acesso> Acessos = new()
    {
        ["antiLag"] = new(p => p.Obter3D(3), 3, 4, 5, Ligavel),
        ["chill"] = new(p => p.Obter3D(4), 3, 4, 8, Ligavel),
        ["chillMin"] = new(p => p.Obter3D(4), 3, 6, 9, null, 5, "fps"),
        ["chillMax"] = new(p => p.Obter3D(4), 3, 7, 10, null, 5, "fps"),
        ["boost"] = new(p => p.Obter3D(5), 3, 4, 7, Ligavel),
        ["boostResolucaoMin"] = new(p => p.Obter3D(5), 3, 6, 8, null, 5, "%"),
        ["nitidez"] = new(p => p.Obter3D(6), 3, 4, 7, Ligavel),
        ["nitidezNivel"] = new(p => p.Obter3D(6), 3, 6, 8, null, 5, "%"),
        ["enhancedSync"] = new(p => p.Obter3D(7), 3, 4, 5, Ligavel),
        ["vsync"] = new(p => p.Obter3D(8), 3, 5, 6, Validacao.ModosVsync),
        ["frtc"] = new(p => p.Obter3D(9), 3, 4, 7, Ligavel),
        ["frtcFps"] = new(p => p.Obter3D(9), 3, 6, 8, null, 5, "fps"),
        ["suavizacao"] = new(p => p.Obter3D(10), 3, 4, 7, Validacao.ModosSuavizacao),
        ["suavizacaoNivel"] = new(p => p.Obter3D(10), 3, 5, 8),
        ["suavizacaoMetodo"] = new(p => p.Obter3D(10), 3, 6, 9, Validacao.MetodosSuavizacao),
        ["morfologica"] = new(p => p.Obter3D(11), 3, 4, 5, Ligavel),
        ["anisotropica"] = new(p => p.Obter3D(12), 3, 4, 6, Ligavel),
        ["anisotropicaNivel"] = new(p => p.Obter3D(12), 3, 5, 7),
        ["tesselacao"] = new(p => p.Obter3D(13), 3, 4, 6, Validacao.ModosTesselacao),
        ["tesselacaoNivel"] = new(p => p.Obter3D(13), 3, 5, 7),
        ["rsr"] = new(p => p.Obter3D(14, false), 3, 4, 5, Ligavel),
        ["rsrNitidez"] = new(p => p.Obter3D(14, false), 3, 7, 8, null, 6, "%"),
        ["afmf"] = new(p => p.Obter3D(17, false), 3, 4, 5, Ligavel),
        ["afmfBusca"] = new(p => p.OpcoesAfmf(), 3, 9, 10, Validacao.BuscasAfmf),
        ["afmfDesempenho"] = new(p => p.OpcoesAfmf(), 3, 11, 12, Validacao.DesempenhosAfmf),
        ["afmfResposta"] = new(p => p.OpcoesAfmf(), 3, 13, 14, Validacao.RespostasAfmf),
        ["nitidezAreaTrabalho"] = new(p => p.Obter3D(18), 3, 4, 5, Ligavel),
        ["fsr"] = new(p => p.Obter3D(19), 3, 4, 5, Ligavel),
        ["fsrQuadros"] = new(p => p.Obter3D(20), 5, 6, 7, Ligavel),
        ["ampliacaoVideo"] = new(p => p.AmpliacaoDeVideo(), 3, 4, 7, Ligavel),
        ["ampliacaoVideoNivel"] = new(p => p.AmpliacaoDeVideo(), 3, 6, 8, null, 5, "%"),
    };

    static string Num(int v) => v.ToString(CultureInfo.InvariantCulture);

    static string? Valor(IntPtr o, Acesso a)
    {
        if (o == IntPtr.Zero || !Bool(o, a.Suporte)) return null;
        if (a.Nomes == Ligavel) return Bool(o, a.Ler) ? "true" : "false";
        if (Int(o, a.Ler) is not int v) return null;
        return a.Nomes is null ? Num(v) : a.Nomes.ElementAtOrDefault(v);
    }

    public string? Ler(string campo)
    {
        if (!Acessos.TryGetValue(campo, out var a)) return null;
        var o = a.Abrir(this);
        try { return Valor(o, a); } finally { Rel(o); }
    }

    public int Gravar(string campo, string valor)
    {
        if (!Acessos.TryGetValue(campo, out var a)) return 12;
        var o = a.Abrir(this);
        if (o == IntPtr.Zero) return 12;
        try
        {
            if (a.Nomes == Ligavel) return SetBool(o, a.Gravar, valor == "true");
            int v = a.Nomes is null ? int.Parse(valor, CultureInfo.InvariantCulture) : Array.IndexOf(a.Nomes, valor);
            return v < 0 ? 4 : SetInt(o, a.Gravar, v);
        }
        finally { Rel(o); }
    }

    void Faixas3D(Faixas f)
    {
        const string sem = "o driver não aceita este ajuste nesta placa";
        foreach (var (campo, a) in Acessos)
        {
            var o = a.Abrir(this);
            var valor = Valor(o, a);
            if (a.Faixa > 0)
            {
                Por(f, "graficos." + (campo == "chillMin" ? "chillFps" : campo), valor is null ? null : Rng(o, a.Faixa), Int(o, a.Ler), null, a.Unidade, sem);
            }
            else if (campo is "anisotropicaNivel" or "suavizacaoNivel" or "tesselacaoNivel")
                f.Campos["graficos." + campo] = valor is null ? new Nucleo.Faixa { Disponivel = false, Motivo = sem }
                    : new Nucleo.Faixa { Min = campo == "tesselacaoNivel" ? 1 : 2, Max = campo switch { "anisotropicaNivel" => 16, "suavizacaoNivel" => 8, _ => 64 }, Passo = 1, Atual = Int(o, a.Ler), Unidade = "x" };
            else
            {
                Opcao(f, "graficos." + campo, valor is not null, valor is null ? null : Array.IndexOf(a.Nomes!, valor), sem);
                f.Campos["graficos." + campo].Max = a.Nomes!.Length - 1;
            }
            Rel(o);
        }
        Opcao(f, "graficos.modoEnergia", false, null, sem);
        var cache = Obter3D(15);
        Opcao(f, "graficos.limparCache", cache != IntPtr.Zero && Bool(cache, 3), null, "o driver não aceita limpar o cache de sombreadores");
        Rel(cache);
        if (!f.AreasLidas.Contains("graficos")) f.AreasLidas.Add("graficos");
    }

    List<(IntPtr d, string id, string nome)> Telas()
    {
        var r = new List<(IntPtr, string, string)>();
        var srv = dsrv3 != IntPtr.Zero ? dsrv3 : dsrv;
        if (srv == IntPtr.Zero || Ptr(srv, 4, out var lista) != 0) return r;
        uint n = Tamanho(lista);
        for (uint i = 0; i < n; i++)
        {
            if (Item(lista, 11, i, out var d) != 0) continue;
            nuint uid = 0;
            ((delegate* unmanaged[Stdcall]<IntPtr, nuint*, int>)Slot(d, 13))(d, &uid);
            r.Add((d, uid.ToString(), Texto(d, 6) ?? $"Tela {i + 1}"));
        }
        Rel(lista);
        return r;
    }

    IntPtr DaTela(int slot, IntPtr d)
    {
        var srv = dsrv3 != IntPtr.Zero ? dsrv3 : dsrv;
        if (srv == IntPtr.Zero) return IntPtr.Zero;
        if (slot >= 20 && dsrv3 == IntPtr.Zero) return IntPtr.Zero;
        return PtrDe(srv, slot, d, out var x) == 0 ? x : IntPtr.Zero;
    }

    void FaixasTelas(Faixas f)
    {
        f.Telas.Clear();
        foreach (var (d, id, nome) in Telas())
        {
            var info = new InfoTela { Id = id, Nome = nome };
            int w = 0, h = 0; double hz = 0;
            ((delegate* unmanaged[Stdcall]<IntPtr, int*, int*, int>)Slot(d, 8))(d, &w, &h);
            ((delegate* unmanaged[Stdcall]<IntPtr, double*, int>)Slot(d, 9))(d, &hz);
            info.Largura = w; info.Altura = h; info.Hz = Math.Round(hz, 2);
            bool Simples(int slot, string chave)
            {
                var o = DaTela(slot, d);
                bool sup = o != IntPtr.Zero && Bool(o, 3);
                if (sup) info.Suporta.Add(chave);
                Rel(o);
                return sup;
            }
            Simples(9, "freesync");
            info.VsrLigada = Simples(10, "vsr") && LigadoNaTela(10, d) == "true";
            bool comEscala = Simples(11, "escalaGpu");
            // O driver só diz se aceita a escala inteira com a escala pela placa ligada.
            if (!Simples(13, "escalaInteira") && comEscala && LigadoNaTela(11, d) == "false")
                f.Campos[$"telas.{id}.escalaInteira"] = new Nucleo.Faixa { Disponivel = false, Motivo = "requer a escala pela placa de vídeo ligada" };
            else f.Campos.Remove($"telas.{id}.escalaInteira");
            Simples(22, "atualizacaoDinamica");
            var esc = DaTela(12, d);
            if (esc != IntPtr.Zero && Bool(esc, 3)) info.Suporta.Add("modoEscala");
            Rel(esc);
            var cd = DaTela(14, d);
            if (cd != IntPtr.Zero && Bool(cd, 3))
            {
                info.Suporta.Add("profundidadeCor");
                foreach (var (bits, cod) in new[] { (6, 1), (8, 2), (10, 3), (12, 4) }) if (BoolDe(cd, 6, (IntPtr)cod)) info.Profundidades.Add(bits);
            }
            Rel(cd);
            var pf = DaTela(15, d);
            if (pf != IntPtr.Zero && Bool(pf, 3))
            {
                info.Suporta.Add("formatoPixel");
                for (int cod = 1; cod <= 5; cod++) if (BoolDe(pf, 6, (IntPtr)cod) && Formato(cod) is string fm) info.Formatos.Add(fm);
            }
            Rel(pf);
            var cc = DaTela(16, d);
            if (cc != IntPtr.Zero)
            {
                void Cor(string chave, int sup, int faixa, int atual)
                {
                    if (Bool(cc, sup)) { Por(f, $"telas.{id}.{chave}", Rng(cc, faixa), Int(cc, atual), null, "", ""); if (!info.Suporta.Contains("cor")) info.Suporta.Add("cor"); }
                    else f.Campos[$"telas.{id}.{chave}"] = new Nucleo.Faixa { Disponivel = false, Motivo = "a tela não aceita este ajuste de cor" };
                }
                Cor("matiz", 3, 4, 5);
                Cor("saturacao", 7, 8, 9);
                Cor("brilho", 11, 12, 13);
                Cor("contraste", 15, 16, 17);
                Cor("temperatura", 19, 20, 21);
            }
            Rel(cc);
            var vb = DaTela(19, d);
            if (vb != IntPtr.Zero && Bool(vb, 3))
            {
                info.Suporta.Add("variBright");
                f.Campos[$"telas.{id}.variBrightNivel"] = new Nucleo.Faixa { Min = 0, Max = 4, Passo = 1, Atual = NivelVb(vb) };
            }
            Rel(vb);
            var gm = DaTela(6, d);
            if (gm != IntPtr.Zero) info.Suporta.Add("gamut");
            Rel(gm);
            var ga = DaTela(7, d);
            if (ga != IntPtr.Zero) info.Suporta.Add("gama");
            Rel(ga);
            var rp = DaTela(18, d);
            if (rp != IntPtr.Zero && Bool(rp, 3))
            {
                info.Suporta.Add("resolucoes");
                foreach (var (item, r) in Resolucoes(rp)) { info.Resolucoes.Add(new ResolucaoPropria { Largura = r[0], Altura = r[1], Hz = r[2] }); Rel(item); }
            }
            Rel(rp);
            f.Telas.Add(info);
            Rel(d);
        }
        if (!f.AreasLidas.Contains("telas")) f.AreasLidas.Add("telas");
    }

    static int? NivelVb(IntPtr vb)
    {
        for (int i = 0; i < 5; i++) if (Bool(vb, 6 + i)) return i;
        return null;
    }

    static string? Formato(int? v) => v is int x and > 0 ? Formatos.ElementAtOrDefault(x) : null;

    static int? Fabrica(IntPtr o, bool temSlot, int slot) => temSlot ? Int(o, slot) : null;

    void GravarOriginais()
    {
        try { originais.Gravar(Caminhos.OriginaisDeVideo); }
        catch (Exception e) { RegistroJanela.Erro("Guardar os valores originais do driver de vídeo", e); }
    }

    static string? Txt(int? v) => v is int x ? Num(x) : null;
    static string? Txt(bool? v) => v is bool x ? (x ? "true" : "false") : null;

    // IADLXGPUPresetTuning: cinco modos na ordem PowerSaver, Quiet, Balanced, Turbo e Rage; suporte a partir da posição 3, consulta da 8 e gravação da 13.
    const int ModosProntos = 5;
    int? ModoEficiencia => Bool(pronto, 3) ? 0 : Bool(pronto, 4) ? 1 : null;

    string? LerModo()
    {
        if (pronto == IntPtr.Zero) return null;
        for (int i = 0; i < ModosProntos; i++) if (Bool(pronto, 8 + i)) return i == ModoEficiencia ? "eficiencia" : "outro";
        return "nenhum";
    }

    int GravarModo(string modo) => modo == "eficiencia" ? ModoEficiencia is int i ? Acao(pronto, 13 + i) : 12 : VoltarAjustesDoDriver();

    int VoltarAjustesDoDriver() => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(tuning, 5))(tuning, gpu);

    void SairDoModoPronto(List<string> falhas)
    {
        if (LerModo() is null or "nenhum") return;
        int r = VoltarAjustesDoDriver();
        if (LerModo() != "nenhum") falhas.Add($"modo pronto da placa de vídeo ({OriginaisDeVideo.MotivoDoDriver(r)})");
    }

    public List<string> AplicarGpu(ConfigPlacaDeVideo alvo)
    {
        var falhas = new List<string>();
        lock (trava)
        {
            if (!Aberto) { falhas.Add("placa de vídeo: " + Motivo); return falhas; }
            void Campo(string campo, string nome, IntPtr o, int? desejado, int? fabrica, int set, int get) =>
                originais.Aplicar(falhas, "placaDeVideo." + campo, nome, Txt(desejado), () => Txt(Int(o, get)), v => SetInt(o, set, int.Parse(v, CultureInfo.InvariantCulture)), Txt(fabrica));
            var modoAntes = LerModo();
            bool eficiencia = alvo.Modo == "eficiencia";
            void Modo() => originais.Aplicar(falhas, "placaDeVideo.modo", "modo de eficiência", alvo.Modo, () => ModoEficiencia is null ? null : LerModo(), GravarModo, "nenhum");
            if (!eficiencia)
            {
                Modo();
                if (Json.Texto(alvo) != Json.Texto(new ConfigPlacaDeVideo())) SairDoModoPronto(falhas);
            }
            // Ordem do Adrenalin: energia, clock máximo antes do mínimo, tensão, memória.
            Campo("limiteEnergia", "limite de energia", power, alvo.LimiteEnergia, power == IntPtr.Zero ? null : Fabrica(power, powerVersao == 1, 10) ?? 0, 5, 4);
            Campo("clockMax", "clock máximo", gfx, alvo.ClockMax, Fabrica(gfx, gfxVersao == 21, 13), 8, 7);
            Campo("clockMin", "clock mínimo", gfx, alvo.ClockMin, Fabrica(gfx, gfxVersao == 21, 12), 5, 4);
            Campo("tensao", "tensão", gfx, alvo.Tensao, Fabrica(gfx, gfxVersao == 21, 14), 11, 10);
            Campo("clockMemoria", "clock da memória", vram, alvo.ClockMemoria, Fabrica(vram, vramVersao == 21, 10), 9, 8);
            bool tempos = vram != IntPtr.Zero && Bool(vram, 3);
            originais.Aplicar(falhas, "placaDeVideo.memoriaRapida", "tempos da memória", Txt(alvo.MemoriaRapida), () => tempos ? Txt(TempoMemoria()) : null, v => SetInt(vram, 6, v == "true" ? 1 : 0), "false");
            if (eficiencia) Modo();
            GravarOriginais();
            // Entrar num modo pronto ou sair dele apaga a curva das ventoinhas.
            if (LerModo() != modoAntes && pedidoVentoinha is not null) falhas.AddRange(AplicarVentoinha(pedidoVentoinha));
        }
        return falhas;
    }

    public List<string> AplicarVentoinha(VentoinhaGpu v)
    {
        var falhas = new List<string>();
        lock (trava)
        {
            if (!Aberto || fan == IntPtr.Zero) { if (v.Modo == "curva") falhas.Add("ventoinha da placa de vídeo (não disponível)"); return falhas; }
            pedidoVentoinha = v;
            var pedida = v.Modo == "curva" && v.Curva.Count == 5 ? TextoCurva(v.Curva) : null;
            // Com um modo pronto ativo o driver responde que aceitou a curva e não a aplica.
            bool curvaDoModo = originais.Tem("placaDeVideo.modo") && LerModo() == "eficiencia";
            if (pedida is not null && !curvaDoModo) SairDoModoPronto(falhas);
            var alvo = pedida ?? originais.Valores.GetValueOrDefault("ventoinhas.gpu.curva");
            int ponto = -1, antes = falhas.Count;
            if (!curvaDoModo) originais.Aplicar(falhas, "ventoinhas.gpu.curva", "curva da placa de vídeo", pedida,
                () => { var lida = LerCurva(4); return lida is null ? null : alvo is not null && Perto(lida, PontosDe(alvo)) ? alvo : TextoCurva(lida); },
                x => GravarCurva(PontosDe(x), out ponto), fanVersao == 1 && LerCurva(23) is { Count: > 0 } deFabrica ? TextoCurva(deFabrica) : null);
            if (falhas.Count > antes && ponto >= 0) falhas[^1] += $", no ponto {ponto + 1}";
            originais.Aplicar(falhas, "ventoinhas.gpu.paradaEmRepouso", "ventoinha parada em repouso", Txt(v.ParadaEmRepouso),
                () => Bool(fan, 8) ? Txt(Bool(fan, 9)) : null, x => SetBool(fan, 10, x == "true"), fanVersao == 1 ? Txt(Bool(fan, 27)) : null);
            originais.Aplicar(falhas, "ventoinhas.gpu.ruidoMinimo", "limite mínimo de ruído", Txt(v.RuidoMinimo),
                () => Bool(fan, 11) ? Txt(Int(fan, 13)) : null, x => SetInt(fan, 14, int.Parse(x, CultureInfo.InvariantCulture)), Txt(Fabrica(fan, fanVersao == 1, 24)));
            GravarOriginais();
        }
        return falhas;
    }

    static string TextoCurva(IEnumerable<Ponto> c) => string.Join(' ', c.Select(p => $"{Num((int)Math.Round(p.T))}:{Num((int)Math.Round(p.P))}"));
    static List<Ponto> PontosDe(string s) => s.Split(' ').Select(x => x.Split(':')).Select(x => new Ponto(int.Parse(x[0], CultureInfo.InvariantCulture), int.Parse(x[1], CultureInfo.InvariantCulture))).ToList();
    // O driver arredonda a curva que recebe em até um grau e um ponto percentual.
    static bool Perto(List<Ponto> a, List<Ponto> b) => a.Count == b.Count && a.Zip(b).All(x => Math.Abs(x.First.T - x.Second.T) <= 1 && Math.Abs(x.First.P - x.Second.P) <= 1);

    List<Ponto>? LerCurva(int slot)
    {
        if (Ptr(fan, slot, out var lista) != 0 || lista == IntPtr.Zero) return null;
        var r = new List<Ponto>();
        uint n = Tamanho(lista);
        for (uint i = 0; i < n; i++)
        {
            if (Item(lista, 11, i, out var st) != 0) continue;
            r.Add(new Ponto(Int(st, 5) ?? 0, Int(st, 3) ?? 0));
            Rel(st);
        }
        Rel(lista);
        return r;
    }

    int GravarCurva(List<Ponto> curva, out int ponto)
    {
        ponto = -1;
        int r = Ptr(fan, 4, out var lista);
        if (r != 0) return r;
        try
        {
            uint n = Tamanho(lista);
            for (uint i = 0; i < Math.Min(n, (uint)curva.Count); i++)
            {
                if (Item(lista, 11, i, out var st) != 0) continue;
                SetInt(st, 6, (int)curva[(int)i].T);
                SetInt(st, 4, (int)curva[(int)i].P);
                Rel(st);
            }
            int erro = -1;
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, int>)Slot(fan, 6))(fan, lista, &erro);
            ponto = erro;
            return ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(fan, 7))(fan, lista);
        }
        finally { Rel(lista); }
    }

    public bool VoltarFabrica()
    {
        lock (trava)
        {
            if (!Aberto || tuning == IntPtr.Zero) return false;
            VoltarAjustesDoDriver();
            originais.TirarGrupo("placaDeVideo.");
            originais.TirarGrupo("ventoinhas.gpu.");
            GravarOriginais();
            return BoolDe(tuning, 4, gpu);
        }
    }

    public List<string> Aplicar3D(Ajustes3D alvo)
    {
        lock (trava)
        {
            if (!Aberto) return new() { "ajustes gráficos: " + Motivo };
            pedido3D = alvo;
            bool rsr = Ler("rsr") == "true";
            var inteiras = rsr ? new() : TelasComEscalaInteira();
            var falhas = new List<string>();
            if (alvo.Rsr == true && pedidoTelas is not null) GravarTelas(pedidoTelas, falhas);
            falhas.AddRange(AjustesGraficos.Aplicar(this, alvo, originais));
            // O RSR derruba a escala inteira das telas, e o driver não a devolve quando ele é desligado.
            if (!rsr && Ler("rsr") == "true")
                foreach (var id in inteiras.Except(TelasComEscalaInteira()).Where(id => AjusteDa(id)?.EscalaInteira is null)) originais.Guardar($"telas.{id}.escalaInteira", "true");
            else if (rsr && Ler("rsr") == "false" && pedidoTelas is not null) GravarTelas(pedidoTelas, falhas);
            ConferirEscalaInteira(falhas);
            GravarOriginais();
            return falhas;
        }
    }

    AjusteTela? AjusteDa(string id) => pedidoTelas?.Lista.FirstOrDefault(x => x.Id == id);

    List<string> TelasComEscalaInteira()
    {
        var r = new List<string>();
        foreach (var (d, id, _) in Telas()) { if (LigadoNaTela(13, d) == "true") r.Add(id); Rel(d); }
        return r;
    }

    void ConferirEscalaInteira(List<string> falhas)
    {
        if (pedido3D?.Rsr != true || pedidoTelas?.Lista.Any(t => t.EscalaInteira == true) != true) return;
        var ligadas = TelasComEscalaInteira();
        if (Ler("rsr") == "false" || pedidoTelas.Lista.Any(t => t.EscalaInteira == true && !ligadas.Contains(t.Id)))
            falhas.Add("escala inteira e Radeon Super Resolution não funcionam juntos nesta placa: apenas um pode ficar ligado");
    }

    public bool LimparCache()
    {
        lock (trava)
        {
            var o = Obter3D(15, true);
            if (o == IntPtr.Zero || !Bool(o, 3)) { Rel(o); return false; }
            int r = Acao(o, 4);
            Rel(o);
            return r == 0;
        }
    }

    string? LigadoNaTela(int slot, IntPtr d)
    {
        var o = DaTela(slot, d);
        try { return o != IntPtr.Zero && Bool(o, 3) ? Txt(Bool(o, 4)) : null; } finally { Rel(o); }
    }

    int LigarNaTela(int slot, IntPtr d, bool v)
    {
        var o = DaTela(slot, d);
        try { return o == IntPtr.Zero ? 12 : SetBool(o, 5, v); } finally { Rel(o); }
    }

    static readonly string[] ModosEscala = { "preservar", "tela-cheia", "centralizado" };
    static readonly string[] Bits = { "", "6", "8", "10", "12", "14", "16" };
    static readonly string[] Formatos = { "", "rgb-completo", "ycbcr444", "ycbcr422", "rgb-limitado", "ycbcr420" };
    static readonly string[] Gamuts = { "bt709", "bt601", "adobe", "cie", "bt2020" };

    public List<string> AplicarTelas(ConfigTelas c)
    {
        var falhas = new List<string>();
        lock (trava)
        {
            if (!Aberto) { if (c.Lista.Count > 0) falhas.Add("telas: " + Motivo); return falhas; }
            pedidoTelas = c;
            GravarTelas(c, falhas);
            if (pedido3D?.Rsr == true && Ler("rsr") == "false" && c.Lista.All(t => t.EscalaInteira != true)) falhas.AddRange(AjustesGraficos.Aplicar(this, pedido3D, originais));
            ConferirEscalaInteira(falhas);
            GravarOriginais();
        }
        return falhas;
    }

    void GravarTelas(ConfigTelas c, List<string> falhas)
    {
        foreach (var (d, id, nome) in Telas())
        {
            var alvo = c.Lista.FirstOrDefault(x => x.Id == id) ?? new AjusteTela();
            void Um(string campo, string rotulo, string? desejado, Func<string?> ler, Func<string, int> gravar, string? fabrica = null) =>
                originais.Aplicar(falhas, $"telas.{id}.{campo}", $"{nome}: {rotulo}", desejado, ler, gravar, fabrica);
            void Liga(string campo, string rotulo, int slot, bool? v) => Um(campo, rotulo, Txt(v), () => LigadoNaTela(slot, d), x => LigarNaTela(slot, d, x == "true"));
            void Lista(string campo, string rotulo, int slot, string[] nomes, string? v)
            {
                var o = DaTela(slot, d);
                Um(campo, rotulo, v, () => o != IntPtr.Zero && Bool(o, 3) && Int(o, 4) is int x ? nomes.ElementAtOrDefault(x) : null, x => SetInt(o, 5, Array.IndexOf(nomes, x)));
                Rel(o);
            }
            Liga("freesync", "FreeSync", 9, alvo.FreeSync);
            Liga("vsr", "resolução virtual", 10, alvo.Vsr);
            // O driver liga o RSR com a escala desligada, mas ele fica sem efeito.
            bool? escalaGpu = pedido3D?.Rsr == true && LigadoNaTela(11, d) is not null ? true : alvo.EscalaGpu;
            void Escala() => Liga("escalaGpu", "escala pela placa de vídeo", 11, escalaGpu);
            bool desligar = (Txt(escalaGpu) ?? originais.Valores.GetValueOrDefault($"telas.{id}.escalaGpu")) == "false";
            if (!desligar) Escala();
            Lista("modoEscala", "modo de escala", 12, ModosEscala, alvo.ModoEscala);
            if (alvo.EscalaInteira == true && LigadoNaTela(13, d) is null) falhas.Add($"{nome}: escala inteira (requer a escala pela placa de vídeo ligada)");
            else if (alvo.EscalaInteira is not null || Ler("rsr") != "true") Liga("escalaInteira", "escala inteira", 13, alvo.EscalaInteira);
            if (desligar) Escala();
            Liga("atualizacaoDinamica", "taxa de atualização dinâmica", 22, alvo.AtualizacaoDinamica);
            Lista("profundidadeCor", "profundidade de cor", 14, Bits, Txt(alvo.ProfundidadeCor));
            Lista("formatoPixel", "formato de cor", 15, Formatos, alvo.FormatoPixel);
            var cc = DaTela(16, d);
            void Cor(string campo, string rotulo, int sup, int set, int get, int? v) =>
                Um(campo, rotulo, Txt(v), () => Bool(cc, sup) ? Txt(Int(cc, get)) : null, x => SetInt(cc, set, int.Parse(x, CultureInfo.InvariantCulture)));
            Cor("matiz", "matiz", 3, 6, 5, alvo.Matiz);
            Cor("saturacao", "saturação", 7, 10, 9, alvo.Saturacao);
            Cor("brilho", "brilho", 11, 14, 13, alvo.Brilho);
            Cor("contraste", "contraste", 15, 18, 17, alvo.Contraste);
            Cor("temperatura", "temperatura de cor", 19, 22, 21, alvo.Temperatura);
            Rel(cc);
            Liga("variBright", "Vari-Bright", 19, alvo.VariBright);
            var vb = DaTela(19, d);
            if (vb != IntPtr.Zero && Bool(vb, 4)) Um("variBrightNivel", "nível do Vari-Bright", Txt(alvo.VariBrightNivel), () => Txt(NivelVb(vb)), x => Acao(vb, 11 + int.Parse(x, CultureInfo.InvariantCulture)));
            Rel(vb);
            var gm = DaTela(6, d);
            // Espaço de cor feito à mão no driver não tem como ser regravado: a volta dele é o de fábrica.
            Um("gamut", "gamut", alvo.Gamut, () => gm == IntPtr.Zero ? null : EspacoDeCor(gm), x => GravarEspacoDeCor(gm, x), gm != IntPtr.Zero && EspacoDeCor(gm) == "personalizado" ? "bt709" : null);
            Rel(gm);
            Gama(d, id, nome, alvo.Gama, falhas);
            Rel(d);
        }
    }

    static string EspacoDeCor(IntPtr gm)
    {
        for (int i = 0; i < Gamuts.Length; i++) if (Bool(gm, 20 + i)) return Gamuts[i];
        return "personalizado";
    }

    static int GravarEspacoDeCor(IntPtr gm, string espaco)
    {
        int branco = 1;
        for (int i = 0; i < 4; i++) if (Bool(gm, 14 + i)) branco = i;
        return ((delegate* unmanaged[Stdcall]<IntPtr, int, int, int>)Slot(gm, 30))(gm, branco, Array.IndexOf(Gamuts, espaco));
    }

    // Na ordem do driver: consultas a partir da posição 13, gravações a partir da 18.
    static readonly string[] CurvasDeGama = { "srgb", "bt709", "pq", "pq2084", "3.6" };

    static string LerGama(IntPtr o)
    {
        for (int i = 0; i < CurvasDeGama.Length; i++) if (Bool(o, 13 + i)) return CurvasDeGama[i];
        var c = stackalloc int[5];
        return Bool(o, 5) && ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(o, 7))(o, c) == 0 ? "potencia:" + Num(c[4]) : "personalizada";
    }

    static int GravarGama(IntPtr o, string gama)
    {
        int curva = Array.IndexOf(CurvasDeGama, gama);
        if (curva >= 0) return Acao(o, 18 + curva);
        // Tabela da AMD para potência pura: os quatro primeiros coeficientes zerados e a gama em milésimos.
        var c = stackalloc int[5] { 0, 0, 0, 0, int.Parse(gama.Split(':')[1], CultureInfo.InvariantCulture) };
        return ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(o, 23))(o, c);
    }

    void Gama(IntPtr d, string id, string nome, double? gama, List<string> falhas)
    {
        var o = DaTela(7, d);
        if (gama is not null && o != IntPtr.Zero && LerGama(o).StartsWith("pq", StringComparison.Ordinal)) falhas.Add($"{nome}: gama (com o HDR ligado a tela usa a curva própria dele)");
        else
            originais.Aplicar(falhas, $"telas.{id}.gama", $"{nome}: gama", gama is double g ? "potencia:" + Num((int)Math.Round(g * 1000)) : null,
                () => o == IntPtr.Zero ? null : LerGama(o), x => GravarGama(o, x), o != IntPtr.Zero && LerGama(o) == "personalizada" ? "srgb" : null);
        Rel(o);
    }

    // ADLX_CustomResolution: largura, altura, taxa, varredura, padrão, relógio em kHz e os 11 campos de tempo.
    const int CamposResolucao = 17, TemposManuais = 4;

    static List<(IntPtr item, int[] valores)> Resolucoes(IntPtr servico)
    {
        var r = new List<(IntPtr, int[])>();
        if (Ptr(servico, 4, out var lista) != 0 || lista == IntPtr.Zero) return r;
        uint n = Tamanho(lista);
        for (uint i = 0; i < n; i++)
        {
            if (Item(lista, 11, i, out var item) != 0) continue;
            var v = new int[CamposResolucao];
            fixed (int* p = v) ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(item, 3))(item, p);
            r.Add((item, v));
        }
        Rel(lista);
        return r;
    }

    string? NaTela(string tela, Func<IntPtr, string?> fazer)
    {
        lock (trava)
        {
            if (!Aberto) return Motivo;
            string? resposta = "a tela não foi encontrada";
            foreach (var (d, id, _) in Telas())
            {
                if (id == tela)
                {
                    var s = DaTela(18, d);
                    resposta = s == IntPtr.Zero || !Bool(s, 3) ? "a placa não aceita criar resoluções nesta tela" : fazer(s);
                    Rel(s);
                }
                Rel(d);
            }
            return resposta;
        }
    }

    public string? CriarResolucao(string tela, int largura, int altura, int hz) => NaTela(tela, s =>
    {
        var existentes = Resolucoes(s);
        foreach (var (item, _) in existentes) Rel(item);
        if (existentes.Any(x => x.valores[0] == largura && x.valores[1] == altura && x.valores[2] == hz)) return "esta resolução já existe";
        if (Ptr(s, 5, out var nova) != 0 || nova == IntPtr.Zero) return "o driver não informou a resolução atual";
        try
        {
            var t = Temporizacao.Calcular(largura, altura, hz);
            var v = new[] { largura, altura, hz, 0, TemposManuais, t.RelogioKhz, 0, t.TotalH, t.TotalV, largura, altura, t.FrenteH, t.FrenteV, t.PulsoH, t.PulsoV, 0, 1 };
            fixed (int* p = v) ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Slot(nova, 4))(nova, p);
            int r = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(s, 6))(s, nova);
            return r is >= 0 and <= 2 ? null : OriginaisDeVideo.MotivoDoDriver(r);
        }
        finally { Rel(nova); }
    });

    public string? ExcluirResolucao(string tela, int largura, int altura, int hz) => NaTela(tela, s =>
    {
        string? resposta = "esta resolução não existe";
        foreach (var (item, v) in Resolucoes(s))
        {
            if (v[0] == largura && v[1] == altura && v[2] == hz)
            {
                int r = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Slot(s, 7))(s, item);
                resposta = r is >= 0 and <= 2 ? null : OriginaisDeVideo.MotivoDoDriver(r);
            }
            Rel(item);
        }
        return resposta;
    });

    public List<AjusteTela> LerTelas()
    {
        lock (trava)
        {
            var r = new List<AjusteTela>();
            if (!Aberto) return r;
            foreach (var (d, id, nome) in Telas())
            {
                var t = new AjusteTela { Id = id, Nome = nome };
                IntPtr o;
                o = DaTela(9, d); if (o != IntPtr.Zero && Bool(o, 3)) t.FreeSync = Bool(o, 4); Rel(o);
                o = DaTela(10, d); if (o != IntPtr.Zero && Bool(o, 3)) t.Vsr = Bool(o, 4); Rel(o);
                o = DaTela(11, d); if (o != IntPtr.Zero && Bool(o, 3)) t.EscalaGpu = Bool(o, 4); Rel(o);
                o = DaTela(13, d); if (o != IntPtr.Zero && Bool(o, 3)) t.EscalaInteira = Bool(o, 4); Rel(o);
                o = DaTela(22, d); if (o != IntPtr.Zero && Bool(o, 3)) t.AtualizacaoDinamica = Bool(o, 4); Rel(o);
                o = DaTela(12, d); if (o != IntPtr.Zero && Bool(o, 3)) t.ModoEscala = ModosEscala.ElementAtOrDefault(Int(o, 4) ?? -1); Rel(o);
                o = DaTela(14, d); if (o != IntPtr.Zero && Bool(o, 3)) t.ProfundidadeCor = Int(o, 4) switch { 1 => 6, 2 => 8, 3 => 10, 4 => 12, 5 => 14, 6 => 16, _ => null }; Rel(o);
                o = DaTela(15, d); if (o != IntPtr.Zero && Bool(o, 3)) t.FormatoPixel = Formato(Int(o, 4)); Rel(o);
                o = DaTela(16, d);
                if (o != IntPtr.Zero)
                {
                    if (Bool(o, 3)) t.Matiz = Int(o, 5);
                    if (Bool(o, 7)) t.Saturacao = Int(o, 9);
                    if (Bool(o, 11)) t.Brilho = Int(o, 13);
                    if (Bool(o, 15)) t.Contraste = Int(o, 17);
                    if (Bool(o, 19)) t.Temperatura = Int(o, 21);
                }
                Rel(o);
                o = DaTela(19, d); if (o != IntPtr.Zero && Bool(o, 3)) { t.VariBright = Bool(o, 4); t.VariBrightNivel = NivelVb(o); } Rel(o);
                r.Add(t);
                Rel(d);
            }
            return r;
        }
    }

    // O ADLX guarda por processo o que cada monitor aceita: FreeSync ligado depois no menu do monitor só aparece numa conexão nova.
    public bool Reabrir()
    {
        lock (trava)
        {
            Dispose();
            return Abrir();
        }
    }

    public void Dispose()
    {
        lock (trava)
        {
            foreach (var p in new[] { gfx, vram, fan, power, pronto, perf, multimidia, dsrv3, dsrv, s3d, tuning, gpu }) Rel(p);
            gfx = vram = fan = power = pronto = perf = multimidia = dsrv3 = dsrv = s3d = tuning = gpu = IntPtr.Zero;
            s3dVersao = 0;
            if (dll != IntPtr.Zero)
            {
                if (sys != IntPtr.Zero)
                {
                    var term = (delegate* unmanaged[Cdecl]<int>)GetProcAddress(dll, "ADLXTerminate");
                    if (term != null) term();
                    encerrada = true;
                }
                FreeLibrary(dll);
                dll = sys = IntPtr.Zero;
            }
            Aberto = false;
        }
    }
}
