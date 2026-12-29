using System.Runtime.InteropServices;

namespace SetupHub.Janela.Agente.PlacasDeVideo;

// Uma sessão por operação: ela guarda uma cópia da base do driver e não vê o que outro programa gravou depois.
sealed unsafe class PerfilGlobalNvidia
{
    const int Ok = 0, SemValor = -160;
    // NVDRS_SETTING e NVDRS_SETTING_VALUES, com alinhamento de 4: textos de 4096 bytes e uniões de 4100.
    const int TamanhoAjuste = 12320, AjusteId = 4100, AjusteTipo = 4104, AjusteAtual = 8220;
    const int TamanhoValores = 414112, ValoresQuantidade = 4, ValoresTipo = 8, ValoresPadrao = 12, ValoresLista = 4112, ValoresPasso = 4100, MaximoDeValores = 100;
    const int TipoNumero = 0;

    readonly delegate* unmanaged[Cdecl]<IntPtr*, int> criar;
    readonly delegate* unmanaged[Cdecl]<IntPtr, int> destruir, carregar, salvar;
    readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr*, int> perfilGlobal;
    readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr, uint, byte*, int> lerAjuste;
    readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr, byte*, int> gravarAjuste;
    readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr, uint, int> tirarAjuste;
    readonly delegate* unmanaged[Cdecl]<uint, uint*, byte*, int> valoresAceitos;
    readonly Dictionary<uint, (uint Padrao, uint[] Valores)?> aceitos = new();

    public PerfilGlobalNvidia(delegate* unmanaged[Cdecl]<uint, IntPtr> consulta)
    {
        criar = (delegate* unmanaged[Cdecl]<IntPtr*, int>)consulta(0x0694d52e);
        destruir = (delegate* unmanaged[Cdecl]<IntPtr, int>)consulta(0xdad9cff8);
        carregar = (delegate* unmanaged[Cdecl]<IntPtr, int>)consulta(0x375dbd6b);
        salvar = (delegate* unmanaged[Cdecl]<IntPtr, int>)consulta(0xfcbc7e14);
        perfilGlobal = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr*, int>)consulta(0x617bff9f);
        lerAjuste = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, uint, byte*, int>)consulta(0x73bf8338);
        gravarAjuste = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, byte*, int>)consulta(0x577dd202);
        tirarAjuste = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, uint, int>)consulta(0xe4a26362);
        valoresAceitos = (delegate* unmanaged[Cdecl]<uint, uint*, byte*, int>)consulta(0x2ec39f90);
    }

    public bool Disponivel => criar != null && destruir != null && carregar != null && salvar != null && perfilGlobal != null
        && lerAjuste != null && gravarAjuste != null && tirarAjuste != null && valoresAceitos != null;

    // Nulo quando este driver não tem o ajuste.
    public (uint Padrao, uint[] Valores)? Aceitos(uint id)
    {
        if (!Disponivel) return null;
        if (aceitos.TryGetValue(id, out var guardado)) return guardado;
        var b = (byte*)NativeMemory.AllocZeroed(TamanhoValores);
        try
        {
            *(uint*)b = TamanhoValores | (1u << 16);
            uint n = MaximoDeValores;
            (uint, uint[])? r = null;
            if (valoresAceitos(id, &n, b) == Ok && *(int*)(b + ValoresTipo) == TipoNumero)
            {
                var v = new uint[Math.Min(MaximoDeValores, *(uint*)(b + ValoresQuantidade))];
                for (int i = 0; i < v.Length; i++) v[i] = *(uint*)(b + ValoresLista + i * ValoresPasso);
                r = (*(uint*)(b + ValoresPadrao), v);
            }
            return aceitos[id] = r;
        }
        finally { NativeMemory.Free(b); }
    }

    int NaSessao(Func<IntPtr, IntPtr, int> f)
    {
        if (!Disponivel) return -3;
        IntPtr s, p;
        int r = criar(&s);
        if (r != Ok) return r;
        try { return (r = carregar(s)) != Ok || (r = perfilGlobal(s, &p)) != Ok ? r : f(s, p); }
        finally { destruir(s); }
    }

    // Ajuste que nunca foi mudado não existe no perfil: vale o padrão do driver.
    public uint? Ler(uint id)
    {
        if (Aceitos(id) is not { } a) return null;
        uint v = a.Padrao;
        var b = (byte*)NativeMemory.AllocZeroed(TamanhoAjuste);
        try
        {
            int r = NaSessao((s, p) =>
            {
                *(uint*)b = TamanhoAjuste | (1u << 16);
                int x = lerAjuste(s, p, id, b);
                if (x == Ok) v = *(uint*)(b + AjusteAtual);
                return x;
            });
            return r is Ok or SemValor ? v : null;
        }
        finally { NativeMemory.Free(b); }
    }

    public int Gravar(uint id, uint valor)
    {
        if (Aceitos(id) is not { } a) return -3;
        var b = (byte*)NativeMemory.AllocZeroed(TamanhoAjuste);
        try
        {
            return NaSessao((s, p) =>
            {
                int r;
                if (valor == a.Padrao) { r = tirarAjuste(s, p, id); if (r == SemValor) return Ok; }
                else
                {
                    *(uint*)b = TamanhoAjuste | (1u << 16);
                    *(uint*)(b + AjusteId) = id;
                    *(int*)(b + AjusteTipo) = TipoNumero;
                    *(uint*)(b + AjusteAtual) = valor;
                    r = gravarAjuste(s, p, b);
                }
                return r != Ok ? r : salvar(s);
            });
        }
        finally { NativeMemory.Free(b); }
    }
}
