using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using SetupHub.Nucleo;
using SetupHub.Servico.Hardware;
using SetupHub.Servico.Hardware.ChipsVentoinha;
using SetupHub.Servico.Hardware.LeitoresBios;
using SetupHub.Servico.Hardware.PlacasDeVideo;
using SetupHub.Servico.Hardware.Processadores;

namespace SetupHub.Servico;

sealed partial class Motor
{
    Config config = new();
    EstadoMaquina maquina = new();
    Faixas faixas = new();
    Estado estado = new();
    readonly object trava = new();
    readonly object travaMaquina = new();
    Sensores sensores = null!;
    IChipVentoinhas? chip;
    Ventoinhas ventoinhas = null!;
    Luz luz = null!;
    IProcessador cpu = null!;
    IAjustesPlacaDeVideo? ajustesVideo;
    ILeitorBios? leitorBios;
    Estabilidade estabilidade = null!;
    Historico? historico;
    Servidor servidor = null!;
    Thread? laco;
    volatile bool rodando;
    FileSystemWatcher? vigia;
    string ultimoTextoConfig = "";
    Dictionary<string, double> leituras = new();
    public Action? AoSair;
    // Partida que vai demorar mais que o previsto avisa o Windows, para o serviço não ser dado como travado.
    public Action<int>? AoDemorar;
    readonly long inicio = Environment.TickCount64;
    InfoSistema sistema = new();
    bool parado;
    string? usuario;
    readonly TaskCompletionSource hardwareLido = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Iniciar()
    {
        Directory.CreateDirectory(Caminhos.Dados);
        Registro.Info($"{Produto.Nome} {Produto.Versao} iniciando ({(Environment.IsPrivilegedProcess ? "com" : "sem")} privilégio de administrador, conta {WindowsIdentity.GetCurrent().Name}).");
        maquina = Carregar<EstadoMaquina>(Caminhos.EstadoMaquina) ?? new EstadoMaquina();
        usuario = ServicoWindows.Usuario;
        ProtegerPasta();
        bool queda = !maquina.DesligouLimpo;
        maquina.DesligouLimpo = false;
        faixas = Carregar<Faixas>(Caminhos.Faixas) ?? new Faixas();
        VigiarPlacaDeVideo();
        var pecas = PecasPc.Identificar();
        if (faixas.Pecas.PlacaDeVideo.Modelo != pecas.PlacaDeVideo.Modelo) faixas.EsquecerPlacaDeVideo();
        faixas.Pecas = pecas;
        Registro.Info($"Peças: {faixas.Pecas}.");
        foreach (var (peca, erro) in faixas.Pecas.Falhas) Registro.Erro($"Identificação: {peca}", erro);
        faixas.Gpu = new InfoGpu { Nome = faixas.Pecas.PlacaDeVideo.Modelo, Driver = faixas.Pecas.DriverDeVideo, VramMb = faixas.Pecas.MemoriaDeVideoMb };
        cpu = ProcessadorPorFabricante.Para(faixas.Pecas.Processador);
        cpu.Recusou += RegistrarRecusa;
        ajustesVideo = AjustesPlacaDeVideoPorFabricante.Para(faixas.Pecas.PlacaDeVideo);
        if (ajustesVideo is not null)
        {
            try { ajustesVideo.Abrir(); } catch (Exception e) { Registro.Erro("Abrir os ajustes da placa de vídeo", e); }
            ajustesVideo.Faixas(faixas);
            Registro.Info(ajustesVideo.Pronto ? "Placa de vídeo: limite de energia e ventoinha pelo serviço." : "Placa de vídeo sem ajustes pelo serviço: " + ajustesVideo.Motivo + ".");
        }
        leitorBios = LeitorBiosPorFabricante.Para(faixas.Pecas);
        faixas.Campos["sistema.bios"] = new Faixa { Disponivel = leitorBios is not null, Motivo = leitorBios is null ? "a leitura das opções desta BIOS ainda não tem suporte" : null };
        if (leitorBios is null) Registro.Info("BIOS: " + faixas.Campos["sistema.bios"].Motivo + ".");
        var placa = faixas.Placa = Placas.Escolher(faixas.Pecas.PlacaMae);
        sensores = new Sensores(placa.Temperaturas);
        chip = ChipPorModelo.Para(placa, sensores);
        luz = new Luz(placa);
        faixas.ProgramaDeLuz = luz.ProgramaDoFabricante;
        CarregarConfig();
        ConferirPendentes(queda);
        maquina.Suspenso = false;
        SalvarMaquina();

        servidor = new Servidor(Tratar, () => usuario);
        servidor.AoFechar = c => { if (ReferenceEquals(c, agente)) AgenteSaiu(); lock (assinantes) assinantes.Remove(c); };
        servidor.Iniciar();

        ConferirAcessoHardware();
        sensores.Abrir();
        bool doCatalogo = placa.Chip.Length > 0;
        Placas.CompletarPelosSensores(placa, sensores);
        chip?.Abrir();
        ventoinhas = new Ventoinhas(placa, sensores, chip, () => maquina, SalvarMaquina) { AtualizarSensores = sensores.Atualizar };
        faixas.Campos["ventoinhas.placa"] = new Faixa { Disponivel = ventoinhas.Disponivel, Motivo = ventoinhas.Motivo };
        Registro.Info($"Placa {placa.Nome}: {(doCatalogo ? "arquivo do catálogo" : "sem arquivo no catálogo")}, chip {sensores.Chip?.Name ?? "não encontrado"}, "
            + $"{placa.Ventoinhas.Count} ventoinhas, {(ventoinhas.Disponivel ? "com controle" : "sem controle: " + ventoinhas.Motivo)}, luz {(placa.Luz is null ? "sem controle" : placa.Luz.Controlador)}.");
        if (!ventoinhas.Disponivel && ventoinhas.TemTradutor) Registro.Aviso("Ventoinhas: " + ventoinhas.Motivo);
        try { historico = new Historico(Caminhos.Historico, Padroes.CanaisHistorico(placa)); } catch (Exception e) { Registro.Erro("Histórico indisponível", e); }
        estabilidade = new Estabilidade(cpu, () => estado);

        luz.AlertaAtivo = () => estado.Alertas.Count > 0;
        luz.JogoAberto = () => estado.Jogo is not null;
        luz.CorJogo = () => jogoAtual?.Cor;
        luz.NivelSom = () => somAgente;
        luz.Iniciar(() => leituras);
        if (luz.Disponivel) luz.Aplicar(config.Luz);

        rodando = true;
        laco = new Thread(Laco) { IsBackground = true, Name = "laço", Priority = ThreadPriority.AboveNormal };
        laco.Start();

        _ = Task.Run(Preparar);
        TentarPlacaDeVideoDeNovo();
        Vigiar();
        Registro.Info($"{Produto.Nome} pronto em {Environment.TickCount64 - inicio} ms.");
    }

