using System.Runtime.InteropServices;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Agente.PlacasDeVideo;

// Limite de energia e ventoinha ficam no serviço: o driver só aceita esses dois de administrador.
// Telas pela NVAPI do driver (identificadores de nvapi_interface.h, estruturas de nvapi.h). Fora: cor personalizada
// e resolução virtual (sem função pública no SDK); profundidade e formato de cor (o driver responde sucesso sem
// aplicar e a consulta de suporte dele se contradiz); modo de escala e escala inteira (na resolução nativa o driver
// guarda só a escolha entre placa e tela, então o modo pedido não tem como ser conferido).
sealed unsafe class PlacaDeVideoNvidia : IPlacaDeVideo
{
    const int Ok = 0, VersaoIncompativel = -9;
    const uint SoValidar = 1;

    readonly object trava = new();
    IntPtr lib;
    delegate* unmanaged[Cdecl]<uint, IntPtr*, int> enumerar;
    delegate* unmanaged[Cdecl]<IntPtr, byte*, int> nomeDaTela;
    delegate* unmanaged[Cdecl]<byte*, uint*, int> idDaTela;
    delegate* unmanaged[Cdecl]<uint*, Caminho*, int> lerConfig;
    delegate* unmanaged[Cdecl]<uint, Caminho*, uint, int> gravarConfig;
    delegate* unmanaged[Cdecl]<uint, SincroniaLida*, int> lerSincronia;
    delegate* unmanaged[Cdecl]<uint, SincroniaGravada*, int> gravarSincronia;
    delegate* unmanaged[Cdecl]<uint, InfoVrr*, int> lerVrr;
    // Driver anterior ao SDK atual recusa a versão 2 da estrutura de gravação da taxa variável.
    readonly Dictionary<string, uint> versaoSincronia = new();
    readonly Dictionary<string, AjusteTela> inicialTelas = new();
    readonly Dictionary<string, AjusteTela> gravadoTelas = new();
    readonly Dictionary<string, int> escalaInicial = new();
    bool aberto;

    public string? Motivo => null;

    public bool Abrir()
    {
        lock (trava)
        {
            try
            {
                if (!NativeLibrary.TryLoad("nvapi64.dll", out lib)) return true;
                if (!NativeLibrary.TryGetExport(lib, "nvapi_QueryInterface", out var qi)) return true;
                var consulta = (delegate* unmanaged[Cdecl]<uint, IntPtr>)qi;
                var iniciar = (delegate* unmanaged[Cdecl]<int>)consulta(0x0150e828);
                if (iniciar == null || iniciar() != Ok) return true;
                enumerar = (delegate* unmanaged[Cdecl]<uint, IntPtr*, int>)consulta(0x9abdd40d);
                nomeDaTela = (delegate* unmanaged[Cdecl]<IntPtr, byte*, int>)consulta(0x22a78b05);
                idDaTela = (delegate* unmanaged[Cdecl]<byte*, uint*, int>)consulta(0xae457190);
                lerConfig = (delegate* unmanaged[Cdecl]<uint*, Caminho*, int>)consulta(0x11abccf8);
                gravarConfig = (delegate* unmanaged[Cdecl]<uint, Caminho*, uint, int>)consulta(0x5d8cf8de);
                lerSincronia = (delegate* unmanaged[Cdecl]<uint, SincroniaLida*, int>)consulta(0xb73d1ee9);
                gravarSincronia = (delegate* unmanaged[Cdecl]<uint, SincroniaGravada*, int>)consulta(0x3eebba1d);
                lerVrr = (delegate* unmanaged[Cdecl]<uint, InfoVrr*, int>)consulta(0xdf8fda57);
                aberto = enumerar != null && nomeDaTela != null && idDaTela != null;
            }
            catch (Exception e) { RegistroJanela.Erro("Abrir a NVAPI", e); }
            return true;
        }
    }

