using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using SetupHub.Janela.Agente;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

// De quem são os ajustes gráficos em edição: de um jogo ou de um perfil. Sem nenhum dos dois, do perfil ativo.
readonly record struct AlvoGrafico(string? Exe = null, string? Perfil = null);

static class AcoesJogos
{
    public static readonly (string Chave, string Nome, string Desc)[] Chaves =
    {
        ("antiLag", "Anti-Lag", "reduz a latência de entrada"),
        ("boost", "Boost", "reduz a resolução em movimentos rápidos"),
        ("chill", "Chill", "reduz quadros em cenas estáticas"),
        ("enhancedSync", "Enhanced Sync", "elimina o rasgo de imagem sem somar latência"),
        ("rsr", "Radeon Super Resolution", "renderiza em resolução menor e amplia"),
        ("fsr", "FSR Upscaling", "usa a versão mais nova do FSR nos jogos que o têm"),
        ("fsrQuadros", "FSR Frame Generation", "usa a geração de quadros mais nova nos jogos com FSR"),
        ("afmf", "Fluid Motion Frames", "gera quadros intermediários em qualquer jogo"),
        ("morfologica", "Filtragem morfológica", "suaviza as bordas da imagem pronta"),
    };

    static string NomeDe(string chave) => chave switch
    {
        "nitidez" => "Nitidez de imagem",
        "nitidezAreaTrabalho" => "Nitidez na área de trabalho",
        _ => Chaves.First(x => x.Chave == chave).Nome,
    };

    public static readonly (string Leitura, string Nome)[] Sobreposicao =
    {
        ("hora", "Hora"), ("fps", "Quadros por segundo"), ("frametime", "Tempo de quadro"),
        ("cpu.temp", "Temperatura do processador"), ("cpu.clock", "Clock do processador"), ("cpu.uso", "Uso do processador"), ("cpu.ventoinha", "Fan do processador"),
        ("gpu.temp", "Temperatura da placa"), ("gpu.clock", "Clock da placa"), ("gpu.uso", "Uso da placa"), ("gpu.consumo", "Consumo da placa"), ("gpu.ventoinha", "Fan da placa"),
        ("memoria.uso", "Memória RAM"),
    };

    public static string TextoPrevia(Sobreposicao s, Estado? e) =>
        Rtss.Montar(s, e ?? new Estado(), e?.Fps, e?.Fps is double f && f > 0 ? 1000 / f : null);

    public static readonly (string, string)[] Fontes = Validacao.FontesSobreposicao.Select(f => (f, f)).ToArray();

    // Unispace vem com o RivaTuner e pode não estar instalada no Windows.
    public static FontFamily FontePrevia(string nome)
    {
        var pasta = Path.Combine(Rtss.Pasta, "Fonts");
        return nome == "Unispace" && File.Exists(Path.Combine(pasta, "unispace bd.ttf")) ? new FontFamily(new Uri(pasta + "\\"), "./#Unispace") : new FontFamily(nome);
    }

