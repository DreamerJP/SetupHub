using SetupHub.Nucleo;
using SetupHub.Janela.Agente.PlacasDeVideo;

namespace SetupHub.Janela.Agente;

sealed class AgenteSessao : IDisposable
{
    readonly Ligacao lig;
    IPlacaDeVideo video = PlacaDeVideoPorFabricante.Para(PecasPc.Identificar().PlacaDeVideo);
    readonly IFonteAtualizacoes? atualizacoes = FonteAtualizacoesPorFabricante.Para(PecasPc.Identificar().PlacaMae);
    public string? PaginaAtualizacoes => atualizacoes?.Pagina;
    readonly Som som = new();
    Atalhos? atalhos;
    Timer? relogio, relogioSom;
    Sobreposicao sobre = new();
    readonly SemaphoreSlim travaAtalho = new(1, 1);
    long proximaNotificacao;
    readonly IntPtr janela;
    public Action<string>? Avisar;
    bool videoPronto;
    readonly SemaphoreSlim travaVideo = new(1, 1);
    CancellationTokenSource? assistenteGpu;
    IDisposable? vigiaDeVideo;
    Timer? relogioDeVideo;
    int tentativasDeVideo;

    public AgenteSessao(Ligacao lig, IntPtr janela)
    {
        this.lig = lig;
        this.janela = janela;
    }

    public void Iniciar()
    {
        lig.Agente = Tratar;
        _ = Task.Run(() => { monitoresAbertos = TelasWindows.Ligacoes(); videoPronto = video.Abrir(); });
        relogioDeVideo = new Timer(_ => _ = TrocarVideo(), null, Timeout.Infinite, Timeout.Infinite);
        vigiaDeVideo = AdaptadoresVideo.Vigiar(() => { tentativasDeVideo = 0; try { relogioDeVideo.Change(5000, Timeout.Infinite); } catch (ObjectDisposedException) { } });
        relogio = new Timer(_ => Ciclo(), null, 1000, 1000);
        relogioSom = new Timer(_ => CicloSom(), null, 1000, 50);
        lig.AoConfig += c => App.Interface(() => DefinirAtalhos(c));
        lig.AoAviso += (tipo, texto) => { if (tipo == "jogo" && lig.Config?.Windows.NaoPerturbeEmJogo == true) WindowsUsuario.NaoPerturbe(texto.StartsWith("aberto:")); };
        lig.AoEstado += ConferirNaoPerturbe;
    }

    void ConferirNaoPerturbe(Estado e)
    {
        lig.AoEstado -= ConferirNaoPerturbe;
        if (e.Jogo is null) WindowsUsuario.NaoPerturbe(false);
    }

    int voltas;
    int limite;
    bool rivaTunerConhecido;

    void ConferirRivaTuner()
    {
        if (!rivaTunerConhecido || !Rtss.Instalado) return;
        if (sobre.Ligada || limite > 0) Rtss.Abrir();
        else if (Rtss.Rodando && !Rtss.TelaAberta && !Rtss.EmUso()) _ = lig.Pedir("agente.rivatunerFechar", null, 15000);
    }

