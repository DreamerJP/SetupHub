using System.Text;
using SetupHub.Nucleo;

namespace SetupHub.Servico;

// Escrita em segundo plano: nunca atrasa o laço principal.
static class Registro
{
    const int MaximoErros = 200;
    static readonly object trava = new(), travaArquivos = new();
    static readonly Queue<string> fila = new();
    static Thread? escritor;
    static readonly AutoResetEvent sinal = new(false);
    static List<ErroRegistrado>? erros;
    static readonly HashSet<string> vistosNestaPartida = new();
    static bool errosMudaram;
    public static bool Console_;

    public static void Info(string texto) => Escrever("info", texto);
    public static void Aviso(string texto) => Escrever("aviso", texto);

    // O mesmo erro entra por inteiro no registro só na primeira vez da partida; as repetições somam no arquivo de erros.
    public static void Erro(string texto, Exception? e = null)
    {
        var mensagem = e is null ? "" : $"{e.GetType().Name}: {e.Message}";
        if (Anotar("serviço", texto, mensagem, e?.StackTrace ?? "", 1))
            Escrever("erro", e is null ? texto : $"{texto}: {mensagem}\n{e.StackTrace}");
    }

    public static void ErroDaJanela(string area, string mensagem, string detalhe, int vezes)
    {
        if (Anotar("janela", area, mensagem, detalhe, Math.Max(1, vezes)))
            Escrever("erro", $"Janela, {area}: {mensagem}" + (detalhe.Length > 0 ? "\n" + detalhe : ""));
    }

    // Devolve se é a primeira vez nesta partida.
    static bool Anotar(string origem, string area, string mensagem, string detalhe, int vezes)
    {
        var agora = DateTime.Now;
        bool primeira;
        lock (trava)
        {
            erros ??= Carregar();
            primeira = vistosNestaPartida.Add($"{origem}|{area}|{mensagem}");
            var r = erros.FirstOrDefault(x => x.Origem == origem && x.Area == area && x.Mensagem == mensagem && x.Versao == Produto.Versao);
            if (r is null)
            {
                r = new ErroRegistrado { Origem = origem, Area = area, Mensagem = mensagem, Detalhe = detalhe, Versao = Produto.Versao, Primeira = agora };
                erros.Add(r);
                if (erros.Count > MaximoErros) erros.Remove(erros.MinBy(x => x.Ultima)!);
            }
            r.Vezes += vezes;
            r.Ultima = agora;
            errosMudaram = true;
            IniciarEscritor();
        }
        sinal.Set();
        return primeira;
    }

    static List<ErroRegistrado> Carregar()
    {
        try { return File.Exists(Caminhos.Erros) ? Json.DeTexto<List<ErroRegistrado>>(File.ReadAllText(Caminhos.Erros)) ?? new() : new(); }
        catch { return new(); }
    }

    static void Escrever(string nivel, string texto)
    {
        var linha = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{nivel}] {texto}";
        if (Console_) Console.WriteLine(linha);
        lock (trava)
        {
            fila.Enqueue(linha);
            IniciarEscritor();
        }
        sinal.Set();
    }

    static void IniciarEscritor()
    {
        if (escritor is not null) return;
        escritor = new Thread(Laco) { IsBackground = true, Name = "registro", Priority = ThreadPriority.BelowNormal };
        escritor.Start();
    }

    // O relatório também descarrega: a trava dos arquivos mantém a ordem das linhas entre as duas escritas.
    public static void Descarregar()
    {
        lock (travaArquivos)
        {
            string[] linhas;
            string? textoErros = null;
            lock (trava)
            {
                linhas = fila.ToArray();
                fila.Clear();
                if (errosMudaram && erros is not null) { textoErros = Json.Texto(erros.OrderByDescending(x => x.Ultima).ToList(), true); errosMudaram = false; }
            }
            Gravar(linhas, textoErros);
        }
    }

    static void Gravar(string[] linhas, string? textoErros)
    {
        try
        {
            Directory.CreateDirectory(Caminhos.Dados);
            if (linhas.Length > 0)
            {
                var arq = new FileInfo(Caminhos.Registro);
                if (arq.Exists && arq.Length > 4 * 1024 * 1024)
                {
                    var velho = Caminhos.Registro + ".1";
                    File.Copy(Caminhos.Registro, velho, true);
                    File.WriteAllText(Caminhos.Registro, "");
                }
                File.AppendAllLines(Caminhos.Registro, linhas, Encoding.UTF8);
            }
            if (textoErros is not null)
            {
                var tmp = Caminhos.Erros + ".tmp";
                File.WriteAllText(tmp, textoErros, Encoding.UTF8);
                File.Move(tmp, Caminhos.Erros, true);
            }
        }
        catch { }
    }

    static void Laco()
    {
        while (true)
        {
            sinal.WaitOne(2000);
            Descarregar();
        }
    }
}