    void ConferirAcessoHardware()
    {
        if (AcessoHardware.Presente()) return;
        const int limite = 120000;
        int r;
        if (!Environment.IsPrivilegedProcess) r = -3;
        else
        {
            AoDemorar?.Invoke(limite + 10000);
            try { r = AcessoHardware.Instalar(AcessoHardware.Instalador, limite); }
            catch (Exception e) { Registro.Erro("Reinstalar o PawnIO", e); r = -4; }
        }
        if (r == 0 && AcessoHardware.Presente()) { Registro.Info("Acesso ao hardware (PawnIO) ausente: reinstalado."); return; }
        var motivo = r == 0 ? "o PawnIO foi instalado, mas o dispositivo dele não apareceu" : AcessoHardware.DescreverCodigo(r);
        Registro.Aviso($"Acesso ao hardware (PawnIO) ausente e não reinstalado: {motivo}.");
        lock (avisos) avisos.Add($"Processador e placa-mãe sem leitura: o acesso ao hardware (PawnIO) não está instalado e a reinstalação falhou ({motivo}). Reinstale o {Produto.Nome}.");
    }

    // O que leva segundos fica fora do caminho de partida.
    async Task Preparar()
    {
        try
        {
            PararLuzDoFabricante();
            SistemaBasico.Preencher(sistema);
            Registro.Info($"{sistema.Windows}; placa-mãe {sistema.Placa}, BIOS {sistema.Bios} de {sistema.BiosData}.");
            sistema.Processador = sensores.NomeCpu;
            await LerFaixasProcessador();
            if (faixas.Campos.GetValueOrDefault("processador.ajustes") is { Disponivel: false } semAjustes) Registro.Info($"Processador só em leitura: {semAjustes.Motivo}.");
            SalvarFaixas();
            _ = Evento("faixas", null);
            ConferirHardware();
            DescartarForaDasFaixas();
            lock (trava)
            {
                var antes = Json.Texto(config);
                Padroes.AjustarAoHardware(config, faixas);
                if (Json.Texto(config) != antes) GravarConfig(config);
            }
            var r = await AplicarAreas(config, null, inicioServico: true);
            Registro.Info("Ajustes da partida: " + string.Join("; ", r.Areas.Select(kv => $"{kv.Key} {kv.Value}")));
            await LerMemoria();
            if (leitorBios is not null) PrepararBios(leitorBios);
        }
        catch (Exception e) { Registro.Erro("Preparação", e); }
        finally { hardwareLido.TrySetResult(); }
    }

