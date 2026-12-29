using System.Runtime.InteropServices;
using System.Text;

namespace SetupHub.Nucleo;

// A pasta de classe do registro guarda também as placas retiradas.
public static unsafe class AdaptadoresVideo
{
    public const string ChaveClasse = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
    static readonly Guid ClasseVideo = new("4d36e968-e325-11ce-bfc1-08002be10318");
    static readonly Guid InterfaceAdaptador = new("5b45201d-f2f2-4f3b-85bb-30ff1f953599");

    [StructLayout(LayoutKind.Sequential)]
    struct InfoDispositivo { public int Tamanho; public Guid Classe; public uint No; public IntPtr Reservado; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevsW(ref Guid classe, string? enumerador, IntPtr janela, uint opcoes);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInfo(IntPtr lista, uint indice, ref InfoDispositivo info);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr lista, ref InfoDispositivo info, uint propriedade, out uint tipo, byte[] valor, int tamanho, out int necessario);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr lista);

    const uint SoPresentes = 0x2, ChaveDoDriver = 0x9;

    // Nulo quando o Windows não listou.
    public static HashSet<string>? Presentes()
    {
        var classe = ClasseVideo;
        var lista = SetupDiGetClassDevsW(ref classe, null, IntPtr.Zero, SoPresentes);
        if (lista == new IntPtr(-1)) return null;
        try
        {
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var info = new InfoDispositivo { Tamanho = Marshal.SizeOf<InfoDispositivo>() };
            var b = new byte[512];
            for (uint i = 0; SetupDiEnumDeviceInfo(lista, i, ref info); i++)
            {
                if (!SetupDiGetDeviceRegistryPropertyW(lista, ref info, ChaveDoDriver, out _, b, b.Length, out int n) || n <= 2) continue;
                var chave = Encoding.Unicode.GetString(b, 0, n).TrimEnd('\0');
                int barra = chave.LastIndexOf('\\');
                if (barra >= 0) r.Add(chave[(barra + 1)..]);
            }
            return r;
        }
        finally { SetupDiDestroyDeviceInfoList(lista); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Filtro { public uint Tamanho, Opcoes; public int Tipo; public uint Reservado; public Guid Interface; public fixed byte Resto[384]; }

    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Register_Notification(ref Filtro filtro, IntPtr contexto, delegate* unmanaged<IntPtr, IntPtr, int, IntPtr, uint, uint> aviso, out IntPtr alca);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Unregister_Notification(IntPtr alca);

    static Action? aoMudar;

    [UnmanagedCallersOnly]
    static uint Avisado(IntPtr alca, IntPtr contexto, int acao, IntPtr dados, uint tamanho)
    {
        try { aoMudar?.Invoke(); } catch { }
        return 0;
    }

    // O aviso chega numa linha do Windows e várias vezes por troca; quem recebe espera assentar.
    public static IDisposable? Vigiar(Action mudou)
    {
        var f = new Filtro { Tamanho = (uint)sizeof(Filtro), Tipo = 0, Interface = InterfaceAdaptador };
        aoMudar = mudou;
        if (CM_Register_Notification(ref f, IntPtr.Zero, &Avisado, out var alca) != 0) { aoMudar = null; return null; }
        return new Vigia(alca);
    }

    sealed class Vigia(IntPtr alca) : IDisposable
    {
        IntPtr h = alca;
        public void Dispose()
        {
            if (h == IntPtr.Zero) return;
            CM_Unregister_Notification(h);
            h = IntPtr.Zero;
            aoMudar = null;
        }
    }
}