    public void Ler(LeituraGpu g) { }
    public double? Fps() => null;
    public void Faixas(Faixas f)
    {
        lock (trava)
        {
            if (!aberto) return;
            var windows = TelasWindows.Listar();
            f.Telas.Clear();
            foreach (var (nome, id) in Telas())
            {
                var w = windows.FirstOrDefault(x => x.dispositivo == nome);
                var info = new InfoTela { Id = nome, Nome = w.monitor is { Length: > 0 } m ? m : nome, Largura = w.w, Altura = w.h, Hz = w.hz };
                var inicial = new AjusteTela { Id = nome, Nome = info.Nome };
                using (var cfg = Configuracao.Ler(this))
                {
                    var alvo = AlvoDe(cfg, id);
                    if (alvo != null)
                    {
                        int atual = alvo->scaling;
                        bool Aceita(int escala) { alvo->scaling = escala; int r = gravarConfig(cfg.Quantidade, cfg.Caminhos, SoValidar); alvo->scaling = atual; return r == Ok; }
                        if (PelaPlaca(atual) is bool pelaPlaca && Aceita(Contraparte(atual)))
                        {
                            info.Suporta.Add("escalaGpu");
                            inicial.EscalaGpu = pelaPlaca;
                            escalaInicial.TryAdd(nome, atual);
                        }
                    }
                }
                if (Sincronia(id) is bool ligada && SincroniaPossivel(id)) { info.Suporta.Add("freesync"); inicial.FreeSync = ligada; }
                f.Telas.Add(info);
                inicialTelas.TryAdd(nome, inicial);
            }
            if (f.Telas.Count > 0 && !f.AreasLidas.Contains("telas")) f.AreasLidas.Add("telas");
        }
    }

    public List<string> AplicarGpu(ConfigPlacaDeVideo alvo) => new();
    public List<string> AplicarVentoinha(VentoinhaGpu v) => new();
    public List<string> Aplicar3D(Ajustes3D alvo) => new();

    public List<string> AplicarTelas(ConfigTelas c)
    {
        var falhas = new List<string>();
        lock (trava)
        {
            if (!aberto) return falhas;
            foreach (var (nome, id) in Telas())
            {
                var alvo = c.Lista.FirstOrDefault(x => x.Id == nome) ?? new AjusteTela();
                var rotulo = alvo.Nome.Length > 0 ? alvo.Nome : nome;
                inicialTelas.TryGetValue(nome, out var ini); ini ??= new AjusteTela();
                if (!gravadoTelas.TryGetValue(nome, out var gr)) gravadoTelas[nome] = gr = new AjusteTela { Id = nome };
                T? V<T>(T? a, T? i, T? g) where T : struct => a ?? (g is not null ? i : null);

                // A volta regrava o valor original inteiro, que guarda também o modo escolhido fora do SetupHub.
                bool temOriginal = escalaInicial.TryGetValue(nome, out var original);
                if (alvo.EscalaGpu is not null || (gr.EscalaGpu is not null && temOriginal))
                {
                    using var cfg = Configuracao.Ler(this);
                    var t = AlvoDe(cfg, id);
                    int d = alvo.EscalaGpu is bool pedida ? Lado(temOriginal ? original : t == null ? 0 : t->scaling, pedida) : original;
                    if (t == null) falhas.Add($"{rotulo}: escala pela placa de vídeo (o driver não informou a configuração da tela)");
                    else if (PelaPlaca(t->scaling) != PelaPlaca(d) || (alvo.EscalaGpu is null && t->scaling != d))
                    {
                        t->scaling = d;
                        int r = gravarConfig(cfg.Quantidade, cfg.Caminhos, 0);
                        if (r != Ok) falhas.Add($"{rotulo}: escala pela placa de vídeo (código {r})");
                        else if (!EscalaChegou(id, PelaPlaca(d))) falhas.Add($"{rotulo}: escala pela placa de vídeo (o driver não aplicou)");
                        else gr.EscalaGpu = alvo.EscalaGpu;
                    }
                }
                if (V(alvo.FreeSync, ini.FreeSync, gr.FreeSync) is bool ligar && Sincronia(id) is bool agora && agora != ligar)
                {
                    int r = GravarSincronia(nome, id, ligar);
                    if (r != Ok || Sincronia(id) != ligar) falhas.Add($"{rotulo}: G-SYNC compatível (código {r})");
                    else gr.FreeSync = ligar;
                }
            }
        }
        return falhas;
    }

