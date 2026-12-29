using System.Runtime.InteropServices;

namespace SetupHub.Nucleo;

// Perfis de programa do driver (DRS), pela NVAPI pública. Com o caminho inteiro, a busca devolve o perfil que o driver aplica ao abrir o programa.
public sealed unsafe class PerfisDeJogoNvidia : IPerfisDoDriver
{
    const int Ok = 0, SemAjuste = -160, SemPerfil = -163, SemPrograma = -166, SemFuncao = -3;
    // NVDRS_APPLICATION_V4, NVDRS_PROFILE_V1 e NVDRS_SETTING_V1; cada texto tem 2048 caracteres.
    const int Texto = 2048, TamanhoPrograma = 20492, ProgramaNome = 8;
    const int TamanhoPerfil = 4116, PerfilNome = 4, PerfilPlacas = 4100, PerfilProgramas = 4108, PerfilAjustes = 4112;
    const int TamanhoAjuste = 12320, AjusteId = 4100, AjusteTipo = 4104, AjusteOrigem = 4108, AjusteDoDriver = 4112, AjusteAtual = 8220;
    const uint SoGeForce = 1;

    readonly delegate* unmanaged[Cdecl]<IntPtr*, int> criarSessao;
    readonly delegate* unmanaged[Cdecl]<IntPtr, int> destruir, carregar, salvar;
    readonly delegate* unmanaged[Cdecl]<IntPtr, char*, IntPtr*, byte*, int> acharPrograma;
    readonly delegate* unmanaged[Cdecl]<IntPtr, char*, IntPtr*, int> acharPerfil;
    readonly delegate* unmanaged[Cdecl]<IntPtr, byte*, IntPtr*, int> criarPerfil;
    readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr, byte*, int> criarPrograma, dadosDoPerfil, gravarAjuste;
    readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int> excluirPerfil;
    readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr, uint, byte*, int> lerAjuste;
    readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr, uint, int> tirarAjuste;

