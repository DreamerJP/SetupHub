using SetupHub.Nucleo;
using SetupHub.Servico.Hardware;
using Microsoft.Win32;

namespace SetupHub.Servico;

sealed partial class Motor
{
    // Áreas em paralelo: cada gravação no processador espera a resposta do kit dele, e a falha de uma área não segura as outras.
    async Task<ResultadoAplicar> AplicarAreas(Config novo, Config? anterior, bool inicioServico, bool regravarPlacaDeVideo = false)
    {
        var r = new ResultadoAplicar();
        bool Mudou<T>(Func<Config, T> secao) => anterior is null || Json.Texto(secao(novo)) != Json.Texto(secao(anterior));
        bool MudouPlaca<T>(Func<Config, T> secao) => regravarPlacaDeVideo || Mudou(secao);
        r.ConfiguracaoMudou = Mudou(c => c);
        var tarefas = new List<Task>();
        void Area(string nome, Func<Task<List<string>>> f)
        {
            tarefas.Add(Task.Run(async () =>
            {
                List<string> falhas;
                try { falhas = await f(); }
                catch (Exception e) { falhas = new() { e.Message }; }
                lock (r)
                {
                    r.Areas[nome] = falhas.Count == 0 ? AplicadoEConferido : "falhou: " + string.Join(", ", falhas);
                    r.Falhas.AddRange(falhas.Select(x => $"{nome}: {x}"));
                }
            }));
        }
        string DoJogo(Config c) => JogoNaConfig(c) is { } j ? $"{Json.Texto(j)}|{c.Jogos.VentoinhasDe(j)}|{c.Jogos.LuzDe(j)}" : "";
        bool jogo = jogoAtual is not null && (anterior is null || DoJogo(novo) != DoJogo(anterior));
        if (Mudou(c => c.Ventoinhas.Saidas) || Mudou(c => c.Ventoinhas.Noite))
            lock (r) r.Areas["ventoinhas"] = ventoinhas.Disponivel ? AplicadoEmSeguida : "sem controle: " + ventoinhas.Motivo;
        if ((Mudou(c => c.Luz) || jogo) && luz.Disponivel) Area("luz", () => Task.FromResult(luz.Aplicar(LuzEfetiva(novo))));
        if (Mudou(c => c.Processador))
        {
            if (cpu.Disponivel && cpu.Lido && faixas.AreasLidas.Contains("processador"))
            {
                var gravacao = AplicarProcessador(novo.Processador, inicioServico);
                Area("processador", () => gravacao);
            }
            else
            {
                // Aplicado só depois, na leitura do processador: uma queda antes disso também tem que voltar ao confirmado.
                if (!inicioServico) MarcarPendenteProcessador(novo.Processador);
                if (cpu.Disponivel && !cpu.Lido) lock (r) r.Areas["processador"] = "aplicado quando a leitura do processador terminar, em alguns segundos";
            }
        }
        if (Mudou(c => c.Energia)) Area("energia", () => Task.FromResult(Energia.Aplicar(novo.Energia)));
        if (Mudou(c => c.Windows)) Area("windows", () => Task.FromResult(WindowsSistema(novo.Windows)));
        bool videoNoServico = ajustesVideo is { Pronto: true };
        if (videoNoServico && MudouPlaca(c => c.PlacaDeVideo))
        {
            MarcarPendenteGpu(novo.PlacaDeVideo);
            Area("placa de vídeo", () => Task.FromResult(ajustesVideo!.AplicarGpu(novo.PlacaDeVideo)));
        }
        if (agente is not null)
        {
            var p = new PedidoAgente();
            bool algo = false;
            if (!videoNoServico && MudouPlaca(c => c.PlacaDeVideo)) { p.PlacaDeVideo = novo.PlacaDeVideo; algo = true; MarcarPendenteGpu(novo.PlacaDeVideo); }
            if (MudouPlaca(c => c.Ventoinhas.Gpu) || jogo) { p.Ventoinha = VentoinhasEfetivas(novo).Gpu; algo = true; }
            if (MudouPlaca(c => c.Jogos.Global) || jogo) { p.Graficos = GraficosEfetivos(novo); p.LimiteQuadros = LimiteEfetivo(novo); algo = true; }
            if (JogosPeloDriver && (Mudou(JogoNoDriver.De) || MudouPlaca(c => c.Jogos.Global))) { p.Jogos = JogoNoDriver.De(novo); algo = true; }
            if (Mudou(c => c.Telas)) { p.Telas = novo.Telas; algo = true; }
            if (Mudou(c => c.Jogos.Sobreposicao)) { p.Sobreposicao = novo.Jogos.Sobreposicao; algo = true; }
            if (Mudou(c => c.Windows)) { p.Windows = novo.Windows; algo = true; }
            if (algo) Area("placa de vídeo e telas", () => PedirAgente(p));
        }
        else if ((!videoNoServico && (Mudou(c => c.PlacaDeVideo) || Mudou(c => c.Ventoinhas.Gpu))) || Mudou(c => c.Jogos) || Mudou(c => c.Telas))
            lock (r) r.Areas["placa de vídeo e telas"] = "aplica quando a janela do SetupHub abrir nesta sessão";
        await Task.WhenAll(tarefas);
        if (agente is not null && r.Areas.ContainsKey("placa de vídeo e telas")) _ = RelerFaixas();
        if (r.Falhas.Count > 0) Registro.Aviso("Falhas ao aplicar: " + string.Join(" | ", r.Falhas));
        return r;
    }

