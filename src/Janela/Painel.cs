using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SetupHub.Janela.Kit;
using SetupHub.Janela.Telas;
using SetupHub.Nucleo;

namespace SetupHub.Janela;

// Fechar esconde e devolve a memória ao Windows; reabrir é redesenhar.
sealed class Painel : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int t);
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr a, IntPtr b);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v);

    static readonly (string Id, string Nome, string Icone, int Grupo)[] Secoes =
    {
        ("inicio", "Início", "M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z", 0),
        ("perfis", "Perfis", "m12 3 9 5-9 5-9-5zM3 13l9 5 9-5", 0),
        ("jogos", "Jogos", "M7 4h10a5 5 0 0 1 5 5v3a4 4 0 0 1-7 2.6L14 13h-4l-1 1.6A4 4 0 0 1 2 12V9a5 5 0 0 1 5-5zM6 9h4M8 7v4", 0),
        ("processador", "Processador", "M6 6h12v12H6zM9.5 9.5h5v5h-5zM9 2v3M15 2v3M9 19v3M15 19v3M2 9h3M2 15h3M19 9h3M19 15h3", 1),
        ("placaDeVideo", "Placa de vídeo", "M2 6h20v11H2zM9 8.5a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM16.5 10a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3zM5 17v3", 1),
        ("ventoinhas", "Ventoinhas", "", 1),
        ("luz", "Luz", "M9 18h6M10 21h4M12 3a6 6 0 0 0-4 10.5c.8.8 1 1.5 1 2.5h6c0-1 .2-1.7 1-2.5A6 6 0 0 0 12 3z", 1),
        ("telas", "Monitores", "M3 4h18v12H3zM8 20h8M12 16v4", 1),
        ("energia", "Energia e Windows", "M13 2 4 14h7l-1 8 9-12h-7z", 2),
        ("sistema", "Sistema", "M3 3h18v18H3zM7 7h4v4H7zM15 7h2M15 11h2M7 15h10", 2),
        ("configuracoes", "Configurações", "M4 7h10M18 7h2M4 17h2M10 17h10M16 5v4M8 15v4", 3),
    };

    // Placa que aceita poucos ajustes de monitor não enche uma tela só para eles: ficam junto do sistema.
    public static bool MonitorNoSistema => App.Lig.Faixas is { } f && f.Pecas.PlacaDeVideo.Fabricante != Fabricante.Amd;
    public static string NomeDe(string id) => id == "sistema" && MonitorNoSistema ? "Sistema e monitor" : Secoes.First(s => s.Id == id).Nome;

    static bool NoMenu(string id) => id switch
    {
        "luz" => App.Lig.Faixas is not { } f || f.Placa.Luz is not null,
        "telas" => !MonitorNoSistema,
        _ => true,
    };

    const double MenuLargo = 196, MenuEstreito = 68, JanelaEstreita = 1130;

    sealed record Entrada(Botao Botao, TextBlock Nome, System.Windows.Shapes.Path Desenho);
    readonly Dictionary<string, Tela> telas = new();
    readonly Dictionary<string, Entrada> menu = new();
    // Todas as telas prontas ficam aqui, só uma à vista: trocar não remonta nada.
    Grid telasProntas = new();
    string atual = "inicio";
    Grid raiz = new();
    Busca busca = null!;
    ColumnDefinition colunaMenu = null!;
    ContentControl perfis = null!;
    string nomesPerfis = "";
    TextBlock titulo = null!, subtitulo = null!, avisoTexto = null!;
    Border aviso = null!;
    DispatcherTimer? avisoRelogio;
    UIElement? sobreposta;

    public Painel()
    {
        Title = Produto.Nome;
        // As telas são montadas para 1280 × 800, que por isso também é o maior tamanho.
        Width = 1280; Height = 800; MinWidth = 1024; MinHeight = 680; MaxWidth = 1280; MaxHeight = 800;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Recursos/setuphub.ico")); } catch { }
        Restaurar();
        SourceInitialized += (_, _) => { Barra(); SemMaximizar(); };
        // Sem o estilo de maximizar, o Windows ou outro programa ainda podem mandar a janela maximizar.
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
            else if (WindowState == WindowState.Minimized) Pausar();
            else Retomar();
        };
        Closing += Fechando;
        KeyDown += (_, e) => { if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control) { busca.Focar(); e.Handled = true; } };
        SizeChanged += (_, _) => AjustarLargura();
        Refazer();
        App.Lig.AoEstado += e => App.Interface(() => Estado(e));
        if (App.Lig.Estado is { } lido) _ = Historico.Preencher(lido);
        App.Lig.AoLigacao += on => App.Interface(() => { if (on && App.Lig.Estado is { } e) _ = Historico.Preencher(e); });
        App.Lig.AoConfig += c => App.Interface(() => { foreach (var t in telas.Values) t.NovaConfig(c); PintarPerfis(c); PintarCabecalho(); PrepararNoOcio(); });
        App.Lig.AoFaixas += f => App.Interface(() => { foreach (var t in telas.Values) t.NovasFaixas(f); PintarMenu(); PintarCabecalho(); });
        App.Lig.AoLigacao += on => App.Interface(() => { if (!on) Aviso("Reconectando ao serviço do SetupHub."); });
    }

    // Sem esse estilo, o Windows também deixa de maximizar pelo clique duplo na barra de título.
    void SemMaximizar()
    {
        const int Estilo = -16, BotaoMaximizar = 0x10000;
        var h = new WindowInteropHelper(this).Handle;
        SetWindowLongW(h, Estilo, GetWindowLongW(h, Estilo) & ~BotaoMaximizar);
    }

    void Barra()
    {
        var h = new WindowInteropHelper(this).Handle;
        int escuro = K.P.Claro ? 0 : 1;
        DwmSetWindowAttribute(h, 20, ref escuro, 4);
        var c = K.P.Menu.Color;
        int cor = c.R | c.G << 8 | c.B << 16;
        DwmSetWindowAttribute(h, 35, ref cor, 4);
        var t = K.P.Texto.Color;
        int texto = t.R | t.G << 8 | t.B << 16;
        DwmSetWindowAttribute(h, 36, ref texto, 4);
    }

    public void Refazer()
    {
        telas.Clear(); menu.Clear(); telasProntas = new Grid();
        Background = K.P.Fundo;
        TextElement.SetFontFamily(this, K.P.Corpo);
        TextElement.SetForeground(this, K.P.Texto);
        TextElement.SetFontSize(this, K.P.F(15));
        Resources[typeof(ScrollBar)] = Estilos.BarraRolagem();
        if (sobreposta is not null) raiz.Children.Remove(sobreposta);
        raiz = new Grid { Background = K.P.Fundo };
        raiz.ColumnDefinitions.Add(colunaMenu = new ColumnDefinition());
        raiz.ColumnDefinitions.Add(new ColumnDefinition());
        raiz.Children.Add(MontarMenu());
        var direita = new DockPanel();
        var cabecalho = MontarCabecalho();
        DockPanel.SetDock(cabecalho, Dock.Top);
        direita.Children.Add(cabecalho);
        direita.Children.Add(telasProntas);
        Grid.SetColumn(direita, 1);
        raiz.Children.Add(direita);
        avisoTexto = K.Nota("", 15, K.P.Texto);
        aviso = new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 22), Child = avisoTexto,
            Background = K.P.Sup2, BorderBrush = K.P.Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 10, 16, 10), Visibility = Visibility.Collapsed, MaxWidth = 760,
        };
        aviso.MouseLeftButtonUp += (_, _) => aviso.Visivel(false);
        Grid.SetColumnSpan(aviso, 2); Panel.SetZIndex(aviso, 1);
        raiz.Children.Add(aviso);
        Sobrepor(sobreposta);
        Content = raiz;
        if (IsLoaded) Barra();
        AjustarLargura();
        PintarPerfis(App.Lig.Config);
        PintarMenu();
        Ir(atual);
        PrepararNoOcio();
    }

    // Uma tela por vez, com o PC à toa: medida escondida agora, aparece sem espera depois.
    void PrepararNoOcio() => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
    {
        if (App.Lig.Config is null || App.Lig.Faixas is null || Secoes.FirstOrDefault(s => NoMenu(s.Id) && !telas.ContainsKey(s.Id)).Id is not { } id) return;
        var t = Pegar(id);
        t.Raiz.Visibility = Visibility.Hidden;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { if (atual != id) t.Raiz.Visivel(false); PrepararNoOcio(); });
    });

    Tela Pegar(string id)
    {
        if (telas.TryGetValue(id, out var t)) return t;
        try
        {
            t = Tela.Criar(id);
            t.Preparar();
            if (App.Lig.Faixas is { } f) t.NovasFaixas(f);
            if (App.Lig.Config is { } c) t.NovaConfig(c);
        }
        catch (Exception x)
        {
            RegistroJanela.Erro($"Montar a tela {id}", x);
            t = new TelaComErro(x.Message);
            t.Preparar();
        }
        telas[id] = t;
        t.Raiz.Visivel(false);
        telasProntas.Children.Add(t.Raiz);
        if (App.Lig.Estado is { } e) t.EstadoSeguro(e);
        return t;
    }

    public void Ir(string id, string? aba = null)
    {
        if (!NoMenu(id)) id = id == "telas" ? "sistema" : "inicio";
        var t = Pegar(id);
        if (id != atual && telas.TryGetValue(atual, out var anterior)) { anterior.Raiz.Visivel(false); anterior.Escondida(); }
        atual = id;
        if (aba is not null) t.AbrirAba(aba);
        t.Raiz.Visivel(true);
        if (AVista) t.Mostrada();
        PintarMenu();
        PintarCabecalho();
    }

    void PintarPerfis(Config? c)
    {
        if (c is null) return;
        var nomes = c.Perfis.Select(p => p.Nome).ToList();
        var chave = string.Join("\n", nomes);
        bool lista = nomes.Count > 4 || nomes.Sum(n => n.Length) > 36;
        if (chave != nomesPerfis || perfis.Content is null)
        {
            nomesPerfis = chave;
            static void Aplicar(string n) => _ = Tela.Fazer("perfil.aplicar", Ligacao.Args(("nome", n), ("origem", "janela")));
            if (lista) { var e = new Escolha(K.P.Medio, nomes.Select(n => (n, n))); e.Escolheu += Aplicar; perfis.Content = e; }
            else { var s = new Segmentado(nomes.Select(n => (n, n))); s.Escolheu += Aplicar; perfis.Content = s; }
        }
        if (perfis.Content is Escolha escolha) escolha.Selecionar(c.PerfilAtivo);
        else ((Segmentado)perfis.Content).Selecionar(c.PerfilAtivo);
    }

    void PintarCabecalho()
    {
        if (!telas.TryGetValue(atual, out var t)) return;
        titulo.Text = NomeDe(atual);
        subtitulo.Text = t.Subtitulo;
    }

    Grid MontarCabecalho()
    {
        titulo = K.T("", 28, K.P.Texto, FontWeights.SemiBold);
        subtitulo = K.T("", 15, K.P.Apagado);
        subtitulo.Margin = new Thickness(0, 7, 0, 0);
        busca = new Busca(a => { Ir(a.Tela, a.Aba); if (a.Aba is null) telas[atual].VoltarAoInicio(); Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => telas[atual].Destacar(a.Nome)); });
        perfis = new ContentControl { VerticalAlignment = VerticalAlignment.Center, Focusable = false };
        var g = K.Grade("auto * auto auto", 12, titulo, subtitulo, busca, perfis);
        g.Height = K.P.E(72); g.Margin = new Thickness(24, 0, 24, 0);
        return g;
    }

    void AjustarLargura()
    {
        bool estreita = Width < JanelaEstreita;
        colunaMenu.Width = new GridLength(estreita ? MenuEstreito : K.P.L(MenuLargo));
        busca.Width = estreita ? 176 : K.P.L(212);
        foreach (var e in menu.Values)
        {
            e.Nome.Visivel(!estreita);
            e.Botao.ToolTip = estreita ? e.Nome.Text : null;
            e.Botao.Padding = new Thickness(estreita ? 14 : 12, 0, 8, 0);
        }
    }

    Border MontarMenu()
    {
        var P = K.P;
        var itens = new DockPanel { LastChildFill = false };
        int grupo = 0;
        foreach (var (id, nome, icone, g) in Secoes)
        {
            var texto = K.T(nome);
            texto.Margin = new Thickness(12, 0, 0, 0);
            var desenho = new System.Windows.Shapes.Path { StrokeThickness = 1.7, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            if (icone.Length > 0) desenho.Data = Geometry.Parse(icone);
            else { desenho.Data = Helice.Pas(10.5); desenho.RenderTransform = new TranslateTransform(12, 12); }
            var b = new Botao
            {
                Height = P.E(38), Margin = new Thickness(0, g != grupo && g < 3 ? 14 : 0, 0, 2), Sobre = P.Claro ? P.Poco : P.Sup,
                Child = K.Grade("auto *", 0, new Viewbox { Width = 20, Height = 20, Child = new Canvas { Width = 24, Height = 24, Children = { desenho } } }, texto),
            };
            b.Clique += () => { Ir(id); telas[atual].VoltarAoInicio(); };
            DockPanel.SetDock(b, g == 3 ? Dock.Bottom : Dock.Top);
            itens.Children.Add(b);
            menu[id] = new Entrada(b, texto, desenho);
            grupo = g;
        }
        return new Border { Background = P.Menu, Padding = new Thickness(10, 12, 10, 10), Child = itens };
    }

    void PintarMenu()
    {
        if (!NoMenu(atual)) { Ir("inicio"); return; }
        foreach (var (id, e) in menu)
        {
            bool on = id == atual;
            var cor = on ? K.P.Texto : K.P.Secundario;
            e.Botao.Visivel(NoMenu(id));
            e.Botao.Fundo = on ? K.P.Claro ? K.P.Sup : K.P.Sup2 : Brushes.Transparent;
            e.Nome.Text = NomeDe(id);
            e.Nome.Foreground = cor;
            e.Nome.FontWeight = on ? FontWeights.Medium : FontWeights.Normal;
            if (id == "ventoinhas") e.Desenho.Fill = cor; else e.Desenho.Stroke = cor;
        }
    }

    void Estado(Estado e)
    {
        Historico.Receber(e);
        if (!AVista) return;
        if (telas.TryGetValue(atual, out var t)) t.EstadoSeguro(e);
        PintarCabecalho();
        foreach (var (k, x) in telas) if (k != atual) x.EstadoPendente = e;
    }

    // Para o relatório de suporte: cada tela que o menu mostra, desenhada fora da vista no tamanho atual da área das telas.
    // A tela à vista é desenhada onde está; as outras ganham um quadro provisório com as mesmas fontes e cores da janela.
    public async Task<List<(string Id, byte[] Png)>> Imagens()
    {
        double largura = telasProntas.ActualWidth > 0 ? telasProntas.ActualWidth : Width - MenuLargo;
        double altura = telasProntas.ActualHeight > 0 ? telasProntas.ActualHeight : Height - 72;
        var ids = Secoes.Select(s => s.Id).Where(NoMenu).ToList();
        foreach (var id in ids)
        {
            var t = Pegar(id);
            if (id == atual) continue;
            if (App.Lig.Estado is { } e) t.EstadoSeguro(e);
            t.Mostrada();
        }
        // Algumas telas pedem dados ao serviço quando aparecem (consumo do dia, memória); a espera deixa as respostas chegarem.
        await Task.Delay(800);
        var r = new List<(string, byte[])>();
        foreach (var id in ids)
        {
            var t = telas[id];
            try { r.Add((id, Desenhar(t, id, largura, altura))); }
            catch (Exception x) { RegistroJanela.Erro($"Desenhar a tela {id} para o relatório", x); }
            if (id != atual) t.Escondida();
        }
        return r;
    }

    byte[] Desenhar(Tela t, string id, double largura, double altura)
    {
        var P = K.P;
        var cabecalho = new Border { Child = K.Grade("auto *", 12, K.T(NomeDe(id), 28, P.Texto, FontWeights.SemiBold), K.T(t.Subtitulo, 15, P.Apagado)), Padding = new Thickness(24, 16, 24, 14) };
        var cabecalhoImagem = Imagem(Provisorio(cabecalho, largura, double.PositiveInfinity, 0));

        BitmapSource corpo;
        if (id == atual) corpo = Imagem(telasProntas);
        else
        {
            telasProntas.Children.Remove(t.Raiz);
            t.Raiz.Visivel(true);
            var quadro = Provisorio(t.Raiz, largura, double.PositiveInfinity, altura);
            try { corpo = Imagem(quadro); }
            finally { quadro.Child = null; t.Raiz.Visivel(false); telasProntas.Children.Add(t.Raiz); }
        }

        var desenho = new DrawingVisual();
        using (var d = desenho.RenderOpen())
        {
            d.DrawRectangle(P.Fundo, null, new Rect(0, 0, largura, cabecalhoImagem.Height + corpo.Height));
            d.DrawImage(cabecalhoImagem, new Rect(0, 0, cabecalhoImagem.Width, cabecalhoImagem.Height));
            d.DrawImage(corpo, new Rect(0, cabecalhoImagem.Height, corpo.Width, corpo.Height));
        }
        var final = new RenderTargetBitmap((int)Math.Ceiling(largura), (int)Math.Ceiling(cabecalhoImagem.Height + corpo.Height), 96, 96, PixelFormats.Pbgra32);
        final.Render(desenho);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(final));
        using var ms = new MemoryStream();
        png.Save(ms);
        return ms.ToArray();
    }

    // Altura livre: a tela inteira aparece, inclusive a parte que pede rolagem na janela.
    Border Provisorio(UIElement filho, double largura, double alturaLivre, double alturaMinima)
    {
        var quadro = new Border { Width = largura, Background = K.P.Fundo, Child = filho, UseLayoutRounding = true };
        TextElement.SetFontFamily(quadro, K.P.Corpo);
        TextElement.SetForeground(quadro, K.P.Texto);
        TextElement.SetFontSize(quadro, K.P.F(15));
        TextOptions.SetTextFormattingMode(quadro, TextFormattingMode.Ideal);
        quadro.Resources[typeof(ScrollBar)] = Estilos.BarraRolagem();
        quadro.Measure(new Size(largura, alturaLivre));
        double altura = Math.Clamp(quadro.DesiredSize.Height, alturaMinima, 6000);
        quadro.Height = altura;
        quadro.Measure(new Size(largura, altura));
        quadro.Arrange(new Rect(0, 0, largura, altura));
        quadro.UpdateLayout();
        return quadro;
    }

    // Pelo pincel e não direto: desenhado direto, um elemento dentro da janela sai deslocado pela posição que ocupa nela.
    // O recorte é a área do próprio elemento, contada a partir do deslocamento dele no quadro de cima: sem recorte,
    // o pincel usa só a parte desenhada e perde margens e bordas.
    static RenderTargetBitmap Imagem(FrameworkElement e)
    {
        double w = Math.Ceiling(e.ActualWidth), h = Math.Ceiling(e.ActualHeight);
        var inicio = VisualTreeHelper.GetOffset(e);
        var desenho = new DrawingVisual();
        var pincel = new VisualBrush(e) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(inicio.X, inicio.Y, w, h) };
        using (var d = desenho.RenderOpen()) d.DrawRectangle(pincel, null, new Rect(0, 0, w, h));
        var b = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
        b.Render(desenho);
        return b;
    }

    string? versaoSobreposta;

    // A tela já aberta não é trocada: um download em andamento nela seria perdido.
    public void MostrarNovaVersao(VersaoNova v)
    {
        if (sobreposta is not null && versaoSobreposta == v.Versao) return;
        versaoSobreposta = v.Versao;
        Sobrepor(new Telas.NovaVersao(v, () => { versaoSobreposta = null; Sobrepor(null); }).Raiz);
    }

    public void Sobrepor(UIElement? e)
    {
        if (sobreposta is not null) raiz.Children.Remove(sobreposta);
        sobreposta = e;
        if (e is null) return;
        Grid.SetColumnSpan(e, 2);
        raiz.Children.Add(e);
    }

    public void Aviso(string texto, bool importante = false)
    {
        avisoTexto.Text = texto;
        avisoTexto.Foreground = importante ? K.P.Morno : K.P.Texto;
        aviso.Visivel(true);
        avisoRelogio?.Stop();
        avisoRelogio = new DispatcherTimer { Interval = TimeSpan.FromSeconds(importante ? 12 : 6) };
        avisoRelogio.Tick += (_, _) => { aviso.Visivel(false); avisoRelogio.Stop(); };
        avisoRelogio.Start();
    }

    public void Mostrar()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Retomar();
    }

    bool AVista => IsVisible && WindowState != WindowState.Minimized;

    void Retomar()
    {
        telasProntas.Visibility = Visibility.Visible;
        if (!IsVisible || !telas.TryGetValue(atual, out var t)) return;
        if (App.Lig.Estado is { } e) t.EstadoPendente = e;
        t.Mostrada();
    }

    // Para o Windows a janela minimizada continua visível: sem ocultar o conteúdo, as animações seguiriam rodando.
    void Pausar()
    {
        telasProntas.Visibility = Visibility.Hidden;
        if (telas.TryGetValue(atual, out var t)) t.Escondida();
    }

    void Fechando(object? s, CancelEventArgs e)
    {
        e.Cancel = true;
        Salvar();
        Hide();
        if (telas.TryGetValue(atual, out var t)) t.Escondida();
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            GC.Collect(2, GCCollectionMode.Optimized, false);
            SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
        });
    }

    string ArquivoPosicao => Path.Combine(Caminhos.Usuario, "janela.txt");

    void Restaurar()
    {
        try
        {
            var p = File.ReadAllText(ArquivoPosicao).Split(';').Select(double.Parse).ToArray();
            if (p.Length == 5 && p[2] >= MinWidth && p[3] >= MinHeight)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = p[0]; Top = p[1]; Width = p[2]; Height = p[3];
                if (Left > SystemParameters.VirtualScreenWidth - 100 || Top > SystemParameters.VirtualScreenHeight - 100) WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
        }
        catch { }
    }

    void Salvar()
    {
        try
        {
            var r = RestoreBounds;
            if (r.IsEmpty) return;
            Directory.CreateDirectory(Caminhos.Usuario);
            File.WriteAllText(ArquivoPosicao, string.Join(';', r.Left, r.Top, r.Width, r.Height, WindowState == WindowState.Maximized ? 1 : 0));
        }
        catch { }
    }
}