    // Os ajustes da placa de vídeo valem pelo nome que o driver informa; sem ajustes pelo driver nada da placa é aplicado.
    string PlacaDeVideoAjustavel() => faixas.AjustesDeVideo && faixas.Gpu is { Nome.Length: > 0 } g ? g.Nome : "";

    // Valor que este hardware não aceita volta ao de fábrica antes de chegar ao processador ou à placa de vídeo.
    void DescartarForaDasFaixas()
    {
        List<string> areas;
        lock (trava)
        {
            areas = Validacao.ForaDasFaixas(config, faixas);
            if (areas.Count == 0) return;
            var n = Json.Copia(config);
            var padrao = Padrao();
            foreach (var a in areas) Padroes.ManterArea(n, padrao, a);
            config = n;
            GravarConfig(n);
        }
        foreach (var a in areas) Avisar($"{(a == "processador" ? "Processador" : "Placa de vídeo")}: valores do arquivo de configuração fora da faixa deste hardware; área restaurada ao padrão de fábrica.");
    }

    // Config que veio de outro PC (cópia da pasta de dados) não leva a este os ajustes feitos para outro hardware.
    void ConferirHardware()
    {
        List<string> avisos;
        bool trocouPlaca, trocouProcessador;
        lock (trava)
        {
            var n = Json.Copia(config);
            avisos = Padroes.DescartarDeOutroHardware(n, Padrao(), sensores.NomeCpu, PlacaDeVideoAjustavel());
            if (avisos.Count > 0) Padroes.AjustarAoHardware(n, faixas);
            if (Json.Texto(n) == Json.Texto(config)) return;
            trocouProcessador = config.Hardware.Processador.Length > 0 && config.Hardware.Processador != n.Hardware.Processador;
            trocouPlaca = config.Hardware.PlacaDeVideo.Length > 0 && config.Hardware.PlacaDeVideo != n.Hardware.PlacaDeVideo;
            config = n;
            GravarConfig(n);
        }
        // O ajuste confirmado volta depois de uma queda: o da peça anterior não pode voltar nesta.
        lock (travaMaquina)
        {
            if (trocouPlaca) { maquina.GpuConfirmada = null; maquina.GpuPendente = null; maquina.GpuDoPerfil.Clear(); }
            if (trocouProcessador) { maquina.ProcessadorConfirmado = null; maquina.ProcessadorPendente = null; maquina.ProcessadorDoPerfil.Clear(); }
        }
        if (trocouPlaca || trocouProcessador) SalvarMaquina();
        foreach (var a in avisos) Avisar(a);
    }

    // A conferência usa as faixas do hardware, que só existem depois da leitura da partida.
    async Task<ResultadoAplicar> Importar(Config novo, string origem)
    {
        await hardwareLido.Task;
        Config anterior;
        lock (trava) anterior = config;
        foreach (var feito in Migracao.Atualizar(novo)) Registro.Info($"{origem}: {feito}");
        var avisos = Padroes.DescartarDeOutroHardware(novo, anterior, sensores.NomeCpu, PlacaDeVideoAjustavel());
        avisos.AddRange(Padroes.ManterNaoLidas(novo, anterior, faixas));
        Padroes.AjustarAoHardware(novo, faixas);
        var r = await Trocar(novo, origem);
        foreach (var a in avisos) Registro.Aviso($"{origem}: {a}");
        r.Avisos.AddRange(avisos);
        return r;
    }

    // Partida guardada por sessão: serviço que cai e volta não toma o que o SetupHub gravou por valor de fábrica.
    async Task LerFaixasProcessador()
    {
        long boot = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - Environment.TickCount64 / 1000;
        bool mesma = Math.Abs(maquina.PartidaWindows - boot) < 120 && maquina.ProcessadorPartida is not null;
        cpu.PartidaGuardada = mesma ? (maquina.ProcessadorPartida!, maquina.CoPartida) : null;
        cpu.SmtAoReiniciar = mesma ? maquina.SmtAoReiniciar : null;
        lock (travaMaquina)
            foreach (var (campo, onde) in maquina.RecusasProcessador)
                if (onde == OndeProcessador) cpu.Recusados.Add(campo);
        await cpu.LerFaixas(faixas);
        MarcarRecusados();
        if (mesma || !faixas.AreasLidas.Contains("processador")) return;
        lock (travaMaquina) { maquina.PartidaWindows = boot; maquina.ProcessadorPartida = Json.Copia(cpu.Inicial); maquina.CoPartida = cpu.CoInicial.ToList(); maquina.SmtAoReiniciar = null; }
        SalvarMaquina();
    }