    public bool VoltarFabrica() => true;
    public bool LimparCache() => false;

    public List<AjusteTela> LerTelas()
    {
        var r = new List<AjusteTela>();
        lock (trava)
        {
            if (!aberto) return r;
            foreach (var (nome, id) in Telas())
            {
                var t = new AjusteTela { Id = nome };
                using (var cfg = Configuracao.Ler(this))
                {
                    var alvo = AlvoDe(cfg, id);
                    if (alvo != null) t.EscalaGpu = PelaPlaca(alvo->scaling);
                }
                t.FreeSync = Sincronia(id);
                r.Add(t);
            }
        }
        return r;
    }

    public void Dispose()
    {
        lock (trava)
        {
            aberto = false;
            if (lib != IntPtr.Zero) NativeLibrary.Free(lib);
            lib = IntPtr.Zero;
        }
    }

    // NV_SCALING: os valores "Force GPU" usam a placa; os "Balanced" deixam a tela dimensionar quando ela consegue.
    static bool? PelaPlaca(int s) => s switch { 2 or 3 or 5 or 8 => true, 1 or 6 or 7 => false, _ => null };

    // A escala inteira só existe pela placa; a volta dela é a proporção mantida pela tela.
    static int Contraparte(int s) => s switch { 1 => 2, 2 => 1, 6 => 5, 5 => 6, 7 => 3, 3 => 7, 8 => 6, _ => s };

    static int Lado(int s, bool pelaPlaca) => PelaPlaca(s) is bool atual ? (atual == pelaPlaca ? s : Contraparte(s)) : pelaPlaca ? 5 : 6;

    static Detalhes* AlvoDe(Configuracao? c, uint id) => c is null ? null : c.Alvo(id);

    // A troca refaz o modo da tela e a leitura só mostra o valor novo segundos depois.
    bool EscalaChegou(uint id, bool? pelaPlaca)
    {
        for (int i = 0; i < 40; i++)
        {
            using (var cfg = Configuracao.Ler(this))
            {
                var t = AlvoDe(cfg, id);
                if (t != null && PelaPlaca(t->scaling) == pelaPlaca) return true;
            }
            Thread.Sleep(250);
        }
        return false;
    }

    List<(string nome, uint id)> Telas()
    {
        var l = new List<(string, uint)>();
        var buf = stackalloc byte[64];
        for (uint i = 0; i < 16; i++)
        {
            IntPtr h;
            if (enumerar(i, &h) != Ok) break;
            if (nomeDaTela(h, buf) != Ok) continue;
            uint id;
            if (idDaTela(buf, &id) != Ok) continue;
            l.Add((Marshal.PtrToStringAnsi((IntPtr)buf) ?? "", id));
        }
        return l;
    }

    bool? Sincronia(uint id)
    {
        if (lerSincronia == null) return null;
        SincroniaLida s = default;
        s.versao = (uint)sizeof(SincroniaLida) | (1u << 16);
        return lerSincronia(id, &s) == Ok ? (s.bits & 1) == 0 : null;
    }

    int GravarSincronia(string nome, uint id, bool ligar)
    {
        if (gravarSincronia == null) return -3;
        // A gravação leva também a divisão de quadros e o intervalo máximo: mandados zerados, voltariam ao padrão do monitor.
        SincroniaLida atual = default;
        atual.versao = (uint)sizeof(SincroniaLida) | (1u << 16);
        if (lerSincronia == null || lerSincronia(id, &atual) != Ok) atual = default;
        int r = VersaoIncompativel;
        foreach (var versao in versaoSincronia.TryGetValue(nome, out var v) ? new[] { v } : new[] { 2u, 1u })
        {
            SincroniaGravada s = default;
            s.versao = (uint)sizeof(SincroniaGravada) | (versao << 16);
            s.bits = (ligar ? 0u : 1u) | (atual.bits & 2u);
            s.intervaloMaximo = atual.intervaloMaximo;
            s.intervaloMaximoNs = atual.intervaloMaximo * 1000UL;
            r = gravarSincronia(id, &s);
            if (r != VersaoIncompativel) { versaoSincronia[nome] = versao; break; }
        }
        return r;
    }