    void Ciclo()
    {
        try
        {
            if (voltas++ % 5 == 0) ConferirRivaTuner();
            var g = new LeituraGpu();
            if (videoPronto) video.Ler(g);
            var (fps, ms) = Rtss.Quadros();
            fps ??= videoPronto ? video.Fps() : null;
            _ = lig.Pedir("agente.gpu", Ligacao.Args(("gpu", Json.Elemento(g)), ("fps", fps?.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("ocioso", WindowsUsuario.SegundosOcioso().ToString("0", System.Globalization.CultureInfo.InvariantCulture))), 3000);
            if (sobre.Ligada && lig.Estado is { } e && Rtss.Rodando)
            {
                var texto = Rtss.Montar(sobre, e, fps, ms);
                Rtss.Texto(texto.Length > 0 ? texto : " ");
            }
            if (voltas % 5 == 0 && Rtss.Rodando) Rtss.Mostrar(sobre.Ligada);
            if (voltas % 5 == 0) ConferirMonitores();
        }
        catch (Exception e) { RegistroJanela.Erro("Leitura da placa de vídeo e sobreposição", e); }
    }

    string monitoresVistos = "", monitoresAbertos = "";

    // Só reabre quando duas conferências seguidas coincidem: o monitor pode ir e voltar mais de uma vez até firmar a ligação.
    void ConferirMonitores()
    {
        if (!videoPronto) return;
        var agora = TelasWindows.Ligacoes();
        bool firme = agora == monitoresVistos;
        monitoresVistos = agora;
        if (!firme || agora == monitoresAbertos) return;
        monitoresAbertos = agora;
        _ = Task.Run(ReabrirVideo);
    }

    long driverLidoEm;

    // Sem reabrir, o kit da AMD continua respondendo os valores de antes de uma mudança feita no Adrenalin.
    void AtualizarLeituraDoDriver()
    {
        driverLidoEm = Environment.TickCount64;
        if (!videoPronto || video.Reabrir()) return;
        monitoresAbertos = "";
        RegistroJanela.Erro("Reabrir a placa de vídeo para ler os ajustes atuais", new InvalidOperationException(video.Motivo));
    }

    async Task ReabrirVideo()
    {
        await travaVideo.WaitAsync();
        try { if (!video.Reabrir()) monitoresAbertos = ""; }
        catch (Exception e) { RegistroJanela.Erro("Reabrir a placa de vídeo depois de mudança no monitor", e); }
        finally { travaVideo.Release(); }
        await lig.RelerFaixas();
    }

    async Task TrocarVideo()
    {
        try
        {
            var placa = PecasPc.Identificar().PlacaDeVideo;
            if (placa.Modelo.Length == 0) return;
            await travaVideo.WaitAsync();
            try
            {
                videoPronto = false;
                video.Dispose();
                video = PlacaDeVideoPorFabricante.Para(placa);
                videoPronto = await Task.Run(video.Abrir);
            }
            finally { travaVideo.Release(); }
            bool falhou = !videoPronto && video is not PlacaDeVideoSemAjustes;
            int tentativa = falhou ? tentativasDeVideo++ : 0;
            if (falhou && tentativa < 3) relogioDeVideo?.Change(30000, Timeout.Infinite);
            if (tentativa == 0) await lig.Pedir("agente.registrar");
        }
        catch (Exception e) { RegistroJanela.Erro("Reabrir a placa de vídeo depois de troca de placa ou de driver", e); }
    }

    // O efeito Música precisa do volume 20 vezes por segundo; só mede quando alguma saída usa o efeito.
    void CicloSom()
    {
        var c = lig.Config;
        if (c is null || !c.Luz.Ligada) return;
        if (!c.Luz.Saidas.Any(s => Telas.AcoesLuz.EfeitoDa(c, s.Id).Tipo == "musica")) return;
        var n = som.Nivel();
        _ = lig.Pedir("agente.som", Ligacao.Args(("nivel", n.ToString(System.Globalization.CultureInfo.InvariantCulture))), 1000);
    }

    // Valor real do driver, não o guardado.
    public async Task<List<AjusteTela>> LerTelas()
    {
        if (!videoPronto) return new();
        await travaVideo.WaitAsync();
        try { return await Task.Run(video.LerTelas); } finally { travaVideo.Release(); }
    }

    void DefinirAtalhos(Config c)
    {
        atalhos ??= new Atalhos();
        var mapa = new Dictionary<string, Action>();
        foreach (var p in c.Perfis.Where(p => !string.IsNullOrEmpty(p.Atalho)))
        {
            var nome = p.Nome;
            var plano = p.Areas.Contains("energia") ? p.Energia?.Plano : null;
            mapa[p.Atalho!] = () => _ = AplicarPerfilAtalho(nome, plano);
        }
        if (c.Jogos.Sobreposicao.Atalho.Length > 0 && !mapa.ContainsKey(c.Jogos.Sobreposicao.Atalho))
            mapa[c.Jogos.Sobreposicao.Atalho] = () =>
            {
                bool ligar = !(lig.Config?.Jogos.Sobreposicao.Ligada ?? sobre.Ligada);
                Rtss.Mostrar(ligar);
                _ = lig.Pedir("definir", Ligacao.Args(("caminho", "jogos.sobreposicao.ligada"), ("valor", ligar ? "true" : "false")));
            };
        atalhos.Definir(mapa);
        if (atalhos.Recusados.Count > 0) Avisar?.Invoke("Atalhos em uso por outro programa: " + string.Join(", ", atalhos.Recusados));
    }

    async Task AplicarPerfilAtalho(string nome, string? plano)
    {
        var nomePlano = plano is null ? null : Padroes.NomePlano(plano);
        long solicitacao = nomePlano is null ? 0 : Interlocked.Increment(ref proximaNotificacao);
        if (nomePlano is not null) NotificarPlanoPendente(nomePlano, solicitacao);
        await travaAtalho.WaitAsync();
        try
        {
            var r = await lig.Pedir("perfil.aplicar", Ligacao.Args(("nome", nome), ("origem", "atalho de teclado")));
            if (nomePlano is null) return;
            if (!r.Ok) { NotificarFalhaPlano(nomePlano, solicitacao); return; }
            if (Json.Ler<ResultadoAplicar>(r.Dados)?.Areas.TryGetValue("energia", out var resultado) == true && resultado != "aplicado e conferido")
                NotificarFalhaPlano(nomePlano, solicitacao);
            else
                ConfirmarPlano(nomePlano, solicitacao);
        }
        catch
        {
            if (nomePlano is not null) NotificarFalhaPlano(nomePlano, solicitacao);
        }
        finally { travaAtalho.Release(); }
    }

    static void NotificarPlanoPendente(string plano, long solicitacao) => App.Interface(() => App.Notificacao.MostrarPlanoPendente(plano, solicitacao));
    static void ConfirmarPlano(string plano, long solicitacao) => App.Interface(() => App.Notificacao.ConfirmarPlano(plano, solicitacao));
    static void NotificarFalhaPlano(string plano, long solicitacao) => App.Interface(() => App.Notificacao.MostrarFalhaPlano(plano, solicitacao));

    async Task<Mensagem> Tratar(Mensagem m)
    {
        switch (m.Comando)
        {
            case "agente.faixas":
            {
                await EsperarVideo();
                var f = new Faixas();
                await travaVideo.WaitAsync();
                try { if (Environment.TickCount64 - driverLidoEm > 5000) AtualizarLeituraDoDriver(); video.Faixas(f); } finally { travaVideo.Release(); }
                f.RivaTuner = Rtss.Instalado;
                var telas = TelasWindows.Listar();
                // Sem driver que liste as telas, elas vêm do Windows, só com a taxa de atualização. Essa já é a leitura
                // completa do que dá para mudar nelas: sem marcar a área como lida, a troca de taxa seria recusada.
                bool peloDriver = f.Telas.Count > 0;
                if (!peloDriver && telas.Count > 0)
                {
                    f.Telas = telas.Select(w => new InfoTela { Id = w.dispositivo, Nome = w.monitor.Length > 0 ? w.monitor : w.dispositivo, Largura = w.w, Altura = w.h }).ToList();
                    if (!f.AreasLidas.Contains("telas")) f.AreasLidas.Add("telas");
                }
                // Cada tela do Windows vai para uma só da lista: duas do mesmo modelo têm o mesmo nome.
                var usadas = new HashSet<string>();
                foreach (var t in f.Telas)
                {
                    var livres = telas.Where(x => !usadas.Contains(x.dispositivo)).ToList();
                    var w = livres.FirstOrDefault(x => x.dispositivo == t.Id);
                    if (w.dispositivo is null) w = livres.FirstOrDefault(x => x.monitor.Contains(t.Nome, StringComparison.OrdinalIgnoreCase));
                    if (w.dispositivo is null) w = livres.FirstOrDefault();
                    if (w.dispositivo is null) continue;
                    usadas.Add(w.dispositivo);
                    t.Dispositivo = w.dispositivo;
                    t.Taxas = w.taxas;
                    t.Hz = w.hz;
                    t.Suporta.Add("hz");
                    var ficha = TelasWindows.Ficha(w.dispositivo);
                    if (t.Suporta.Contains("resolucoes"))
                    {
                        // Com a resolução virtual ligada, o Windows lista modos maiores que o monitor.
                        var preferida = ficha is null ? null : Edid.Preferida(ficha);
                        t.Limites = LimitesTela.De(TelasWindows.Modos(w.dispositivo), t.Resolucoes, ficha is null ? null : Edid.Faixa(ficha),
                            t.VsrLigada ? (Math.Max(t.Largura, preferida?.Largura ?? 0), Math.Max(t.Altura, preferida?.Altura ?? 0)) : null);
                    }
                    // O driver também responde que a tela não aceita quando o recurso está só desligado no menu do monitor.
                    if (!peloDriver || t.Suporta.Contains("freesync")) continue;
                    t.InformaSincronia = ficha is not null && Edid.InformaSincroniaVariavel(ficha);
                    f.Campos[$"telas.{t.Id}.freesync"] = new Faixa
                    {
                        Disponivel = false,
                        Motivo = t.InformaSincronia ? "está desligado no monitor: ligue no menu dele" : "não foi detectado: confira no menu do monitor",
                    };
                }
                return new Mensagem { Ok = true, Dados = Json.Elemento(f) };
            }
            case "agente.aplicar":
            {
                var p = Json.Ler<PedidoAgente>(m.Args) ?? new PedidoAgente();
                var falhas = await Aplicar(p);
                return new Mensagem { Ok = true, Dados = Json.Elemento(falhas) };
            }
            case "agente.fabrica":
            {
                await EsperarVideo();
                bool ok;
                await travaVideo.WaitAsync();
                try { ok = video.VoltarFabrica(); } finally { travaVideo.Release(); }
                return new Mensagem { Ok = ok, Erro = ok ? null : "O driver não confirmou a volta aos ajustes de fábrica." };
            }
            case "agente.resolucao":
            {
                var p = Json.Ler<PedidoResolucao>(m.Args) ?? new PedidoResolucao();
                await EsperarVideo();
                string? erro;
                await travaVideo.WaitAsync();
                try { erro = p.Criar ? video.CriarResolucao(p.Tela, p.Largura, p.Altura, p.Hz) : video.ExcluirResolucao(p.Tela, p.Largura, p.Altura, p.Hz); } finally { travaVideo.Release(); }
                return new Mensagem { Ok = erro is null, Erro = erro };
            }
            case "agente.limparCache":
            {
                await EsperarVideo();
                bool ok = video.LimparCache();
                return new Mensagem { Ok = ok, Erro = ok ? null : "O driver não aceitou limpar o cache de sombreadores." };
            }
            case "agente.assistenteGpu":
                return await AssistenteGpu(m);
            case "agente.cancelarAssistente":
                assistenteGpu?.Cancel();
                return new Mensagem { Ok = true };
        }
        return new Mensagem { Ok = false, Erro = $"A janela não conhece o pedido \"{m.Comando}\"." };
    }

    async Task EsperarVideo()
    {
        for (int i = 0; i < 100 && !videoPronto && video.Motivo is null; i++) await Task.Delay(100);
    }

    async Task<List<string>> Aplicar(PedidoAgente p)
    {
        var f = new List<string>();
        await EsperarVideo();
        await travaVideo.WaitAsync();
        try
        {
            AtualizarLeituraDoDriver();
            if (p.PlacaDeVideo is not null) f.AddRange(video.AplicarGpu(p.PlacaDeVideo));
            if (p.Ventoinha is not null) f.AddRange(video.AplicarVentoinha(p.Ventoinha));
            var graficos = p.Graficos is null ? null : Json.Copia(p.Graficos);
            // O limite de quadros usa o RivaTuner quando instalado e o do driver da placa de vídeo quando não; os dois nunca ficam ligados juntos.
            if (p.LimiteQuadros is int lim)
            {
                limite = Math.Max(0, lim);
                if (!video.DesligaLimiteNaoPedido && (lim == 0 || Rtss.Instalado && !(lig.Config?.Jogos.LimiteQuadros > 0)))
                {
                    if (Rtss.Instalado) f.AddRange(Rtss.Perfil(new() { ["FramerateLimit"] = lim }));
                    graficos ??= GraficosGuardados();
                }
                else if (Rtss.Instalado)
                {
                    f.AddRange(Rtss.Perfil(new() { ["FramerateLimit"] = Math.Max(0, lim) }));
                    graficos ??= GraficosGuardados();
                    graficos.Frtc = false;
                }
                else
                {
                    graficos ??= GraficosGuardados();
                    graficos.Frtc = lim > 0;
                    if (lim > 0) graficos.FrtcFps = lim;
                }
            }
            if (graficos is not null) f.AddRange(video.Aplicar3D(graficos));
            if (p.Jogos is not null) f.AddRange(video.AplicarJogos(p.Jogos, p.LimiteGeral, Rtss.Instalado));
            if (p.Telas is not null)
            {
                f.AddRange(video.AplicarTelas(p.Telas));
                foreach (var t in p.Telas.Lista.Where(t => t.Hz is not null))
                {
                    if (lig.Faixas?.Telas.FirstOrDefault(x => x.Id == t.Id)?.Dispositivo is not { } disp) { f.Add($"{t.Nome}: tela não encontrada no Windows"); continue; }
                    if (TelasWindows.Taxa(disp, t.Hz!.Value) is string erro) f.Add($"{t.Nome}: {erro}");
                }
            }
        }
        finally { travaVideo.Release(); }
        if (p.Sobreposicao is not null)
        {
            sobre = p.Sobreposicao;
            rivaTunerConhecido = true;
            if (!sobre.Ligada) Rtss.Texto("");
            else if (Rtss.Instalado)
            {
                int x = sobre.Posicao.EndsWith("direita") ? -1 : 1, y = sobre.Posicao.StartsWith("inferior") ? -1 : 1;
                var falhasRtss = Rtss.Perfil(new()
                {
                    ["PositionX"] = x, ["PositionY"] = y, ["ZoomRatio"] = Math.Clamp((int)Math.Round(sobre.Tamanho / 50.0), 1, 6),
                    ["BaseColor"] = Rtss.Cor(sobre.Cor), ["EnableBgnd"] = sobre.Fundo ? 1 : 0,
                }, sobre.Fonte);
                if (falhasRtss.Count > 0) f.Add("posição da sobreposição: " + string.Join(", ", falhasRtss));
            }
            else f.Add("sobreposição indisponível: RivaTuner não instalado");
            App.Interface(() => { if (lig.Config is { } c) DefinirAtalhos(c); });
        }
        if (p.Sobreposicao is not null || p.LimiteQuadros is not null) ConferirRivaTuner();
        if (p.Windows is not null) f.AddRange(WindowsUsuario.Aplicar(p.Windows));
        return f;
    }

    Ajustes3D GraficosGuardados() => Json.Copia(lig.Config?.Jogos.Global ?? new Ajustes3D());

    // Só a tensão muda no teste: campo vazio no pedido devolveria os outros ajustes da placa ao padrão.
    ConfigPlacaDeVideo ComTensao(int tensao)
    {
        var p = Json.Copia(lig.Config?.PlacaDeVideo ?? new ConfigPlacaDeVideo());
        p.Tensao = tensao;
        p.Modo = null;
        return p;
    }

    // Um passo de folga: 60 s de teste não pegam os picos de um jogo longo.
    async Task<Mensagem> AssistenteGpu(Mensagem m)
    {
        await EsperarVideo();
        var f = new Faixas();
        video.Faixas(f);
        if (!f.Campos.TryGetValue("placaDeVideo.tensao", out var faixa) || !faixa.Disponivel)
            return new Mensagem { Ok = false, Erro = "O driver não aceita mudar a tensão desta placa." };
        int inicio = (int)(faixa.Atual ?? 0), piso = (int)faixa.Min, passo = 10, segundos = 60;
        int estavel = inicio;
        double? parouEm = null;
        void Progresso(string etapa, double p) => _ = lig.Pedir("agente.tarefa", Ligacao.Args(("etapa", etapa), ("progresso", p.ToString(System.Globalization.CultureInfo.InvariantCulture))), 2000);
        using var t = new EstresseGpu();
        if (!t.Abrir()) return new Mensagem { Ok = false, Erro = t.Motivo };
        Progresso("Rodada de referência", 0);
        var referencia = await Task.Run(() => t.Rodada());
        if (referencia is null) return new Mensagem { Ok = false, Erro = "Falha já na tensão atual: " + t.Motivo };
        using var cancelar = new CancellationTokenSource();
        assistenteGpu = cancelar;
        try
        {
            for (int v = inicio - passo; v >= piso && !cancelar.IsCancellationRequested; v -= passo)
            {
                Progresso($"Testando {v} mV por {segundos} s", (double)(inicio - v) / Math.Max(passo, inicio - piso));
                List<string> falhas;
                await travaVideo.WaitAsync();
                try { falhas = video.AplicarGpu(ComTensao(v)); } finally { travaVideo.Release(); }
                if (falhas.Count > 0) break;
                bool ok = true;
                var relogioTeste = System.Diagnostics.Stopwatch.StartNew();
                while (relogioTeste.Elapsed.TotalSeconds < segundos && !cancelar.IsCancellationRequested)
                {
                    var h = await Task.Run(() => t.Rodada());
                    if (h != referencia) { ok = false; break; }
                    if (lig.Estado?.Gpu is { QuenteDemaisParaTeste: true } g) { parouEm = g.TempMaisQuente; ok = false; break; }
                }
                if (!ok || cancelar.IsCancellationRequested) break;
                estavel = v;
            }
        }
        finally { assistenteGpu = null; }
        if (cancelar.IsCancellationRequested)
        {
            await travaVideo.WaitAsync();
            try { video.AplicarGpu(ComTensao(inicio)); } finally { travaVideo.Release(); }
            return new Mensagem { Ok = false, Erro = "Assistente cancelado; tensão de volta a " + inicio + " mV." };
        }
        int gravar = estavel < inicio ? Math.Min(inicio, estavel + passo) : inicio;
        await travaVideo.WaitAsync();
        try { video.AplicarGpu(ComTensao(gravar)); } finally { travaVideo.Release(); }
        Progresso($"Aprovado até {estavel} mV; gravado {gravar} mV", 1);
        return new Mensagem { Ok = true, Dados = Json.Elemento(new ResultadoAssistente { Tensao = gravar, Aprovada = estavel < inicio ? estavel : null, ParouEm = parouEm }) };
    }

    public bool BuscaDeBiosVencida(long buscadaEm) => atualizacoes is not null && Formato.Agora - buscadaEm >= 20 * 3600 * 1000;

    public async Task<(string? resultado, string? erro)> BuscarAtualizacoes()
    {
        if (atualizacoes is null) return (null, "a busca de atualizações ainda não tem suporte para esta placa");
        try
        {
            var s = Json.Ler<InfoSistema>((await lig.Pedir("sistema")).Dados) ?? new InfoSistema();
            var lista = await atualizacoes.Buscar(janela, s.Bios, s.BiosData);
            await lig.Pedir("agente.atualizacoes", Ligacao.Args(("lista", Json.Elemento(lista))));
            var nova = lista.FirstOrDefault(a => a.Tipo == "BIOS" && a.Nova);
            return (nova is null ? "Nenhuma BIOS nova." : $"BIOS nova: {nova.Versao}, de {nova.Data}.", null);
        }
        catch (Exception e)
        {
            if (Lancamentos.FalhaDeRede(e) is { } rede) return (null, rede);
            RegistroJanela.Erro("Busca de BIOS nova", e);
            return (null, e.Message);
        }
    }

    public void Dispose()
    {
        vigiaDeVideo?.Dispose(); relogioDeVideo?.Dispose();
        relogio?.Dispose(); relogioSom?.Dispose();
        try { Rtss.Texto(""); } catch { }
        atalhos?.Dispose();
        som.Dispose();
        video.Dispose();
    }
}