    async Task<List<string>> PedirAgente(PedidoAgente p)
    {
        var a = agente;
        if (a is null) return new() { "a janela do SetupHub não está aberta nesta sessão" };
        var resp = await a.PedirAsync("agente.aplicar", Json.Elemento(p), 60000);
        if (!resp.Ok) return new() { resp.Erro ?? "sem resposta" };
        return Json.Ler<List<string>>(resp.Dados) ?? new();
    }

    // Só é reaplicado ao ligar depois de confirmado: teste de estabilidade, 30 minutos sem queda ou desligamento normal.
    async Task<List<string>> AplicarProcessador(ConfigProcessador alvo, bool partida)
    {
        if (!partida) MarcarPendenteProcessador(alvo);
        return await GravarProcessador(alvo);
    }

    // Cada limite é gravado e conferido em chamadas separadas: dois pedidos ao mesmo tempo se misturariam, e o mais antigo poderia ficar valendo.
    readonly SemaphoreSlim travaProcessador = new(1, 1);
    volatile ConfigProcessador? processadorPedido;

    async Task<List<string>> GravarProcessador(ConfigProcessador alvo)
    {
        processadorPedido = alvo;
        await travaProcessador.WaitAsync();
        try { return await cpu.Aplicar(processadorPedido); } finally { AtualizarProcessadorLido(); travaProcessador.Release(); }
    }

    // As faixas são lidas uma vez por início: sem isto, "agora" seguiria no valor daquele momento.
    void AtualizarProcessadorLido()
    {
        var (g, i) = (cpu.Gravado, cpu.Inicial);
        bool mudou = false;
        void Agora(string campo, double? v)
        {
            if (!faixas.Campos.TryGetValue("processador." + campo, out var f) || f.Atual == v) return;
            f.Atual = v;
            mudou = true;
        }
        void SeLido(string campo, double? v) { if (v is not null) Agora(campo, v); }
        SeLido("ppt", g.Ppt ?? i.Ppt);
        SeLido("tdc", g.Tdc ?? i.Tdc);
        SeLido("edc", g.Edc ?? i.Edc);
        SeLido("limiteTemperatura", g.LimiteTemperatura ?? i.LimiteTemperatura);
        SeLido("fmaxDeslocamento", g.FmaxDeslocamento ?? i.FmaxDeslocamento);
        SeLido("fmax", faixas.Campos.GetValueOrDefault("processador.fmax")?.Padrao + (g.FmaxDeslocamento ?? i.FmaxDeslocamento));
        SeLido("pboEscala", (g.PboEscala ?? i.PboEscala) is bool pbo ? pbo ? 1 : 0 : null);
        if (g.CoNucleos.Count > 0) Agora("coTodos", g.CoNucleos.Distinct().Count() == 1 ? g.CoNucleos[0] : null);
        double? smt = cpu.SmtAoReiniciar is bool novo ? novo ? 1 : 0 : null;
        if (faixas.Campos.TryGetValue("processador.smt", out var fs) && fs.AoReiniciar != smt)
        {
            fs.AoReiniciar = smt;
            mudou = true;
            lock (travaMaquina) maquina.SmtAoReiniciar = cpu.SmtAoReiniciar;
            SalvarMaquina();
        }
        if (!mudou) return;
        SalvarFaixas();
        _ = Evento("faixas", null);
    }

    void MarcarPendenteProcessador(ConfigProcessador alvo)
    {
        lock (travaMaquina) AjustesConfirmados.Aplicado(maquina, config.PerfilAtivo, alvo, Formato.Agora);
        SalvarMaquina();
    }

    void MarcarPendenteGpu(ConfigPlacaDeVideo alvo)
    {
        lock (travaMaquina) AjustesConfirmados.Aplicado(maquina, config.PerfilAtivo, alvo, Formato.Agora);
        SalvarMaquina();
    }