    bool SincroniaPossivel(uint id)
    {
        if (lerVrr == null) return false;
        InfoVrr i = default;
        i.versao = (uint)sizeof(InfoVrr) | (1u << 16);
        return lerVrr(id, &i) == Ok && (i.bits & 2u) != 0;
    }

    sealed class Configuracao : IDisposable
    {
        public Caminho* Caminhos;
        public uint Quantidade;
        readonly List<IntPtr> blocos = new();

        IntPtr Alocar(int bytes) { var p = (IntPtr)NativeMemory.AllocZeroed((nuint)bytes); blocos.Add(p); return p; }

        public static Configuracao? Ler(PlacaDeVideoNvidia n)
        {
            if (n.lerConfig == null || n.gravarConfig == null) return null;
            var c = new Configuracao();
            uint q = 0;
            if (n.lerConfig(&q, null) != Ok || q == 0) { c.Dispose(); return null; }
            c.Quantidade = q;
            c.Caminhos = (Caminho*)c.Alocar(sizeof(Caminho) * (int)q);
            for (int i = 0; i < q; i++) c.Caminhos[i].versao = (uint)sizeof(Caminho) | (2u << 16);
            if (n.lerConfig(&q, c.Caminhos) != Ok) { c.Dispose(); return null; }
            for (int i = 0; i < q; i++)
            {
                var p = &c.Caminhos[i];
                int alvos = (int)p->alvos;
                p->alvo = (Alvo*)c.Alocar(sizeof(Alvo) * Math.Max(1, alvos));
                var detalhes = (Detalhes*)c.Alocar(sizeof(Detalhes) * Math.Max(1, alvos));
                for (int k = 0; k < alvos; k++) { detalhes[k].versao = (uint)sizeof(Detalhes) | (1u << 16); p->alvo[k].detalhes = &detalhes[k]; }
                p->modo = (ModoOrigem*)c.Alocar(sizeof(ModoOrigem));
            }
            if (n.lerConfig(&q, c.Caminhos) != Ok) { c.Dispose(); return null; }
            return c;
        }

        public Detalhes* Alvo(uint id)
        {
            for (int i = 0; i < Quantidade; i++)
                for (int k = 0; k < Caminhos[i].alvos; k++)
                    if (Caminhos[i].alvo[k].displayId == id) return Caminhos[i].alvo[k].detalhes;
            return null;
        }

        public void Dispose() { foreach (var p in blocos) NativeMemory.Free((void*)p); blocos.Clear(); }
    }

    [StructLayout(LayoutKind.Sequential)] struct SincroniaLida { public uint versao, intervaloMaximo, bits, contagem; public ulong instante; public uint ficha, r0, r1, r2; }
    [StructLayout(LayoutKind.Sequential)] struct SincroniaGravada { public uint versao, intervaloMaximo, bits, r1; public ulong intervaloMaximoNs; public uint r2, r3, r4, r5; }
    [StructLayout(LayoutKind.Sequential)] struct InfoVrr { public uint versao, bits, r0, r1, r2, r3; }
    [StructLayout(LayoutKind.Sequential)] struct Caminho { public uint versao, origem, alvos; public Alvo* alvo; public ModoOrigem* modo; public uint bits; public IntPtr adaptador; }
    [StructLayout(LayoutKind.Sequential)] struct Alvo { public uint displayId; public Detalhes* detalhes; public uint targetId; }
    [StructLayout(LayoutKind.Sequential)] struct Detalhes { public uint versao; public int rotation, scaling; public uint refreshRate1K, bits; public int connector, tvFormat, timingOverride; public fixed byte timing[96]; }
    [StructLayout(LayoutKind.Sequential)] struct ModoOrigem { public uint largura, altura, profundidade; public int formato; public int x, y; public int orientacao; public uint bits; }
}
