using System.Reflection;
using SetupHub.Nucleo;

namespace SetupHub.Servico.Hardware.ChipsVentoinha;

// Cada saída tem um registro de modo (zero é manual) e um de comando com a porcentagem em 0-255.
// Os endereços vêm da própria biblioteca de sensores, que é quem já lê este chip; a escrita é direta para os
// valores da BIOS poderem ser guardados em disco e devolvidos depois de uma queda do serviço.
sealed class ChipNct6798 : IChipVentoinhas
{
    public const string Nome = "NCT6798D";
    readonly Sensores sensores;
    readonly IReadOnlyList<VentoinhaPlaca> ventoinhas;
    Func<ushort, byte>? ler;
    Action<ushort, byte>? escrever;
    Mutex? travaGlobal;
    List<Saida> saidas = new();
    public bool Pronto { get; private set; }
    public string? Motivo { get; private set; }
    public IReadOnlyCollection<string> Saidas { get; private set; } = Array.Empty<string>();

    sealed record Saida(string Id, ushort RegistroModo, ushort RegistroComando);

    Saida? Por(string id) => saidas.FirstOrDefault(s => s.Id == id);

    public ChipNct6798(Sensores s, IEnumerable<VentoinhaPlaca> ventoinhas)
    {
        sensores = s;
        this.ventoinhas = ventoinhas.ToList();
        // A configuração é carregada antes de o chip abrir: as saídas do catálogo já valem para ela.
        Saidas = this.ventoinhas.Select(v => v.Id).ToList();
    }

    public void Abrir()
    {
        var chip = sensores.Chip;
        if (chip is null) { Motivo = "o chip de ventoinhas não foi encontrado (o PawnIO está instalado e o serviço roda como sistema?)"; return; }
        if (!chip.Name.Contains(Nome, StringComparison.Ordinal)) { Motivo = $"o chip {chip.Name} não é o {Nome} que esta placa deveria ter; controle desligado por segurança"; return; }
        const BindingFlags bf = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
        var sio = chip.GetType().GetFields(bf).FirstOrDefault(f => f.FieldType.Name == "ISuperIO")?.GetValue(chip);
        if (sio is null) { Motivo = "acesso ao chip não encontrado na biblioteca de sensores"; return; }
        var tipo = sio.GetType();
        var mLer = tipo.GetMethod("ReadByte", bf, null, new[] { typeof(ushort) }, null);
        var mEsc = tipo.GetMethod("WriteByte", bf, null, new[] { typeof(ushort), typeof(byte) }, null);
        var modos = tipo.GetField("FAN_CONTROL_MODE_REG", bf)?.GetValue(sio) as ushort[];
        var comandos = tipo.GetField("FAN_PWM_COMMAND_REG", bf)?.GetValue(sio) as ushort[];
        if (mLer is null || mEsc is null) { Motivo = "leitura ou escrita do chip não encontrada na biblioteca"; return; }
        if (modos is null || comandos is null || modos.Length != comandos.Length) { Motivo = "endereços de controle do chip não encontrados na biblioteca"; return; }
        ler = (Func<ushort, byte>)mLer.CreateDelegate(typeof(Func<ushort, byte>), sio);
        escrever = (Action<ushort, byte>)mEsc.CreateDelegate(typeof(Action<ushort, byte>), sio);
        saidas = ventoinhas.Where(v => v.Saida >= 0 && v.Saida < modos.Length).Select(v => new Saida(v.Id, modos[v.Saida], comandos[v.Saida])).ToList();
        Saidas = saidas.Select(x => x.Id).ToList();
        try { travaGlobal = Mutex.OpenExisting(@"Global\Access_ISABUS.HTP.Method"); }
        catch
        {
            try { travaGlobal = new Mutex(false, @"Global\Access_ISABUS.HTP.Method"); } catch { travaGlobal = null; }
        }
        Pronto = true;
    }