    public static void PintarPrevia(Sobreposicao s, TextBlock texto, Border caixa)
    {
        texto.FontFamily = FontePrevia(s.Fonte);
        texto.Foreground = Paleta.Cor(Validacao.CorValida(s.Cor) ? s.Cor : "#FF8000");
        caixa.Background = Brushes.Transparent;
        texto.Effect = s.Fundo ? new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, ShadowDepth = 1.5, BlurRadius = 0, Opacity = 1, Direction = 315 } : null;
    }

    // A tela do RivaTuner é de processo elevado: só a tarefa criada na instalação consegue trazê-la sem pedir permissão.
    public static async Task TelaRivaTuner()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", $"/run /tn \"{Produto.TarefaTelaRivaTuner}\"") { UseShellExecute = false, CreateNoWindow = true })!;
            await p.WaitForExitAsync();
            if (p.ExitCode != 0) App.Janela?.Aviso("Tarefa de abertura do RivaTuner ausente. Reinstale o SetupHub.", true);
        }
        catch { App.Janela?.Aviso("Falha ao abrir o RivaTuner.", true); }
    }

    public static readonly (string Campo, string Nome, string Desc)[] Windows =
    {
        ("modoJogo", "Modo de jogo do Windows", "prioriza recursos para o jogo em execução"),
        ("agendamentoGpu", "Agendamento pela placa de vídeo", "reduz a latência; requer reinicialização"),
        ("otimizacaoJanela", "Otimização de jogos em janela", "desempenho de tela cheia em modo janela"),
        ("vrrJanela", "Taxa variável em janela", "FreeSync ou G-SYNC em jogos no modo janela"),
        ("gravacaoFundo", "Gravação da Xbox Game Bar", "gravação de clipes e capturas durante o jogo"),
        ("precisaoPonteiro", "Precisão do ponteiro", "aceleração do mouse do Windows"),
        ("naoPerturbeEmJogo", "Não perturbe durante o jogo", "silencia notificações durante o jogo"),
    };

    public static bool? Chave(Ajustes3D a, string c) => c switch
    {
        "antiLag" => a.AntiLag, "boost" => a.Boost, "chill" => a.Chill, "enhancedSync" => a.EnhancedSync, "rsr" => a.Rsr, "afmf" => a.Afmf,
        "fsr" => a.Fsr, "fsrQuadros" => a.FsrQuadros, "nitidezAreaTrabalho" => a.NitidezAreaTrabalho, "morfologica" => a.Morfologica, "nitidez" => a.Nitidez, _ => null,
    };

    public static void Chave(Ajustes3D a, string c, bool v)
    {
        switch (c)
        {
            case "antiLag": a.AntiLag = v; break;
            case "boost": a.Boost = v; break;
            case "chill": a.Chill = v; break;
            case "enhancedSync": a.EnhancedSync = v; break;
            case "rsr": a.Rsr = v; break;
            case "afmf": a.Afmf = v; break;
            case "fsr": a.Fsr = v; break;
            case "fsrQuadros": a.FsrQuadros = v; break;
            case "nitidezAreaTrabalho": a.NitidezAreaTrabalho = v; break;
            case "morfologica": a.Morfologica = v; break;
            case "nitidez": a.Nitidez = v; break;
        }
    }

    public static Ajustes3D Efetivos(Config c, PerfilJogo? j, Faixas? f) =>
        AjustesGraficos.ComJogoAberto(c, j, () => OriginaisDeVideo.Ler(Caminhos.OriginaisDeVideo, f?.Pecas.PlacaDeVideo.Modelo ?? ""));

    // Perfil que não está em uso mostra o que ele guarda; o ativo, o que está valendo.
    public static Ajustes3D Efetivos(Config c, AlvoGrafico alvo, Faixas? f) => Efetivos(c, DoAlvo(c, alvo), f);

    static PerfilJogo? DoAlvo(Config c, AlvoGrafico alvo) =>
        alvo.Exe is { } exe ? c.Jogos.Lista.FirstOrDefault(x => x.Executavel == exe)
        : alvo.Perfil is { } p && p != c.PerfilAtivo ? new PerfilJogo { Perfil = p } : null;

    public static bool Ligado(Ajustes3D efetivos, string chave, Faixas? f) =>
        Chave(efetivos, chave) ?? f?.Campos.GetValueOrDefault("graficos." + chave)?.Atual == 1;

    public static bool Disponivel(Faixas? f, string chave) => f?.Campos.GetValueOrDefault("graficos." + chave) is { Disponivel: true };

    // Os que não funcionam juntos mudam na mesma gravação, e o aviso diz quais.
    public static Task<bool> Alternar(AlvoGrafico alvo, string chave, bool ligar, string ok, Action<Ajustes3D>? mais = null)
    {
        var c = App.Lig.Config;
        if (c is null) return Task.FromResult(false);
        var emUso = Efetivos(c, alvo, App.Lig.Faixas);
        var junto = AjustesGraficos.Acompanham(chave, ligar, k => Ligado(emUso, k, App.Lig.Faixas));
        foreach (var (k, v) in junto) ok += $" {NomeDe(k)}: {(v ? "ligado" : "desligado")} junto.";
        return Graficos(alvo, g =>
        {
            Chave(g, chave, ligar);
            if (chave == "chill" && ligar && emUso.LimiteQuadros is > 0 and var limite) AjustesGraficos.DefinirLimite(g, limite);
            foreach (var (k, v) in junto) Chave(g, k, v);
            mais?.Invoke(g);
        }, ok);
    }

    public static Task<bool> Graficos(AlvoGrafico alvo, Action<Ajustes3D> mudar, string? ok = null)
    {
        var c = App.Lig.Config;
        if (c is null) return Task.FromResult(false);
        var n = Json.Copia(c);
        if (alvo.Exe is { } exe)
        {
            var j = n.Jogos.Lista.FirstOrDefault(x => x.Executavel == exe);
            if (j is null) return Task.FromResult(false);
            j.Graficos ??= new Ajustes3D();
            mudar(j.Graficos);
            j.Graficos = AjustesGraficos.SoProprios(j.Graficos, SemProprios(c, j));
        }
        else if (alvo.Perfil is null || alvo.Perfil == n.PerfilAtivo) mudar(n.Jogos.Global);
        else
        {
            var p = n.Perfis.FirstOrDefault(x => x.Nome == alvo.Perfil);
            if (p is null) return Task.FromResult(false);
            mudar(p.Graficos ??= new Ajustes3D());
        }
        return Enviar(n, ok);
    }

    public static Ajustes3D SemProprios(Config c, PerfilJogo j) => Efetivos(c, new PerfilJogo { Perfil = j.Perfil }, App.Lig.Faixas);

    public static Task<bool> VoltarAoPerfil(string exe, string? recurso, string ok) =>
        Jogo(exe, j => { j.Graficos = recurso is null ? null : AjustesGraficos.Sem(j.Graficos, recurso); if (recurso is null) j.LimiteQuadros = null; }, ok);

    public static Task<bool> Jogo(string exe, Action<PerfilJogo> mudar, string? ok = null)
    {
        var c = App.Lig.Config;
        if (c is null) return Task.FromResult(false);
        var n = Json.Copia(c);
        var j = n.Jogos.Lista.FirstOrDefault(x => x.Executavel == exe);
        if (j is null) return Task.FromResult(false);
        mudar(j);
        return Enviar(n, ok);
    }

    public static async Task<bool> Enviar(Config n, string? ok = null)
    {
        var r = await App.Lig.Pedir("config.gravar", Ligacao.Args(("config", Json.Elemento(n)), ("origem", "jogos")));
        if (!r.Ok) { App.Janela?.Aviso(r.Erro ?? "Recusado.", true); return false; }
        var res = Json.Ler<ResultadoAplicar>(r.Dados);
        if (res is { Falhas.Count: > 0 }) App.Janela?.Aviso("Falhou: " + string.Join("; ", res.Falhas), true);
        else if (ok is not null) App.Janela?.Aviso(ok);
        return true;
    }

    public static bool NaLista(string exe) => App.Lig.Config is { } c && ListaDeJogos.DoArquivo(c, exe) is not null;

    public static async Task<string?> EscolherArquivo()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Programas (*.exe)|*.exe", Title = "Escolha o programa do jogo" };
        if (d.ShowDialog() != true) return null;
        var exe = d.FileName;
        return await Adicionar(exe, ListaDeJogos.NomeDoArquivo(exe)) ? exe : null;
    }

    public static async Task<bool> Adicionar(string exe, string nome)
    {
        var c = App.Lig.Config;
        if (c is null) { App.Janela?.Aviso($"{nome} não foi adicionado: o serviço do {Produto.Nome} não respondeu.", true); return false; }
        if (NaLista(exe))
        {
            App.Janela?.Aviso($"{nome} já está na lista.");
            return true;
        }
        return await Enviar(ListaDeJogos.ComJogo(c, exe, nome), $"{nome} adicionado. O perfil é aplicado ao abrir o jogo.");
    }

    public static Task<bool> Remover(string exe)
    {
        var c = App.Lig.Config;
        if (c is null) return Task.FromResult(false);
        return Enviar(ListaDeJogos.SemJogo(c, exe), "Jogo removido da lista.");
    }

    public static ConfigWindows WindowsAgora() => WindowsUsuario.Ler();

    public static bool? ValorWindows(ConfigWindows w, string campo) => campo switch
    {
        "modoJogo" => w.ModoJogo, "agendamentoGpu" => w.AgendamentoGpu, "otimizacaoJanela" => w.OtimizacaoJanela, "vrrJanela" => w.VrrJanela,
        "gravacaoFundo" => w.GravacaoFundo, "precisaoPonteiro" => w.PrecisaoPonteiro, "transparencia" => w.Transparencia, "naoPerturbeEmJogo" => w.NaoPerturbeEmJogo, _ => null,
    };
}