    void ConferirPendentes(bool queda)
    {
        AjustesConfirmados.Completar(config, maquina);
        // Com a inicialização rápida do Windows, "Desligar" também só suspende os serviços: ficar sem energia nesse meio não é culpa do ajuste, que segue pendente.
        if (queda && maquina.Suspenso)
        {
            maquina.PendenteDesde = Formato.Agora;
            Registro.Info("Partida completa do PC após suspensão ou desligamento com a inicialização rápida do Windows.");
            return;
        }
        if (!queda) { AjustesConfirmados.ConfirmarPendentes(maquina, config.PerfilAtivo); return; }
        Registro.Aviso("A sessão anterior terminou sem desligamento normal do SetupHub.");
        Perfil? DeFabrica(Perfil p)
        {
            var f = Padroes.Fabrica(p, Controlaveis(), faixas.Pecas.PlacaDeVideo.Fabricante);
            if (f is not null) Padroes.AjustarAoHardware(new Config { Perfis = new() { f } }, faixas);
            return f;
        }
        var (processador, gpu) = AjustesConfirmados.Voltar(config, maquina, DeFabrica, faixas);
        if (!processador && !gpu) return;
        GravarConfig(config);
        foreach (var peca in new[] { processador ? "do processador" : null, gpu ? "da placa de vídeo" : null }.OfType<string>())
            Avisar($"Desligamento inesperado após um ajuste {peca}. Último valor confirmado restaurado, também no perfil {config.PerfilAtivo}.");
    }

    void Confirmar()
    {
        bool algo;
        lock (travaMaquina)
        {
            if (maquina.PendenteDesde == 0 || Formato.Agora - maquina.PendenteDesde < 30 * 60 * 1000) return;
            algo = AjustesConfirmados.ConfirmarPendentes(maquina, config.PerfilAtivo);
            maquina.PendenteDesde = 0;
        }
        if (algo) { SalvarMaquina(); Registro.Info("Ajustes de processador e placa de vídeo confirmados por 30 minutos de uso."); }
    }

    static List<string> WindowsSistema(ConfigWindows w)
    {
        var falhas = new List<string>();
        if (w.AgendamentoGpu is bool ag)
        {
            try
            {
                using var k = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
                int v = ag ? 2 : 1;
                if (k.GetValue("HwSchMode") is not int atual || atual != v) k.SetValue("HwSchMode", v, RegistryValueKind.DWord);
                if (k.GetValue("HwSchMode") is not int lido || lido != v) falhas.Add("agendamento da placa de vídeo");
            }
            catch (Exception e) { falhas.Add("agendamento da placa de vídeo: " + e.Message); }
        }
        return falhas;
    }

    Config ComPerfil(Config atual, Perfil p)
    {
        var n = Json.Copia(atual);
        foreach (var a in p.Areas)
        {
            switch (a)
            {
                // O nível guardado manda sobre a cópia do perfil: ajuste feito no nível vale em todo perfil que usa ele.
                case "ventoinhas" when p.Ventoinhas is not null && n.NiveisVentoinhas.ContainsKey(p.Ventoinhas.Nivel):
                    Padroes.AplicarNivel(n, n.Ventoinhas, p.Ventoinhas.Nivel, n.Ventoinhas.Saidas.Select(s => s.Id).Append("gpu"));
                    n.Ventoinhas.Nivel = p.Ventoinhas.Nivel;
                    break;
                case "ventoinhas" when p.Ventoinhas is not null:
                    foreach (var s in p.Ventoinhas.Saidas)
                    {
                        var alvo = n.Ventoinhas.Saidas.FirstOrDefault(x => x.Id == s.Id);
                        if (alvo is null) continue;
                        alvo.Modo = s.Modo; alvo.Fixo = s.Fixo; alvo.Fontes = s.Fontes.ToList(); alvo.Combinar = s.Combinar;
                        alvo.Curva = s.Curva.Select(x => new Ponto(x.T, x.P)).ToList(); alvo.Suavizacao = s.Suavizacao; alvo.Histerese = s.Histerese; alvo.PararAbaixo = s.PararAbaixo;
                    }
                    n.Ventoinhas.Gpu = Json.Copia(p.Ventoinhas.Gpu);
                    n.Ventoinhas.Nivel = p.Ventoinhas.Nivel;
                    break;
                case "luz" when p.Luz is not null:
                    // Saídas e biblioteca de planos são da máquina, não do perfil.
                    n.Luz.Plano = p.Luz.Plano; n.Luz.Ligada = p.Luz.Ligada;
                    if (!n.Luz.Planos.Any(x => x.Nome == p.Luz.Plano)) { var pl = p.Luz.Planos.FirstOrDefault(x => x.Nome == p.Luz.Plano); if (pl is not null) n.Luz.Planos.Add(Json.Copia(pl)); }
                    break;
                // Campo travado neste hardware fica de fora; o perfil continua com ele para quando voltar a valer.
                case "processador" when p.Processador is not null:
                    var smt = n.Processador.Smt;
                    n.Processador = Validacao.SemTravados(p.Processador, faixas, "processador");
                    n.Processador.Smt = smt;
                    n.Processador.Ppt = Padroes.Ppt(faixas, n.Processador.Ppt);
                    if (n.Processador.Ppt < 0) n.Processador.Ppt = null;
                    break;
                // Placa sem ajustes: o que o perfil guarda dela não vale aqui, e copiá-lo faria a troca de perfil ser recusada. O limite de quadros vai pelo RivaTuner.
                case "graficos" when Validacao.PlacaDeVideoSemAjustes(faixas) is not null: n.Jogos.Global.LimiteQuadros = p.Graficos?.LimiteQuadros; break;
                case "placaDeVideo" when Validacao.PlacaDeVideoSemAjustes(faixas) is not null: break;
                case "placaDeVideo" when p.PlacaDeVideo is not null: n.PlacaDeVideo = Validacao.SemTravados(p.PlacaDeVideo, faixas, "placaDeVideo"); break;
                case "graficos" when p.Graficos is not null: n.Jogos.Global = Validacao.SemTravados(p.Graficos, faixas, "graficos"); break;
                case "sobreposicao" when p.Sobreposicao is not null: n.Jogos.Sobreposicao = Json.Copia(p.Sobreposicao); break;
                case "energia" when p.Energia is not null: n.Energia.Plano = p.Energia.Plano; break;
            }
        }
        Validacao.TirarDaVentoinhaOQueNaoAceita(n.Ventoinhas.Gpu, faixas);
        n.PerfilAtivo = p.Nome;
        return n;
    }