    // Mesma trava da biblioteca e de outros programas: não grava no meio do acesso de outro.
    T ComTrava<T>(Func<T> f)
    {
        lock (sensores.Trava)
        {
            bool pegou = false;
            try
            {
                if (travaGlobal is not null)
                {
                    try { pegou = travaGlobal.WaitOne(3000); } catch (AbandonedMutexException) { pegou = true; }
                }
                return f();
            }
            finally { if (pegou) try { travaGlobal!.ReleaseMutex(); } catch { } }
        }
    }

    // Modo e comando de cada saída, em hexadecimal: "MMCC".
    Dictionary<string, string> Ler(IEnumerable<Saida> lista) => ComTrava(() =>
        lista.ToDictionary(s => s.Id, s => Convert.ToHexString(new[] { ler!(s.RegistroModo), ler!(s.RegistroComando) })));

    public (Dictionary<string, string> bios, bool guardados) ValoresDaBios(GuardaVentoinhas g)
    {
        var atual = Ler(saidas);
        if (g.Assumido && g.Bios.Count > 0 && g.Marca.Count > 0 && g.Marca.All(kv => atual.TryGetValue(kv.Key, out var v) && v == kv.Value))
        {
            Registro.Aviso("O chip ainda tinha valores gravados pelo SetupHub (queda sem reinício); usando os valores da BIOS guardados em disco.");
            var bios = new Dictionary<string, string>(g.Bios);
            foreach (var (id, v) in atual) bios.TryAdd(id, v);
            return (bios, true);
        }
        return (atual, false);
    }

    // Modo manual com o último comando gravado: se o chip ainda tiver isso na partida, o serviço caiu sem devolver.
    public Dictionary<string, string> Marca(IEnumerable<string> assumidas) => Ler(assumidas.Select(Por).OfType<Saida>());

    public List<string> Gravar(IReadOnlyDictionary<string, int> porcentagens)
    {
        var falhas = new List<string>();
        if (!Pronto || porcentagens.Count == 0) return falhas;
        var lista = porcentagens.Select(kv => (s: Por(kv.Key), v: (byte)Math.Clamp((int)Math.Round(kv.Value * 2.55), 0, 255))).Where(x => x.s is not null).ToList();
        for (int tentativa = 1; tentativa <= 3; tentativa++)
        {
            falhas = ComTrava(() =>
            {
                foreach (var (s, v) in lista)
                {
                    escrever!(s!.RegistroModo, 0);
                    escrever!(s.RegistroComando, v);
                }
                return lista.Where(x => ler!(x.s!.RegistroModo) != 0 || ler!(x.s.RegistroComando) != x.v).Select(x => x.s!.Id).ToList();
            });
            if (falhas.Count == 0) return falhas;
            Registro.Aviso($"Gravação de ventoinha não conferiu ({string.Join(", ", falhas)}), tentativa {tentativa}.");
        }
        return falhas;
    }

    // O comando volta antes do modo, para a BIOS não assumir por um instante com o valor do SetupHub. Com a curva da
    // BIOS no comando o próprio chip reescreve o comando, então ele só é conferido quando o original era manual.
    public List<string> Devolver(IEnumerable<string> ids, IReadOnlyDictionary<string, string> bios)
    {
        var falhas = new List<string>();
        if (!Pronto) return falhas;
        var lista = ids.Select(Por).OfType<Saida>()
            .Where(s => bios.TryGetValue(s.Id, out var t) && t.Length == 4)
            .Select(s => (s, b: Convert.FromHexString(bios[s.Id]))).ToList();
        if (lista.Count == 0) return falhas;
        for (int tentativa = 1; tentativa <= 3; tentativa++)
        {
            falhas = ComTrava(() =>
            {
                foreach (var (s, b) in lista)
                {
                    escrever!(s.RegistroComando, b[1]);
                    escrever!(s.RegistroModo, b[0]);
                }
                return lista.Where(x => ler!(x.s.RegistroModo) != x.b[0] || (x.b[0] == 0 && ler!(x.s.RegistroComando) != x.b[1])).Select(x => x.s.Id).ToList();
            });
            if (falhas.Count == 0) return falhas;
            Registro.Aviso($"Devolução à BIOS não conferiu ({string.Join(", ", falhas)}), tentativa {tentativa}.");
        }
        return falhas;
    }
}