    string OndeProcessador => $"{sensores.NomeCpu} | BIOS {sistema.Bios}";

    void MarcarRecusados()
    {
        foreach (var campo in cpu.Recusados)
            if (faixas.Campos.TryGetValue("processador." + campo, out var x) && x.Disponivel)
            {
                x.Disponivel = false;
                x.Motivo = "o processador recusou esta mudança com a BIOS atual";
                faixas.OpcoesProcessador.Remove(campo);
            }
    }

    void RegistrarRecusa(string campo)
    {
        lock (travaMaquina) maquina.RecusasProcessador[campo] = OndeProcessador;
        SalvarMaquina();
        Registro.Aviso($"Processador: \"{campo}\" recusado como não suportado em {OndeProcessador}; sai da tela até trocar a BIOS ou o processador.");
        MarcarRecusados();
        SalvarFaixas();
        _ = Evento("faixas", null);
    }

    async Task LerMemoria()
    {
        try
        {
            if (await cpu.LerMemoria() is not { } m) return;
            sistema.MemoriaPerfil = m.perfil;
            sistema.MemoriaTempos = m.tempos;
        }
        catch (Exception e) { Registro.Aviso("Leitura da memória: " + e.Message); }
    }

    void PrepararBios(ILeitorBios leitor)
    {
        var s = Carregar<InfoSistema>(Caminhos.Sistema);
        if (s is not null && s.OpcoesBios.Count > 0)
        {
            try { sistema.OpcoesBios = File.Exists(Caminhos.Bios) ? leitor.Interpretar(File.ReadAllLines(Caminhos.Bios)) : s.OpcoesBios; }
            catch { sistema.OpcoesBios = s.OpcoesBios; }
            sistema.BiosLidaEm = s.BiosLidaEm;
        }
        else _ = Task.Run(async () => { try { await LerBios(); } catch (Exception e) { Registro.Aviso("Leitura da BIOS: " + e.Message); } });
    }

    async Task LerBios()
    {
        if (leitorBios is null) throw new ErroSetupHub("A leitura das opções da BIOS ainda não tem suporte para esta BIOS.");
        var opcoes = await leitorBios.Ler();
        sistema.OpcoesBios = opcoes;
        sistema.BiosLidaEm = Formato.Agora;
        Salvar(Caminhos.Sistema, sistema);
        Registro.Info($"BIOS lida: {opcoes.Count} opções.");
    }

    void Laco()
    {
        var relogio = Stopwatch.StartNew();
        long proximo = 0;
        int ciclo = 0;
        while (rodando)
        {
            long agora = relogio.ElapsedMilliseconds;
            if (agora < proximo) { Thread.Sleep((int)Math.Min(250, proximo - agora)); continue; }
            proximo = agora + 1000 - agora % 1000 + (agora % 1000 > 900 ? 1000 : 0);
            try { Ciclo(ciclo++); }
            catch (Exception e) { Registro.Erro("Laço principal", e); }
        }
    }

    string? planoEnergia;