    public PerfisDeJogoNvidia(delegate* unmanaged[Cdecl]<uint, IntPtr> consulta)
    {
        criarSessao = (delegate* unmanaged[Cdecl]<IntPtr*, int>)consulta(0x0694d52e);
        destruir = (delegate* unmanaged[Cdecl]<IntPtr, int>)consulta(0xdad9cff8);
        carregar = (delegate* unmanaged[Cdecl]<IntPtr, int>)consulta(0x375dbd6b);
        salvar = (delegate* unmanaged[Cdecl]<IntPtr, int>)consulta(0xfcbc7e14);
        acharPrograma = (delegate* unmanaged[Cdecl]<IntPtr, char*, IntPtr*, byte*, int>)consulta(0xeee566b2);
        acharPerfil = (delegate* unmanaged[Cdecl]<IntPtr, char*, IntPtr*, int>)consulta(0x7e4a9a0b);
        criarPerfil = (delegate* unmanaged[Cdecl]<IntPtr, byte*, IntPtr*, int>)consulta(0xcc176068);
        criarPrograma = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, byte*, int>)consulta(0x4347a9de);
        dadosDoPerfil = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, byte*, int>)consulta(0x61cd6fd6);
        gravarAjuste = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, byte*, int>)consulta(0x577dd202);
        excluirPerfil = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int>)consulta(0x17093206);
        lerAjuste = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, uint, byte*, int>)consulta(0x73bf8338);
        tirarAjuste = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, uint, int>)consulta(0xe4a26362);
    }

    // Carregar a base do driver leva perto de um décimo de segundo: as leituras seguidas dividem a sessão.
    IntPtr aberta;

    public bool Disponivel => criarSessao != null && destruir != null && carregar != null && salvar != null && acharPrograma != null && acharPerfil != null && criarPerfil != null
        && criarPrograma != null && dadosDoPerfil != null && gravarAjuste != null && excluirPerfil != null && lerAjuste != null && tirarAjuste != null;

    static void Conferir(int r, string acao) { if (r != Ok) throw new ErroSetupHub($"o driver recusou {acao} (código {r})"); }

    static byte* Bloco(int tamanho, uint versao)
    {
        var b = (byte*)NativeMemory.AllocZeroed((nuint)tamanho);
        *(uint*)b = (uint)tamanho | (versao << 16);
        return b;
    }

    static void Escrever(byte* destino, string texto)
    {
        if (texto.Length >= Texto) throw new ErroSetupHub("o caminho do programa é longo demais para o driver");
        texto.AsSpan().CopyTo(new Span<char>(destino, Texto));
    }

    T NaSessao<T>(Func<IntPtr, T> f)
    {
        if (!Disponivel) Conferir(SemFuncao, "os perfis de programa");
        if (aberta == IntPtr.Zero)
        {
            IntPtr s;
            Conferir(criarSessao(&s), "abrir os perfis");
            aberta = s;
            try { Conferir(carregar(s), "ler os perfis"); }
            catch { Fechar(); throw; }
        }
        return f(aberta);
    }

    // Depois de gravar, a leitura seguinte vem do que ficou salvo; depois de uma falha, a mudança pela metade não é aproveitada.
    T Gravando<T>(Func<IntPtr, T> f)
    {
        Fechar();
        try { return NaSessao(f); }
        finally { Fechar(); }
    }

    public void Fechar()
    {
        if (aberta != IntPtr.Zero) destruir(aberta);
        aberta = IntPtr.Zero;
    }

    IntPtr Perfil(IntPtr s, string nome)
    {
        var b = (byte*)NativeMemory.AllocZeroed(Texto * 2);
        try
        {
            Escrever(b, nome);
            IntPtr p;
            int r = acharPerfil(s, (char*)b, &p);
            if (r == SemPerfil) return IntPtr.Zero;
            Conferir(r, "a busca do perfil");
            return p;
        }
        finally { NativeMemory.Free(b); }
    }

    public string? Achar(string executavel) => NaSessao(s =>
    {
        var nome = (byte*)NativeMemory.AllocZeroed(Texto * 2);
        byte* programa = Bloco(TamanhoPrograma, 4), perfil = Bloco(TamanhoPerfil, 1);
        try
        {
            Escrever(nome, executavel);
            IntPtr p;
            int r = acharPrograma(s, (char*)nome, &p, programa);
            if (r == SemPrograma) return null;
            Conferir(r, "a busca do programa");
            Conferir(dadosDoPerfil(s, p, perfil), "a leitura do perfil");
            return new string((char*)(perfil + PerfilNome));
        }
        finally { NativeMemory.Free(nome); NativeMemory.Free(programa); NativeMemory.Free(perfil); }
    });

    public (uint Valor, bool DoUsuario)? Ler(string perfil, uint id) => NaSessao<(uint, bool)?>(s =>
    {
        var p = Perfil(s, perfil);
        if (p == IntPtr.Zero) return null;
        var b = Bloco(TamanhoAjuste, 1);
        try
        {
            int r = lerAjuste(s, p, id, b);
            if (r == SemAjuste) return null;
            Conferir(r, "a leitura de um ajuste");
            return *(int*)(b + AjusteOrigem) != 0 ? null : (*(uint*)(b + AjusteAtual), *(uint*)(b + AjusteDoDriver) == 0);
        }
        finally { NativeMemory.Free(b); }
    });

    public void Mudar(string perfil, string? criarPara, IReadOnlyDictionary<uint, uint?> valores) => Gravando(s =>
    {
        var p = Perfil(s, perfil);
        byte* dados = Bloco(TamanhoPerfil, 1), programa = Bloco(TamanhoPrograma, 4), ajuste = Bloco(TamanhoAjuste, 1);
        try
        {
            if (criarPara is not null)
            {
                if (p == IntPtr.Zero)
                {
                    Escrever(dados + PerfilNome, perfil);
                    *(uint*)(dados + PerfilPlacas) = SoGeForce;
                    Conferir(criarPerfil(s, dados, &p), "criar o perfil");
                }
                Escrever(programa + ProgramaNome, criarPara);
                Conferir(criarPrograma(s, p, programa), "incluir o programa no perfil");
            }
            else if (p == IntPtr.Zero) return 0;
            foreach (var (id, valor) in valores)
            {
                if (valor is not uint v)
                {
                    int r = tirarAjuste(s, p, id);
                    if (r != SemAjuste) Conferir(r, "devolver um ajuste");
                    continue;
                }
                new Span<byte>(ajuste + 4, TamanhoAjuste - 4).Clear();
                *(uint*)(ajuste + AjusteId) = id;
                *(int*)(ajuste + AjusteTipo) = 0;
                *(uint*)(ajuste + AjusteAtual) = v;
                Conferir(gravarAjuste(s, p, ajuste), "gravar um ajuste");
            }
            Conferir(salvar(s), "salvar os perfis");
            return 0;
        }
        finally { NativeMemory.Free(dados); NativeMemory.Free(programa); NativeMemory.Free(ajuste); }
    });

    public void ExcluirSeVazio(string perfil) => Gravando(s =>
    {
        var p = Perfil(s, perfil);
        if (p == IntPtr.Zero) return 0;
        var b = Bloco(TamanhoPerfil, 1);
        try
        {
            Conferir(dadosDoPerfil(s, p, b), "a leitura do perfil");
            if (*(uint*)(b + PerfilProgramas) > 1 || *(uint*)(b + PerfilAjustes) > 0) return 0;
            Conferir(excluirPerfil(s, p), "excluir o perfil criado");
            Conferir(salvar(s), "salvar os perfis");
            return 0;
        }
        finally { NativeMemory.Free(b); }
    });
}
