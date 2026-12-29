using System.Runtime.InteropServices;

namespace SetupHub.Nucleo;

public static unsafe class DriverNvidia
{
    // Valores que valem num jogo, já nos números do driver. Com o RivaTuner limitando os quadros, o limite do driver fica desligado.
    public static Dictionary<uint, uint> Valores(JogoNoDriver j, bool rivaTuner, int? limiteGeral, OriginaisDeVideo globais, Func<uint, bool> aceita)
    {
        var r = AjustesDrs.Numeros(j.Graficos);
        if (j.ComPerfil)
            foreach (var (id, valor) in AjustesDrs.Originais(globais)) r.TryAdd(id, valor);
        int limite = j.LimiteQuadros ?? (r.Count > 0 ? limiteGeral ?? 0 : 0);
        if (limite > 0) r[AjustesDrs.LimiteDeQuadros] = rivaTuner ? 0 : (uint)limite;
        return r.Where(x => aceita(x.Key)).ToDictionary(x => x.Key, x => x.Value);
    }

    // Para a remoção do programa, que apaga em seguida os valores originais.
    public static List<string> DevolverTudo()
    {
        if (!NativeLibrary.TryLoad("nvapi64.dll", out var lib)) return new();
        try
        {
            if (!NativeLibrary.TryGetExport(lib, "nvapi_QueryInterface", out var qi)) return new();
            var consulta = (delegate* unmanaged[Cdecl]<uint, IntPtr>)qi;
            var iniciar = (delegate* unmanaged[Cdecl]<int>)consulta(0x0150e828);
            if (iniciar == null || iniciar() != 0) return new();
            var falhas = JogosNoDriver.Sincronizar(new PerfisDeJogoNvidia(consulta), Caminhos.OriginaisDosJogos, []);
            var placa = PecasPc.Identificar().PlacaDeVideo;
            if (placa.Fabricante != Fabricante.Nvidia) return falhas;
            var global = new PerfilGlobalNvidia(consulta);
            var originais = OriginaisDeVideo.Ler(Caminhos.OriginaisDeVideo, placa.Modelo);
            falhas.AddRange(new AjustesDrs(global.Ler, global.Gravar).Aplicar(new Ajustes3D(), originais));
            originais.Gravar(Caminhos.OriginaisDeVideo);
            return falhas;
        }
        finally { NativeLibrary.Free(lib); }
    }
}