    const string AplicadoEConferido = "aplicado e conferido", AplicadoEmSeguida = "aplicado no próximo segundo";
    string ultimaTroca = "";

    static string Origem(string o) => o switch
    {
        "janela" => "pela janela",
        "ícone da bandeja" => "pelo ícone da bandeja",
        "atalho de teclado" => "pelo atalho de teclado",
        "comando" or "linha de comando" => "pela linha de comando",
        "programa aberto" => "por abertura de programa",
        "programa fechado" => "por fechamento do programa",
        "jogo fechado" => "por fechamento do jogo",
        "PC parado" => "por inatividade do PC",
        "retorno ao uso do PC" => "por retomada do uso do PC",
        _ when o.StartsWith("jogo ") => "por abertura do " + o.Replace(" aberto", ""),
        _ when o.StartsWith("horário") || o.StartsWith("fim do horário") => "pelo " + o,
        _ => o,
    };

    async Task<ResultadoAplicar> AplicarPerfil(string nome, string origem, Perfil? areasDeAntes = null)
    {
        Config atual;
        lock (trava) atual = config;
        var p = atual.Perfis.FirstOrDefault(x => string.Equals(x.Nome, nome, StringComparison.OrdinalIgnoreCase))
            ?? throw new ErroSetupHub($"O perfil \"{nome}\" não existe. Perfis: {string.Join(", ", atual.Perfis.Select(x => x.Nome))}.");
        var novo = ComPerfil(atual, p);
        if (areasDeAntes is not null) { novo = ComPerfil(novo, areasDeAntes); novo.PerfilAtivo = p.Nome; }
        var r = await Trocar(novo, origem, guardarNoPerfil: false, regravarPlacaDeVideo: p.Nome == atual.PerfilAtivo);
        int ok = r.Areas.Values.Count(v => v is AplicadoEConferido or AplicadoEmSeguida);
        var adiadas = r.Areas.Where(kv => kv.Value is not (AplicadoEConferido or AplicadoEmSeguida) && !kv.Value.StartsWith("falhou")).Select(kv => $"; {kv.Key}: {kv.Value}");
        ultimaTroca = $"{p.Nome} às {DateTime.Now:HH:mm}, {Origem(origem)}. {ok} de {r.Areas.Count} áreas aplicadas" + string.Concat(adiadas) + (r.Falhas.Count > 0 ? $"; falhou: {string.Join(", ", r.Falhas)}" : ".");
        Registro.Info("Perfil " + ultimaTroca);
        return r;
    }

    async Task SalvarPerfil(string nome, List<string>? areas)
    {
        Config atual;
        lock (trava) atual = config;
        var n = Json.Copia(atual);
        var p = n.Perfis.FirstOrDefault(x => string.Equals(x.Nome, nome, StringComparison.OrdinalIgnoreCase));
        if (p is null) { p = new Perfil { Nome = nome, Areas = areas ?? new() { "ventoinhas", "processador", "placaDeVideo", "luz", "energia" } }; n.Perfis.Add(p); }
        else if (areas is not null) p.Areas = areas;
        GuardaPerfil.Tudo(n, p);
        n.PerfilAtivo = p.Nome;
        await Trocar(n, "perfil salvo");
    }
}
