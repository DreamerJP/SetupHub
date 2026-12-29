using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Configuracoes : Tela
{
    Escolha tema = null!, densidade = null!;
    Deslizante texto = null!;
    CorEscolha corCpu = null!, corGpu = null!;
    Cartao cartaoAlertas = null!;
    readonly List<(string chave, Linha linha, CampoNum valor, Chave ligado)> alertas = new();
    Chave comWindows = null!, numeros = null!, semIcone = null!;
    Linha linhaSemIcone = null!;
    TextBlock servico = null!, controle = null!;
    Botao procurar = null!, relatorio = null!;
    WrapPanel quadros = null!;

    protected override FrameworkElement Montar()
    {
        quadros = new WrapPanel { Margin = new Thickness(0, 0, -8, 2) };
        return new Pilha(Paleta.Vao,
            new Lado(Paleta.Vao, 2, MontarAparencia(), cartaoAlertas = new Cartao("Alertas", null), MontarInicializacao(), MontarSobre()),
            new Cartao("Quadros do Início", K.T("ordem definida ao arrastar", 13, P.Apagado), quadros));
    }

    Cartao MontarAparencia()
    {
        tema = new Escolha(P.Medio, new[] { ("escuro", "Escuro"), ("claro", "Claro"), ("windows", "Do Windows") });
        tema.Escolheu += v => _ = Gravar(c => c.Aparencia.Tema = v);
        densidade = new Escolha(P.Medio, new[] { ("compacta", "Compacto"), ("confortavel", "Confortável") });
        densidade.Escolheu += v => _ = Gravar(c => c.Aparencia.Densidade = v);
        texto = new Deslizante(90, 130, 5, v => $"{v:0}%", P.Longo);
        texto.Mudou += v => _ = Gravar(c => c.Aparencia.TamanhoTexto = (int)v);
        corCpu = new CorEscolha();
        corCpu.Escolheu += v => _ = Gravar(c => c.Aparencia.CorProcessador = v);
        corGpu = new CorEscolha();
        corGpu.Escolheu += v => _ = Gravar(c => c.Aparencia.CorPlacaDeVideo = v);
        return new Cartao("Aparência", null,
            new Linha("Tema", null, tema), new Linha("Espaçamento", null, densidade), new Linha("Tamanho do texto", null, texto),
            new Linha("Cor do processador", null, corCpu), new Linha("Cor da placa de vídeo", null, corGpu));
    }

    static string NomeAlerta(Alerta a) => a.Tipo switch
    {
        "ventoinha-parada" => "Ventoinha sem girar",
        "queda-clock" => "Queda de clock por calor",
        _ => a.Sensor switch
        {
            "cpu.temp" => "Temperatura do processador", "gpu.quente" => "Temperatura da placa de vídeo", "gpu.temp" => "Temperatura do núcleo da placa de vídeo",
            "gpu.memoria" => "Temperatura da memória de vídeo", "placa.sistema" => "Temperatura do sistema", "placa.vrm" => "Temperatura dos reguladores",
            "placa.chipset" => "Temperatura do chipset", "ssd.temp" => "Temperatura do SSD", _ => a.Sensor,
        },
    };

    void PintarAlertas(Config c)
    {
        static string Chave(Alerta a) => a.Tipo + a.Sensor;
        if (!alertas.Select(a => a.chave).SequenceEqual(c.Alertas.Select(Chave)))
        {
            foreach (var a in alertas) cartaoAlertas.Corpo.Children.Remove(a.linha);
            alertas.Clear();
            for (int i = 0; i < c.Alertas.Count; i++)
            {
                int k = i;
                var nome = NomeAlerta(c.Alertas[i]);
                var ligado = new Chave();
                ligado.Mudou += on => _ = Gravar(cf => cf.Alertas[k].Ligado = on, $"{nome}: alerta {(on ? "ligado" : "desligado")}.");
                var valor = new CampoNum("°C") { AceitaVazio = c.Alertas[i].Tipo == "temperatura" };
                valor.Confirmou += v => _ = v is double t ? Gravar(cf => cf.Alertas[k].Acima = t, $"{nome}: alerta em {t:0} °C.")
                    : Gravar(cf => cf.Alertas[k].PeloLimite = true, $"{nome}: alerta definido pelo limite da peça.");
                valor.Visivel(c.Alertas[i].Tipo != "ventoinha-parada");
                var linha = new Linha(nome, null, K.Lin(12, valor, ligado));
                alertas.Add((Chave(c.Alertas[i]), linha, valor, ligado));
                cartaoAlertas.Com(linha);
            }
        }
        foreach (var (a, l) in c.Alertas.Zip(alertas))
        {
            l.valor.Definir(a.Acima);
            l.valor.IsEnabled = a.Ligado;
            l.ligado.Ligada = a.Ligado;
            l.linha.Sub = a.Tipo != "temperatura" ? null : a.PeloLimite ? "definida pelo limite da peça" : "campo vazio: limite da peça";
        }
    }

    Cartao MontarInicializacao()
    {
        comWindows = new Chave();
        comWindows.Mudou += on => _ = Gravar(c => c.Aparencia.AbrirComWindows = on, on ? "O SetupHub inicia com o Windows, minimizado na bandeja."
            : "O SetupHub não inicia mais com o Windows. O serviço mantém ventoinhas e luz; placa de vídeo, telas e sobreposição aguardam a abertura da janela.");
        numeros = new Chave();
        numeros.Mudou += on => _ = Gravar(c => c.Aparencia.TemperaturasNaBandeja = on, on ? "Temperaturas exibidas ao lado do relógio." : "Temperaturas removidas da barra de tarefas.");
        semIcone = new Chave();
        semIcone.Mudou += on => _ = Gravar(c => c.Aparencia.EsconderIconeBandeja = on, on ? "Ícone do SetupHub oculto. Acesso pelo ícone de temperatura." : "Ícone do SetupHub exibido na bandeja.");
        return new Cartao("Inicialização e bandeja", null,
            new Linha("Abrir com o Windows", "minimizado na bandeja", comWindows),
            new Linha("Temperaturas ao lado do relógio", null, numeros),
            linhaSemIcone = new Linha("Ocultar o ícone do SetupHub", "acesso pelo ícone de temperatura", semIcone));
    }

    Cartao MontarSobre()
    {
        servico = K.T("–"); controle = K.T("–");
        procurar = Botao.Contorno("Procurar atualização", () => _ = Procurar());
        relatorio = Botao.Contorno("Salvar", () => _ = SalvarRelatorio());
        return new Cartao("Sobre o " + Produto.Nome, null,
            new Linha("Versão " + Produto.Versao, "busca automática diária", procurar),
            new Linha("Serviço em segundo plano", null, servico),
            new Linha("Controle das ventoinhas", null, controle),
            new Linha("Relatório para suporte", "salvo na Área de Trabalho", relatorio));
    }

    async Task Procurar()
    {
        procurar.IsEnabled = false;
        try { await Atualizador.Procurar(true); }
        finally { procurar.IsEnabled = true; }
    }

    // A janela grava o arquivo: o serviço roda em outra conta e não escolhe pasta do usuário.
    async Task SalvarRelatorio()
    {
        relatorio.IsEnabled = false;
        try
        {
            var r = await App.Lig.Pedir("registro.relatorio", null, 60000);
            if (!r.Ok || Json.Ler<string>(r.Dados) is not { } conteudo) { App.Janela?.Aviso("Relatório não gerado: " + (r.Erro ?? "o serviço não respondeu."), true); return; }
            var arquivo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{Produto.Nome}-relatorio-{DateTime.Now:yyyyMMdd-HHmm}.zip");
            await File.WriteAllBytesAsync(arquivo, Convert.FromBase64String(conteudo));
            var errosJanela = Path.Combine(Caminhos.Usuario, "erros.txt");
            var imagens = App.Janela is { } janela ? await janela.Imagens() : new();
            using (var zip = ZipFile.Open(arquivo, ZipArchiveMode.Update))
            {
                if (File.Exists(errosJanela)) zip.CreateEntryFromFile(errosJanela, "erros-janela.txt");
                for (int i = 0; i < imagens.Count; i++)
                {
                    using var destino = zip.CreateEntry($"telas/{i + 1:00}-{imagens[i].Id}.png", CompressionLevel.NoCompression).Open();
                    destino.Write(imagens[i].Png);
                }
            }
            App.Janela?.Aviso($"Relatório salvo na Área de Trabalho: {Path.GetFileName(arquivo)}.");
        }
        catch (Exception e)
        {
            RegistroJanela.Erro("Salvar relatório", e);
            App.Janela?.Aviso("Relatório não gerado: " + e.Message, true);
        }
        finally { relatorio.IsEnabled = true; }
    }

    void PintarSobre()
    {
        servico.Text = App.Lig.Ligada ? "ativo" : "parado";
        servico.Foreground = App.Lig.Ligada ? P.Texto : P.Quente;
        var semControle = Est?.Avisos.FirstOrDefault(a => a.StartsWith("Ventoinhas sem controle"));
        var soLeitura = Recusado("ventoinhas.placa") ? Campo("ventoinhas.placa")!.Motivo ?? "" : null;
        controle.Text = Est is null ? "–" : semControle is not null ? "BIOS, sem acesso à placa" : soLeitura is not null ? "BIOS, só leitura" : Produto.Nome;
        controle.Foreground = semControle is null && soLeitura is null ? P.Texto : P.Morno;
        controle.ToolTip = semControle ?? soLeitura;
    }

    void PintarQuadros(Config c)
    {
        var nomes = Padroes.Quadros.ToDictionary(x => x.Tipo, x => x.Nome);
        var visiveis = c.Aparencia.Inicio.Where(q => nomes.ContainsKey(q.Tipo) && Inicio.Existe(q.Tipo)).ToList();
        quadros.Children.Clear();
        foreach (var q in visiveis)
        {
            var tipo = q.Tipo;
            var b = new Botao
            {
                Height = P.E(36), Padding = new Thickness(10, 0, 14, 0), Margin = new Thickness(0, 0, 8, 8), Fundo = P.Poco, BorderBrush = P.Borda, BorderThickness = new Thickness(1),
                AllowDrop = true, Child = K.Lin(9, new Caixa(q.Visivel), K.T(nomes[tipo])),
            };
            b.Clique += () => _ = Gravar(cf => { var x = cf.Aparencia.Inicio.First(i => i.Tipo == tipo); x.Visivel = !x.Visivel; });
            Point? inicio = null;
            b.PreviewMouseLeftButtonDown += (_, e) => inicio = e.GetPosition(b);
            b.PreviewMouseMove += (_, e) =>
            {
                if (inicio is not { } p || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(b) - p).Length < SystemParameters.MinimumHorizontalDragDistance * 2) return;
                inicio = null;
                DragDrop.DoDragDrop(b, tipo, DragDropEffects.Move);
            };
            b.DragEnter += (_, _) => b.BorderBrush = P.Texto;
            b.DragLeave += (_, _) => b.BorderBrush = P.Borda;
            b.Drop += (_, e) => { if (e.Data.GetData(typeof(string)) is string de && de != tipo) _ = Mover(de, tipo); };
            b.KeyDown += (_, e) =>
            {
                int passo = e.Key switch { Key.Left => -1, Key.Right => 1, _ => 0 }, k = visiveis.FindIndex(x => x.Tipo == tipo) + passo;
                if (passo == 0 || Keyboard.Modifiers != ModifierKeys.Control || k < 0 || k >= visiveis.Count) return;
                e.Handled = true;
                _ = Mover(tipo, visiveis[k].Tipo);
            };
            quadros.Children.Add(b);
        }
    }

    static Task Mover(string de, string para) => Gravar(c =>
    {
        var l = c.Aparencia.Inicio;
        int a = l.FindIndex(x => x.Tipo == de), b = l.FindIndex(x => x.Tipo == para);
        if (a < 0 || b < 0) return;
        var q = l[a];
        l.RemoveAt(a);
        l.Insert(b, q);
    });

    public override void NovaConfig(Config c)
    {
        var a = c.Aparencia;
        tema.Selecionar(a.Tema);
        densidade.Selecionar(a.Densidade);
        texto.Valor = a.TamanhoTexto;
        corCpu.Definir(a.CorProcessador);
        corGpu.Definir(a.CorPlacaDeVideo);
        PintarAlertas(c);
        comWindows.Ligada = a.AbrirComWindows;
        numeros.Ligada = a.TemperaturasNaBandeja;
        semIcone.Ligada = a.EsconderIconeBandeja;
        linhaSemIcone.Ligada = a.TemperaturasNaBandeja;
        PintarQuadros(c);
    }

    public override void NovasFaixas(Faixas f)
    {
        PintarSobre();
        if (Cfg is { } c) PintarQuadros(c);
    }

    public override void Estado(Estado e) => PintarSobre();
}
