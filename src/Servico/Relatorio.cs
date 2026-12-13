using System.Diagnostics;
using System.IO.Compression;
using System.ServiceProcess;
using System.Text.Json;
using SetupHub.Nucleo;
using SetupHub.Servico.Hardware;
using SetupHub.Servico.Hardware.Processadores;

namespace SetupHub.Servico;

// Os arquivos que bastam para analisar um PC sem acesso a ele; o histórico de sensores fica de fora pelo tamanho.
static class Relatorio
{
    static string[] Arquivos =>
    [
        Caminhos.Registro, Caminhos.Registro + ".1", Caminhos.Erros, Caminhos.Config, Caminhos.EstadoMaquina,
        Caminhos.Faixas, Caminhos.Sistema, Caminhos.Bios, Path.Combine(Caminhos.Dados, "instalacao.txt"),
    ];

    public static byte[] Montar(Sensores sensores, Faixas faixas)
    {
        Registro.Descarregar();
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            foreach (var caminho in Arquivos)
            {
                if (!File.Exists(caminho)) continue;
                using var origem = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var destino = zip.CreateEntry(Path.GetFileName(caminho), CompressionLevel.Optimal).Open();
                origem.CopyTo(destino);
            }
            using var hardware = zip.CreateEntry("hardware.json", CompressionLevel.Optimal).Open();
            Hardware(hardware, sensores, faixas);
        }
        return ms.ToArray();
    }

    // Leitura completa do hardware para acrescentar suporte a peças novas. Uma parte que falha não derruba as outras.
    static void Hardware(Stream destino, Sensores sensores, Faixas faixas)
    {
        using var w = new Utf8JsonWriter(destino, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        void Parte(string nome, Action<Utf8JsonWriter> escrever)
        {
            w.WritePropertyName(nome);
            using var buffer = new MemoryStream();
            try
            {
                using (var parcial = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                    escrever(parcial);
                w.WriteRawValue(buffer.ToArray());
            }
            catch (Exception e) { w.WriteStringValue("falhou: " + e.Message); }
        }
        w.WriteStartObject();
        w.WriteString("geradoEm", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        Parte("sensores", sensores.EscreverTudo);
        Parte("driverDaPlacaDeVideo", x => DriverDaPlacaDeVideo(x, faixas.Pecas.PlacaDeVideo));
        Parte("usb", DispositivosWindows.EscreverUsb);
        Parte("monitores", DispositivosWindows.EscreverMonitores);
        Parte("programasDoSetupHub", ProgramasDoSetupHub);
        w.WriteEndObject();
    }

    // Só o que o próprio SetupHub instala ou abre: se está no lugar, qual versão e se está aberto agora.
    static void ProgramasDoSetupHub(Utf8JsonWriter w)
    {
        void Programa(string nome, string arquivo, params string[] processos)
        {
            w.WriteStartObject();
            w.WriteString("nome", nome);
            w.WriteString("arquivo", arquivo);
            bool presente = File.Exists(arquivo);
            w.WriteBoolean("presente", presente);
            if (presente) w.WriteString("versao", FileVersionInfo.GetVersionInfo(arquivo).FileVersion ?? "");
            foreach (var p in processos)
            {
                var abertos = Process.GetProcessesByName(p);
                w.WriteBoolean("aberto:" + p, abertos.Length > 0);
                foreach (var a in abertos) a.Dispose();
            }
            w.WriteEndObject();
        }
        w.WriteStartArray();
        Programa("Janela do SetupHub", Path.Combine(Caminhos.Programa, "SetupHubPainel.exe"), "SetupHubPainel");
        Programa("RivaTuner", Path.Combine(Caminhos.Kits, "rtss", "RTSS.exe"), "RTSS", "RTSSHooksLoader64");
        Programa("Prime95", Path.Combine(Caminhos.Kits, "prime95", "prime95.exe"), "prime95");
        Programa("Leitor da BIOS (SCEWIN)", Path.Combine(Caminhos.Kits, "scewin", "SCEWIN_64.exe"), "SCEWIN_64");
        Programa("Kit da AMD", ProcessadorAmd.Kit, "AMDRyzenMasterCLI");
        w.WriteStartObject();
        w.WriteString("nome", "PawnIO");
        try { using var s = new ServiceController("PawnIO"); w.WriteString("servico", s.Status.ToString()); }
        catch (InvalidOperationException) { w.WriteString("servico", "não instalado"); }
        w.WriteBoolean("dispositivoPresente", AcessoHardware.Presente());
        w.WriteEndObject();
        w.WriteStartObject();
        w.WriteString("nome", "Abertura do RivaTuner pela tarefa do Windows");
        w.WriteBoolean("tarefaExiste", Tarefa(Produto.TarefaRivaTuner));
        w.WriteEndObject();
        w.WriteEndArray();
    }

    static bool Tarefa(string nome)
    {
        using var p = Process.Start(new ProcessStartInfo("schtasks.exe", $"/query /tn \"{nome}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
        p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        return p.WaitForExit(10000) && p.ExitCode == 0;
    }

    static void DriverDaPlacaDeVideo(Utf8JsonWriter w, Peca placa)
    {
        switch (placa.Fabricante)
        {
            case Fabricante.Nvidia: LeituraNvidia.Escrever(w); break;
            case Fabricante.Amd: w.WriteStringValue("as faixas que o driver da AMD informa estão em faixas.json"); break;
            case Fabricante.Intel: w.WriteStringValue("leitura do driver da Intel ainda sem suporte"); break;
            default: w.WriteStringValue("fabricante da placa de vídeo não reconhecido"); break;
        }
    }
}