    void Ciclo(int n)
    {
        var e = new Estado { Hora = Formato.Agora };
        sensores.Atualizar();
        sensores.Preencher(e);
        MesclarGpu(e);
        MaiorClockGpu(e.Gpu);
        Config c;
        lock (trava) c = config;
        var l = Plano(e);
        leituras = l;
        bool noite = c.Ventoinhas.Noite.Ligado && Horario.Dentro(c.Ventoinhas.Noite.Inicio, c.Ventoinhas.Noite.Fim, DateTime.Now);
        ventoinhas.NoiteMax = c.Ventoinhas.Noite.Maximo;
        if (!parado) ventoinhas.Ciclo(VentoinhasEfetivas(c), e, l, noite);
        string? falhaVentoinhaGpu = null;
        if (!parado && ajustesVideo is { Pronto: true } av)
        {
            try
            {
                falhaVentoinhaGpu = av.Ventoinha(VentoinhasEfetivas(c).Gpu);
                if (n % 30 == 10) av.Conferir();
            }
            catch (Exception x) { Registro.Erro("Ajustes da placa de vídeo no ciclo", x); }
        }
        foreach (var v in e.Ventoinhas)
        {
            if (v.Rpm is double r) l["fan." + v.Id] = r;
            if (v.Porcentagem is double p) l["pct." + v.Id] = p;
        }
        if (e.Gpu.FanRpm is double gr) l["fan.gpu"] = gr;
        if (e.Gpu.FanPorcentagem is double gp) l["pct.gpu"] = gp;
        e.NoiteAtiva = noite;
        e.Perfil = c.PerfilAtivo;
        e.PerfilAlterado = DiferencaPerfil.Alterado(c, faixas);
        e.UltimaTroca = ultimaTroca.Length > 0 ? ultimaTroca : null;
        e.Luz = new LeituraLuz { Ligada = c.Luz.Ligada, Plano = LuzDoJogo(c) ?? c.Luz.Plano, Disponivel = luz.Disponivel, Erro = luz.Falha };
        e.AgenteConectado = agente is not null;
        e.Jogo = JogoNaConfig(c)?.Nome;
        e.JogoDesde = e.Jogo is null ? null : jogoDesde;
        if (n % 5 == 0) { try { planoEnergia = Energia.IdAtivo(); } catch (Exception x) { Registro.Erro("Leitura do plano de energia ativo", x); } }
        if (n % 60 == 30) _ = Task.Run(PararLuzDoFabricante);
        if (n % 30 == 20 && !AbrirPainelNoProximoLogin()) _ = Task.Run(() => AbrirJanela(null, "janela ausente"));
        e.PlanoEnergia = planoEnergia;
        e.Fps = fpsAgente;
        if (e.Fps is double fps) l["fps"] = fps;
        e.Tarefa = tarefa;
        e.AvisoConfig = avisoConfig;
        lock (avisos) e.Avisos = avisos.ToList();
        if (!ventoinhas.Disponivel && ventoinhas.TemTradutor) e.Avisos.Add("Ventoinhas sem controle: " + ventoinhas.Motivo);
        else if (ventoinhas.Falha is string vf) e.Avisos.Add(vf);
        if (falhaVentoinhaGpu is not null) e.Avisos.Add(falhaVentoinhaGpu);
        Alertas(c, e, l);
        estado = e;
        historico?.Adicionar(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), l);
        if (n % 2 == 0) Automacao();
        if (n % 30 == 0) Confirmar();
        Transmitir(e);
    }

    double? clockGpuAnterior;

    // Vale o menor de duas leituras seguidas, para um pico isolado da leitura não virar o máximo da placa.
    void MaiorClockGpu(LeituraGpu g)
    {
        var candidato = g.Clock is double atual && clockGpuAnterior is double antes ? Math.Min(atual, antes) : (double?)null;
        clockGpuAnterior = g.Clock;
        if (g.Nome.Length == 0) return;
        bool subiu = false;
        lock (travaMaquina)
        {
            maquina.ClockMaiorGpu.TryGetValue(g.Nome, out var maior);
            if (candidato is double c && c > maior) { maior = Math.Round(c); maquina.ClockMaiorGpu[g.Nome] = maior; subiu = true; }
            g.ClockMaiorMedido = maior > 0 ? maior : null;
        }
        if (subiu) SalvarMaquina();
    }

    static Dictionary<string, double> Plano(Estado e)
    {
        var l = new Dictionary<string, double>();
        void P(string k, double? v) { if (v is double x && !double.IsNaN(x)) l[k] = x; }
        P("cpu.temp", e.Cpu.TempMaisQuente); P("cpu.consumo", e.Cpu.Consumo); P("cpu.clock", e.Cpu.ClockMax ?? e.Cpu.Clock); P("cpu.uso", e.Cpu.Uso); P("cpu.tensao", e.Cpu.Tensao);
        P("gpu.temp", e.Gpu.Temp); P("gpu.quente", e.Gpu.TempMaisQuente); P("gpu.memoria", e.Gpu.TempMemoria); P("gpu.consumo", e.Gpu.ConsumoTotal ?? e.Gpu.Consumo);
        P("gpu.clock", e.Gpu.Clock); P("gpu.uso", e.Gpu.Uso); P("gpu.vram", e.Gpu.VramUsada); P("gpu.tensao", e.Gpu.Tensao);
        P("placa.sistema", e.Placa.Sistema); P("placa.vrm", e.Placa.Vrm); P("placa.chipset", e.Placa.Chipset);
        P("ssd.temp", e.Discos.Count > 0 ? e.Discos.Max(d => d.Temp) : null);
        P("memoria.uso", e.Memoria.Uso);
        return l;
    }

    string? avisoConfig;
    readonly List<string> avisos = new();

    void Avisar(string texto)
    {
        lock (avisos) { avisos.Remove(texto); avisos.Add(texto); if (avisos.Count > 5) avisos.RemoveAt(0); }
        Registro.Aviso(texto);
        _ = Evento("aviso", Json.Elemento(new EventoTexto { Tipo = "aviso", Texto = texto }));
    }

    void CarregarConfig()
    {
        if (File.Exists(Caminhos.Config))
        {
            try
            {
                var texto = File.ReadAllText(Caminhos.Config);
                var c = Json.DeTexto<Config>(texto) ?? throw new ErroSetupHub("arquivo vazio");
                bool antiga = c.Versao < Migracao.Versao;
                foreach (var feito in Migracao.Atualizar(c)) Registro.Info(feito);
                bool completou = Padroes.CompletarSaidas(c, Controlaveis());
                Padroes.AjustarAoHardware(c, faixas);
                Padroes.AjustarMinimos(c, Minimo);
                var erros = Validacao.Conferir(c, faixas, maquina);
                if (erros.Count == 0)
                {
                    config = c; ultimoTextoConfig = texto;
                    if (antiga || completou) GravarConfig(c);
                    if (completou) Registro.Info("Novas ventoinhas com controle incluídas na configuração, sob controle da BIOS até o primeiro ajuste.");
                    return;
                }
                avisoConfig = "O arquivo de configuração tinha erros e não foi usado: " + string.Join(" ", erros.Take(3));
            }
            catch (Exception e) { avisoConfig = "O arquivo de configuração não pôde ser lido e não foi usado: " + e.Message; }
            // O padrão gravado a seguir apagaria perfis, curvas e jogos: o arquivo recusado sai do caminho antes.
            try { File.Move(Caminhos.Config, Caminhos.ConfigComErro, true); avisoConfig += $" O arquivo recusado foi guardado em {Caminhos.ConfigComErro}."; }
            catch (Exception e) { avisoConfig += " O arquivo recusado não pôde ser guardado e continua no lugar: " + e.Message; }
            Registro.Aviso(avisoConfig);
        }
        config = Padrao();
        Padroes.AjustarAoHardware(config, faixas);
        Padroes.AjustarMinimos(config, Minimo);
        if (!File.Exists(Caminhos.Config)) GravarConfig(config);
    }

    int Minimo(string id) { lock (travaMaquina) return Padroes.Minimo(id, maquina.Calibracao.GetValueOrDefault(id)); }

    // As ventoinhas que o chip não aceita são só lidas e não entram na configuração.
    List<VentoinhaPlaca> Controlaveis() => faixas.Placa.Ventoinhas.Where(v => chip?.Saidas.Contains(v.Id) == true).ToList();

    Config Padrao() => Padroes.Config(Controlaveis(), faixas.Placa.SaidasLuz, faixas.Pecas.PlacaDeVideo.Fabricante);

    void GravarConfig(Config c)
    {
        lock (trava)
        {
            var texto = Json.Texto(c, true);
            ultimoTextoConfig = texto;
            ArquivoInteiro.Gravar(Caminhos.Config, texto);
        }
    }

    // Arquivo inválido é recusado sem mudar nada.
    void Vigiar()
    {
        try
        {
            vigia = new FileSystemWatcher(Caminhos.Dados, "config.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName };
            Timer? atraso = null;
            void Mudou(object? _, FileSystemEventArgs __)
            {
                atraso?.Dispose();
                atraso = new Timer(_ => _ = Recarregar(), null, 300, Timeout.Infinite);
            }
            vigia.Changed += Mudou; vigia.Created += Mudou; vigia.Renamed += (s, e) => Mudou(s, e);
            vigia.EnableRaisingEvents = true;
        }
        catch (Exception e) { Registro.Erro("Vigia do arquivo de configuração", e); }
    }

    async Task Recarregar()
    {
        string texto;
        // Ler no meio de uma gravação do próprio serviço faria a versão anterior passar por alteração de fora.
        lock (trava)
        {
            try { texto = File.ReadAllText(Caminhos.Config); } catch { return; }
            if (texto == ultimoTextoConfig) return;
        }
        try
        {
            var novo = Json.DeTexto<Config>(texto) ?? throw new ErroSetupHub("arquivo vazio");
            Migracao.Atualizar(novo);
            var r = await Trocar(novo, "arquivo", gravar: false);
            ultimoTextoConfig = texto;
            avisoConfig = null;
            Registro.Info("Arquivo de configuração recarregado: " + (r.Areas.Count == 0 ? "nenhum ajuste mudou." : string.Join("; ", r.Areas.Select(kv => $"{kv.Key} {kv.Value}"))));
            await Evento("config", null);
        }
        catch (Exception e)
        {
            var motivo = e is ErroSetupHub ? e.Message : "JSON inválido: " + e.Message;
            avisoConfig = "Arquivo de configuração recusado, nenhuma alteração aplicada: " + motivo;
            ultimoTextoConfig = texto;
            Registro.Aviso(avisoConfig);
            await Evento("aviso", Json.Elemento(new EventoTexto { Tipo = "config", Texto = avisoConfig }));
        }
    }

    // Aplicar um perfil não grava de volta nele: com campo travado, a cópia aplicada vem sem o valor que o perfil guarda.
    async Task<ResultadoAplicar> Trocar(Config novo, string origem, bool gravar = true, bool guardarNoPerfil = true, bool regravarPlacaDeVideo = false)
    {
        Config anterior;
        lock (trava) anterior = config;
        if (guardarNoPerfil)
        {
            GuardaPerfil.NoNivel(novo, anterior);
            GuardaPerfil.NoAtivo(novo, anterior);
        }
        Padroes.AlertasAMao(novo, anterior);
        Padroes.AlertasPeloLimite(novo, faixas);
        Padroes.AjustarMinimos(novo, Minimo);
        var erros = Validacao.Conferir(novo, faixas, maquina, anterior);
        // O que o driver aceita muda com outros ajustes, também os feitos fora do SetupHub.
        if (erros.Count > 0 && await RelerFaixas()) erros = Validacao.Conferir(novo, faixas, maquina, anterior);
        if (erros.Count > 0)
        {
            Registro.Aviso($"Recusado ({origem}): " + string.Join(" | ", erros));
            throw new ErroSetupHub(string.Join("\n", erros));
        }
        lock (trava)
        {
            config = novo;
            if (gravar) GravarConfig(novo);
        }
        var r = await AplicarAreas(novo, anterior, inicioServico: false, regravarPlacaDeVideo);
        _ = Evento("config", null);
        return r;
    }

    static T? Carregar<T>(string caminho) where T : class
    {
        try { return File.Exists(caminho) ? Json.DeTexto<T>(File.ReadAllText(caminho)) : null; }
        catch (Exception e) { Registro.Aviso($"{Path.GetFileName(caminho)} ilegível: {e.Message}"); return null; }
    }

    static void Salvar<T>(string caminho, T valor)
    {
        try { ArquivoInteiro.Gravar(caminho, Json.Texto(valor, true)); } catch (Exception e) { Registro.Erro("Gravar " + Path.GetFileName(caminho), e); }
    }

    string? ultimoTextoMaquina;

    // O laço das ventoinhas pede gravação a cada mudança de velocidade, mesmo quando nada guardado mudou.
    void SalvarMaquina()
    {
        lock (travaMaquina)
        {
            var texto = Json.Texto(maquina, true);
            if (texto == ultimoTextoMaquina) return;
            try { ArquivoInteiro.Gravar(Caminhos.EstadoMaquina, texto); ultimoTextoMaquina = texto; }
            catch (Exception e) { Registro.Erro("Gravar " + Path.GetFileName(Caminhos.EstadoMaquina), e); }
        }
    }
    void SalvarFaixas() => Salvar(Caminhos.Faixas, faixas);

    // A conta do usuário do SetupHub edita o config.json à mão; as demais contas só leem.
    void ProtegerPasta()
    {
        try
        {
            if (!Environment.IsPrivilegedProcess) return;
            var di = new DirectoryInfo(Caminhos.Dados);
            var s = new DirectorySecurity();
            s.SetAccessRuleProtection(true, false);
            const InheritanceFlags herda = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, herda, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl, herda, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute, herda, PropagationFlags.None, AccessControlType.Allow));
            if (!string.IsNullOrEmpty(usuario))
                s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(usuario), FileSystemRights.Modify, herda, PropagationFlags.None, AccessControlType.Allow));
            di.SetAccessControl(s);
        }
        catch (Exception e) { Registro.Aviso("Permissões da pasta de dados: " + e.Message); }
    }

    // Conferido a cada minuto: o programa de luz do fabricante pode abrir de novo.
    void PararLuzDoFabricante()
    {
        bool parou = false;
        foreach (var nome in luz.ServicosConcorrentes)
        {
            try
            {
                using var s = ServiceController.GetServices().FirstOrDefault(x => x.ServiceName == nome);
                if (s is null || s.Status == ServiceControllerStatus.Stopped) continue;
                s.Stop();
                s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                Registro.Info($"Serviço {nome} parado (ele desfaz a luz do SetupHub).");
                parou = true;
            }
            catch (Exception e) { Registro.Aviso($"Não foi possível parar o serviço {nome}: " + e.Message); }
        }
        foreach (var programa in luz.ProgramasConcorrentes)
            foreach (var p in Process.GetProcessesByName(programa))
            {
                try { p.Kill(); Registro.Info($"{programa} fechado (ele desfaz a luz do SetupHub)."); parou = true; } catch { }
                finally { p.Dispose(); }
            }
        if (parou && luz.Disponivel) luz.Aplicar(LuzEfetiva(config));
    }

    public void Parar(bool desligando)
    {
        if (parado) return;
        parado = true;
        Registro.Info(desligando ? "Windows desligando: devolvendo ventoinhas e guardando a luz." : "Parando: devolvendo ventoinhas à BIOS e trocando a luz por efeito do controlador.");
        try { tarefaCts?.Cancel(); } catch { }
        rodando = false;
        laco?.Join(3000);
        try { ventoinhas?.DevolverTudo(); } catch (Exception e) { Registro.Erro("Devolver ventoinhas", e); }
        try
        {
            if (ajustesVideo?.Devolver() is { Count: > 0 } falhasVideo) Registro.Aviso("Placa de vídeo não voltou ao padrão do driver: " + string.Join(", ", falhasVideo));
            ajustesVideo?.Dispose();
        }
        catch (Exception e) { Registro.Erro("Devolver a placa de vídeo ao driver", e); }
        try { luz.Encerrar(); } catch (Exception e) { Registro.Erro("Encerrar luz", e); }
        try { historico?.Dispose(); } catch { }
        try { vigia?.Dispose(); } catch { }
        try { vigiaDeVideo?.Dispose(); relogioDeVideo?.Dispose(); } catch { }
        try { servidor?.Parar(); } catch { }
        try { sensores?.Dispose(); } catch { }
        maquina.DesligouLimpo = true;
        maquina.Suspenso = false;
        SalvarMaquina();
        Registro.Info($"{Produto.Nome} parado.");
        Registro.Descarregar();
    }

    public void Suspendendo()
    {
        Registro.Info("Suspensão: luz guardada no controlador.");
        historico?.Descarregar();
        maquina.Suspenso = true;
        SalvarMaquina();
    }

    public void Voltou()
    {
        Registro.Info("Retorno da suspensão: reaplicando ventoinhas, luz e processador.");
        maquina.Suspenso = false;
        SalvarMaquina();
        ventoinhas.Retomar();
        _ = Task.Run(async () =>
        {
            await Task.Delay(3000);
            if (luz.Disponivel) luz.Aplicar(LuzEfetiva(config));
            await LerFaixasProcessador();
            await AplicarAreas(config, null, inicioServico: true);
        });
    }

    public void Tela(bool ligada) { luz.TelaApagada = !ligada; }

    // Tipos de evento de sessão: conexão ao console 1, logon 5, desbloqueio 8.
    public void Sessao(int tipo, int sessao)
    {
        if (tipo is not (1 or 5 or 8)) return;
        bool adiada;
        lock (travaMaquina)
        {
            adiada = maquina.AbrirPainelNoProximoLogin;
            maquina.AbrirPainelNoProximoLogin = false;
        }
        if (adiada) SalvarMaquina();
        _ = Task.Run(async () => { await Task.Delay(3000); AbrirJanela(sessao > 0 ? (uint)sessao : null, "login"); });
    }

    bool AbrirPainelNoProximoLogin()
    {
        lock (travaMaquina) return maquina.AbrirPainelNoProximoLogin;
    }

    void AbrirJanela(uint? sessao, string motivo)
    {
        try
        {
            if (parado || agente is not null || !WindowsIdentity.GetCurrent().IsSystem) return;
            Config c; lock (trava) c = config;
            if (!c.Aparencia.AbrirComWindows) return;
            var s = sessao ?? SessaoUsuario.Ativa();
            if (s is null) return;
            var abertas = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Produto.ExePainel));
            bool ja = abertas.Any(p => p.SessionId == s);
            foreach (var p in abertas) p.Dispose();
            if (ja) return;
            var exe = Path.Combine(AppContext.BaseDirectory, Produto.ExePainel);
            if (!File.Exists(exe)) return;
            if (SessaoUsuario.Abrir(s.Value, exe, "--bandeja", out var erro)) Registro.Info($"Janela aberta na sessão do usuário ({motivo}).");
            else Registro.Aviso($"Não foi possível abrir a janela ({motivo}): {erro}");
        }
        catch (Exception e) { Registro.Erro("Abrir a janela", e); }
    }
}
