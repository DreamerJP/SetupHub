namespace SetupHub.Nucleo;

public static class Padroes
{
    // A bomba fica na BIOS: a curva de ventoinha baixaria demais a rotação dela.
    static IEnumerable<string> SaidasDoNivel(ConfigVentoinhas v) => v.Saidas.Where(s => s.Id != "bomba").Select(s => s.Id).Append("gpu");

    // A ordem é a das colunas do arquivo de histórico.
    public static List<string> CanaisHistorico(Placa p)
    {
        var canais = new List<string>
        {
            "cpu.temp", "cpu.consumo", "cpu.clock", "cpu.uso", "cpu.tensao",
            "gpu.temp", "gpu.quente", "gpu.memoria", "gpu.consumo", "gpu.clock", "gpu.uso", "gpu.vram", "gpu.tensao",
            "placa.sistema", "placa.vrm", "placa.chipset", "ssd.temp", "memoria.uso", "fps",
        };
        foreach (var id in p.Ventoinhas.Select(v => v.Id).Append("gpu")) { canais.Add("fan." + id); canais.Add("pct." + id); }
        return canais;
    }

    public static readonly string[] Niveis = { "silencioso", "equilibrado", "forte", "maximo" };

    // Planos de energia que o SetupHub cria no Windows; os do próprio Windows ficam de fora da tela.
    public static readonly (string Id, string Nome, string Descricao)[] PlanosEnergia =
    {
        ("economia", "Economia", "Processador limitado a 30%, sem turbo"),
        ("equilibrado", "Equilibrado", "Turbo sob demanda, economia em repouso"),
        ("desempenho", "Desempenho", "Clock alto constante, sem economia"),
    };

    public static string NomePlano(string? id) => PlanosEnergia.FirstOrDefault(p => p.Id == id).Nome ?? id ?? "";

    // Nenhum plano desliga a tela nem suspende o PC sozinho; quem quiser, liga no próprio plano.
    // 30% de teto: abaixo de uns 26% o Ryzen sai do degrau mais baixo e passa a pausar, caindo para uns 450 MHz efetivos.
    public static PlanoEnergia PlanoEnergiaPadrao(string id) => id switch
    {
        "economia" => new() { Id = id, ProcessadorMinimo = 5, ProcessadorMaximo = 30, NucleosMinimos = 10, PreferenciaEnergia = 100, Impulso = "desligado", SuspensaoUsb = false, EconomiaPcie = "maximo", DesligarTela = 0, Suspender = 0 },
        "desempenho" => new() { Id = id, ProcessadorMinimo = 100, ProcessadorMaximo = 100, NucleosMinimos = 100, PreferenciaEnergia = 10, Impulso = "agressivo", SuspensaoUsb = false, EconomiaPcie = "desligado", DesligarTela = 0, Suspender = 0 },
        _ => new() { Id = "equilibrado", ProcessadorMinimo = 5, ProcessadorMaximo = 100, NucleosMinimos = 100, PreferenciaEnergia = 80, Impulso = "agressivo", SuspensaoUsb = false, EconomiaPcie = "moderado", DesligarTela = 0, Suspender = 0 },
    };

    public const double CriticaCpu = 90;
    public const double CriticaGpu = 90;
    public const double AlertaCpu = 90;
    public const double AlertaGpu = 100;

    // Quanto antes do limite da peça o alerta avisa.
    const double FolgaCpu = 5, FolgaQuente = 10, FolgaNucleo = 5;

    public static void AlertasPeloLimite(Config c, Faixas f)
    {
        double? Limite(string campo) => f.Campos.GetValueOrDefault(campo) is { Disponivel: true } x ? x.Padrao ?? x.Atual : null;
        foreach (var a in c.Alertas.Where(a => a.PeloLimite))
        {
            var novo = a.Sensor switch
            {
                "cpu.temp" => Limite("processador.limiteTemperatura") - FolgaCpu,
                "gpu.quente" => Limite("placaDeVideo.limiteQuente") - FolgaQuente ?? Limite("placaDeVideo.limiteNucleo") - FolgaNucleo,
                _ => null,
            };
            if (novo is double v) a.Acima = v;
        }
    }

    // Valor de alerta mudado por quem usa deixa de seguir o limite da peça.
    public static void AlertasAMao(Config novo, Config anterior)
    {
        foreach (var a in novo.Alertas.Where(a => a.PeloLimite))
            if (anterior.Alertas.FirstOrDefault(x => x.Tipo == a.Tipo && x.Sensor == a.Sensor) is { PeloLimite: true } antes && antes.Acima != a.Acima) a.PeloLimite = false;
    }

    // Temperatura em que a leitura fica vermelha: a do alerta configurado para ela.
    public static double Alerta(Config? c, string sensor, double padrao) =>
        c?.Alertas.FirstOrDefault(a => a.Tipo == "temperatura" && a.Sensor == sensor)?.Acima ?? padrao;

    public static List<Ponto> CurvaNivel(string nivel, bool processador) => (nivel, processador) switch
    {
        ("silencioso", true) => new() { new(40, 22), new(60, 30), new(75, 50), new(85, 80), new(90, 100) },
        ("silencioso", false) => new() { new(60, 0), new(65, 20), new(75, 40), new(85, 70), new(90, 100) },
        ("forte", true) => new() { new(40, 35), new(55, 50), new(70, 75), new(80, 90), new(88, 100) },
        ("forte", false) => new() { new(40, 30), new(55, 45), new(70, 70), new(80, 85), new(88, 100) },
        ("maximo", _) => new() { new(20, 100), new(90, 100) },
        (_, true) => new() { new(40, 25), new(60, 40), new(75, 65), new(85, 90), new(90, 100) },
        _ => new() { new(40, 20), new(60, 35), new(75, 45), new(85, 75), new(90, 100) },
    };

    public static List<Ponto> CurvaGpu(string nivel) => nivel switch
    {
        "silencioso" => new() { new(40, 20), new(55, 25), new(70, 40), new(80, 65), new(90, 100) },
        "forte" => new() { new(40, 35), new(55, 45), new(65, 60), new(75, 80), new(85, 100) },
        "maximo" => new() { new(30, 100), new(45, 100), new(60, 100), new(75, 100), new(90, 100) },
        _ => new() { new(40, 25), new(55, 35), new(70, 50), new(80, 75), new(90, 100) },
    };

    public static void AplicarNivel(ConfigVentoinhas v, string nivel, IEnumerable<string>? ids = null)
    {
        var alvo = ids is null ? null : new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        foreach (var s in v.Saidas)
        {
            if (alvo is not null && !alvo.Contains(s.Id)) continue;
            bool cpu = s.Id == "cpu";
            if (nivel == "maximo") { s.Modo = "fixo"; s.Fixo = 100; continue; }
            s.Modo = "curva";
            s.Curva = CurvaNivel(nivel, cpu);
            s.Fontes = cpu ? new() { "cpu" } : new() { "cpu", "gpu" };
            s.Combinar = "maior";
        }
        if (alvo is null || alvo.Contains("gpu"))
        {
            v.Gpu.Modo = "curva";
            v.Gpu.Curva = CurvaGpu(nivel);
        }
        if (alvo is null) v.Nivel = nivel;
    }

    // Saída que ganhou controle depois de a configuração existir entra mandada pela BIOS: quem decide assumir é o usuário.
    public static bool CompletarSaidas(Config c, IEnumerable<VentoinhaPlaca> controlaveis)
    {
        bool mudou = false;
        foreach (var v in controlaveis)
        {
            if (c.Ventoinhas.Saidas.Any(s => s.Id == v.Id)) continue;
            var s = new SaidaVentoinha { Id = v.Id, Nome = v.Nome };
            var nivel = c.Ventoinhas.Nivel is { Length: > 0 } n && n != "maximo" ? n : "equilibrado";
            AplicarNivel(new ConfigVentoinhas { Saidas = { s } }, nivel, new[] { v.Id });
            s.Modo = "bios";
            c.Ventoinhas.Saidas.Add(s);
            mudou = true;
        }
        return mudou;
    }

    public static NivelVentoinhas Guardar(ConfigVentoinhas v) => new() { Saidas = v.Saidas.Select(Json.Copia).ToList(), Gpu = Json.Copia(v.Gpu) };

    // O nível guardado manda; sem ele (nível nunca usado) valem as curvas de fábrica.
    public static void AplicarNivel(Config c, ConfigVentoinhas v, string nivel, IEnumerable<string> ids)
    {
        if (!c.NiveisVentoinhas.TryGetValue(nivel, out var g)) { AplicarNivel(v, nivel, ids); return; }
        var alvo = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        foreach (var s in v.Saidas)
        {
            var o = g.Saidas.FirstOrDefault(x => x.Id == s.Id);
            if (o is null || !alvo.Contains(s.Id)) continue;
            s.Modo = o.Modo; s.Fixo = o.Fixo; s.Fontes = o.Fontes.ToList(); s.Combinar = o.Combinar;
            s.Curva = o.Curva.Select(x => new Ponto(x.T, x.P)).ToList(); s.Suavizacao = o.Suavizacao; s.Histerese = o.Histerese; s.PararAbaixo = o.PararAbaixo;
        }
        if (alvo.Contains("gpu")) v.Gpu = Json.Copia(g.Gpu);
    }

    public static EfeitoLuz Efeito(string tipo, string[] cores, int brilho = 100, int velocidade = 1, bool arcoIris = false, string fonte = "cpu")
        => new() { Tipo = tipo, Cores = cores.ToList(), Brilho = brilho, Velocidade = velocidade, ArcoIris = arcoIris, Fonte = fonte };

    public static readonly (string Tipo, string Nome)[] Quadros =
    {
        ("processador", "Processador"), ("placaDeVideo", "Placa de vídeo"), ("ventoinhas", "Ventoinhas"),
        ("luz", "Luz"), ("jogos", "Jogos"), ("energia", "Energia"), ("sistema", "Sistema"),
    };

    public static readonly (string Id, string Nome)[] LocaisVentoinha =
    {
        ("processador", "Processador"), ("entrada-frente", "Entrada, frente"), ("entrada-base", "Entrada, base"), ("saida-traseira", "Saída, traseira"), ("saida-topo", "Saída, topo"),
    };

    public static List<CartaoInicio> QuadrosInicio() => Quadros.Select(q => new CartaoInicio { Tipo = q.Tipo }).ToList();

    // Cores e faixas do efeito de temperatura do MSI Center.
    public static List<string> CoresTemperatura() => new() { "#00FF00", "#0000FF", "#FF0000" };

    public static List<PlanoLuz> PlanosProntos() => new()
    {
        new() { Nome = "Temperatura", Pronto = true, Efeito = new EfeitoLuz { Tipo = "temperatura", Cores = CoresTemperatura(), Brilho = 100, Fonte = "cpu" } },
        new() { Nome = "Arco-íris", Pronto = true, Efeito = Efeito("onda", new[] { "#FF0000" }, 60, 0, true) },
        new() { Nome = "Foco", Pronto = true, Efeito = Efeito("fixo", new[] { "#DDE8FF" }, 40) },
        new() { Nome = "Respiração", Pronto = true, Efeito = Efeito("respiracao", new[] { "#FF7A2E" }, 20, 0) },
        new() { Nome = "Chama", Pronto = true, Efeito = Efeito("chama", new[] { "#FF3B1F", "#FFD166" }, 80) },
        new() { Nome = "Anel de cor", Pronto = true, Efeito = Efeito("anel", new[] { "#FF0000" }, 60, 0, true) },
        new() { Nome = "Rastro de luz", Pronto = true, Efeito = Efeito("meteoro", new[] { "#FF0000" }, 60, 0, true) },
        new() { Nome = "Cores do dia", Pronto = true, Efeito = Efeito("horario", new[] { "#1E4F9A", "#F7FBFF", "#FF8A3D" }, 70) },
        new() { Nome = "Jogo", Pronto = true, Efeito = Efeito("jogo", new[] { "#3E7BFA", "#8BB2FF" }, 80) },
        new() { Nome = "Carga", Pronto = true, Efeito = Efeito("carga", new[] { "#2E7BD6", "#FF3B1F" }, 80) },
        new() { Nome = "Música", Pronto = true, Efeito = Efeito("musica", new[] { "#A8E06C" }, 100, 1, true) },
        new() { Nome = "Alerta", Pronto = true, Efeito = Efeito("alerta", new[] { "#3E7BFA" }, 20) },
        new() { Nome = "Desligada", Pronto = true, Efeito = Efeito("desligado", new[] { "#000000" }, 0) },
    };

    public static Config Config(IEnumerable<VentoinhaPlaca> ventoinhas, IEnumerable<SaidaLuzPlaca> luz, Fabricante placaDeVideo = Fabricante.Desconhecido)
    {
        var c = new Config();
        foreach (var v in ventoinhas)
            c.Ventoinhas.Saidas.Add(new SaidaVentoinha { Id = v.Id, Nome = v.Nome, Modo = "bios" });
        AplicarNivel(c.Ventoinhas, "equilibrado", SaidasDoNivel(c.Ventoinhas));
        c.Ventoinhas.Nivel = "equilibrado";
        var gabinete = c.Ventoinhas.Saidas.Select(s => s.Id).Where(id => id is not ("cpu" or "bomba")).ToList();
        if (gabinete.Count > 0) c.Ventoinhas.Grupos.Add(new Grupo { Nome = "Gabinete", Tipo = "ventoinhas", Itens = gabinete });
        foreach (var s in luz)
            c.Luz.Saidas.Add(new SaidaLuz { Id = s.Id, Nome = s.Nome, Leds = s.Leds, Ativa = true });
        c.Luz.Planos = PlanosProntos();
        c.Luz.Plano = "Temperatura";
        c.Alertas.Add(new Alerta { Tipo = "temperatura", Sensor = "cpu.temp", Acima = AlertaCpu, PeloLimite = true });
        c.Alertas.Add(new Alerta { Tipo = "temperatura", Sensor = "gpu.quente", Acima = AlertaGpu, PeloLimite = true });
        c.Alertas.Add(new Alerta { Tipo = "ventoinha-parada", Sensor = "ventoinhas", Acima = 0 });
        c.Alertas.Add(new Alerta { Tipo = "queda-clock", Sensor = "cpu.clock", Acima = 95, Ligado = false });
        c.Aparencia.Inicio = QuadrosInicio();
        c.Energia.Plano = "equilibrado";
        c.Energia.Planos = PlanosEnergia.Select(p => PlanoEnergiaPadrao(p.Id)).ToList();
        c.Perfis = PerfisProntos(c, placaDeVideo);
        c.PerfilAtivo = "Equilibrado";
        c.Jogos.Perfil = PerfilDosJogos(c);
        c.Versao = Migracao.Versao;
        return c;
    }

    public static string? PerfilDosJogos(Config c) => c.Perfis.Any(p => p.Nome == NomesProntos[2]) ? NomesProntos[2] : null;

    public static string NomeLivre(Config c, string nome)
    {
        bool Usado(string n) => c.Perfis.Any(p => p.Nome.Equals(n, StringComparison.OrdinalIgnoreCase));
        if (!Usado(nome)) return nome;
        int k = 2;
        while (Usado($"{nome} {k}")) k++;
        return $"{nome} {k}";
    }

    public static List<Perfil> PerfisProntos(Config baseConfig, Fabricante placaDeVideo = Fabricante.Desconhecido)
    {
        bool nvidia = placaDeVideo == Fabricante.Nvidia;
        var lista = new List<Perfil>();
        // ppt: nulo deixa o padrão de fábrica; PptMaximo e PptEco viram watts quando a faixa do processador é lida (AjustarAoHardware).
        Perfil Montar(string nome, string nivel, string luz, string? energia, ConfigPlacaDeVideo placa, int? ppt, Ajustes3D graficos, string atalho)
        {
            var v = Json.Copia(baseConfig.Ventoinhas);
            AplicarNivel(v, nivel, SaidasDoNivel(v));
            v.Nivel = nivel;
            v.Grupos = new();
            // O perfil guarda só o plano de luz; saídas e biblioteca de planos são da máquina.
            var l = new ConfigLuz { Plano = luz, Saidas = new(), Planos = new() };
            return new Perfil
            {
                Nome = nome, Pronto = true, Atalho = atalho,
                Areas = new() { "ventoinhas", "processador", "placaDeVideo", "luz", "energia", "graficos" },
                Ventoinhas = v, Luz = l,
                Processador = new ConfigProcessador { Ppt = ppt },
                PlacaDeVideo = placa, Graficos = graficos,
                Energia = new ConfigEnergia { Plano = energia },
            };
        }
        lista.Add(Montar(NomesProntos[0], "silencioso", "Respiração", "economia", nvidia ? new() { LimiteEnergia = MenorEnergia } : new() { Modo = "eficiencia" }, PptEco, GraficosProntos(NomesProntos[0], nvidia), "Ctrl+Alt+1"));
        lista.Add(Montar(NomesProntos[1], "equilibrado", "Temperatura", "equilibrado", new() { LimiteEnergia = 0 }, null, GraficosProntos(NomesProntos[1], nvidia), "Ctrl+Alt+2"));
        lista.Add(Montar(NomesProntos[2], "forte", "Foco", "desempenho", new() { LimiteEnergia = nvidia ? MaiorEnergia : 10 }, PptMaximo, GraficosProntos(NomesProntos[2], nvidia), "Ctrl+Alt+3"));
        return lista;
    }

    // Extremos da faixa do limite de energia: viram o que a placa aceita quando a faixa dela é lida (AjustarAoHardware).
    const int MenorEnergia = -100, MaiorEnergia = 100;

    // AMD: valores que o Adrenalin 26.12.1 grava nos modos HYPR-RX Eco, HYPR-RX e Qualidade.
    // NVIDIA: o painel dela indica limite de quadros para gastar menos, fila de um quadro para menor latência e desempenho máximo para manter o clock.
    static Ajustes3D GraficosProntos(string nome, bool nvidia) => nome switch
    {
        "Econômico" when nvidia => new() { AntiLag = false, ModoEnergia = "normal", LimiteQuadros = 60 },
        "Desempenho" when nvidia => new() { AntiLag = true, ModoEnergia = "maximo", LimiteQuadros = 0 },
        _ when nvidia => new() { AntiLag = true, ModoEnergia = "normal", LimiteQuadros = 0 },
        "Econômico" => new() { AntiLag = false, Boost = false, Chill = true, ChillMin = 60, ChillMax = 60, Rsr = false, Fsr = true, FsrQuadros = false, Afmf = true, AfmfDesempenho = "desempenho", AmpliacaoVideo = false },
        "Desempenho" => new() { AntiLag = true, Boost = true, Chill = false, Rsr = true, Fsr = true, FsrQuadros = true, Afmf = true, AfmfDesempenho = "automatico", AmpliacaoVideo = false },
        _ => new() { AntiLag = true, Boost = false, Chill = false, Rsr = false, Fsr = true, FsrQuadros = false, Afmf = false, AmpliacaoVideo = true },
    };

    const int VersaoPerfisProntos = 1;

    public static bool AtualizarPerfisProntos(Config c, Faixas f)
    {
        if (c.VersaoPerfis >= VersaoPerfisProntos || !f.AreasLidas.Contains("placaDeVideo") || !f.AreasLidas.Contains("graficos")) return false;
        c.VersaoPerfis = VersaoPerfisProntos;
        static bool SoAntiLag(Ajustes3D? a) => a is null || AjustesGraficos.Valores(a).Keys.All(k => k == "antiLag");
        static bool SoEnergia(ConfigPlacaDeVideo? g, bool comEnergia) =>
            g is not null && Json.Texto(g) == Json.Texto(new ConfigPlacaDeVideo { LimiteEnergia = g.LimiteEnergia }) && (comEnergia ? g.LimiteEnergia > 0 : g.LimiteEnergia is null or 0);
        if (!SoAntiLag(c.Jogos.Global)) return true;
        var genericos = PerfisProntos(new Config());
        var novos = new Config { Perfis = PerfisProntos(new Config(), f.Pecas.PlacaDeVideo.Fabricante) };
        AjustarAoHardware(novos, f);
        bool Pronta(ConfigPlacaDeVideo? g, Perfil novo) => g is not null && new[] { novo, genericos.First(x => x.Nome == novo.Nome) }.Any(x => Json.Texto(x.PlacaDeVideo) == Json.Texto(g));
        bool Prontos(Ajustes3D? a, Perfil novo) => SoAntiLag(a) || new[] { novo, genericos.First(x => x.Nome == novo.Nome) }.Any(x => Json.Texto(x.Graficos) == Json.Texto(a));
        foreach (var novo in novos.Perfis)
        {
            bool desempenho = novo.Nome == NomesProntos[2];
            if (c.Perfis.FirstOrDefault(x => x.Pronto && x.Nome == novo.Nome) is not { } p) continue;
            if (p.Areas.Contains("placaDeVideo") && (SoEnergia(p.PlacaDeVideo, desempenho) || Pronta(p.PlacaDeVideo, novo)) && (!p.Areas.Contains("graficos") || Prontos(p.Graficos, novo)))
            {
                p.PlacaDeVideo = desempenho && p.PlacaDeVideo!.LimiteEnergia > 0 ? p.PlacaDeVideo : novo.PlacaDeVideo;
                p.Graficos = novo.Graficos;
                if (!p.Areas.Contains("graficos")) p.Areas.Add("graficos");
            }
            bool deFabrica = p.Areas.Contains("graficos") && Json.Texto(p.Graficos) == Json.Texto(novo.Graficos);
            if (p.Nome != c.PerfilAtivo || !deFabrica || !(SoEnergia(c.PlacaDeVideo, desempenho) || Pronta(c.PlacaDeVideo, novo))) continue;
            c.PlacaDeVideo = Validacao.SemTravados(p.PlacaDeVideo!, f, "placaDeVideo");
            c.Jogos.Global = Validacao.SemTravados(p.Graficos!, f, "graficos");
        }
        return true;
    }

    static readonly string[] NomesProntos = { "Econômico", "Equilibrado", "Desempenho" };

    // Só o perfil pronto que mantém o nome de fábrica tem para onde voltar.
    public static bool TemFabrica(Perfil p) => p.Pronto && NomesProntos.Contains(p.Nome);

    public static Perfil? Fabrica(Perfil p, IEnumerable<VentoinhaPlaca> ventoinhas, Fabricante placaDeVideo = Fabricante.Desconhecido) =>
        TemFabrica(p) ? PerfisProntos(Config(ventoinhas, Enumerable.Empty<SaidaLuzPlaca>()), placaDeVideo).First(x => x.Nome == p.Nome) : null;

    // Só ajusta campo lido e aceito: travado ou não lido fica como está, para não se perder numa partida em que a leitura do processador falhou.
    public static void AjustarAoHardware(Config c, Faixas f)
    {
        AlertasPeloLimite(c, f);
        foreach (var p in c.Perfis)
        {
            if (p.Processador is { } pr) pr.Ppt = Ppt(f, pr.Ppt);
            if (p.PlacaDeVideo is { } g) g.LimiteEnergia = Dentro(f, "placaDeVideo.limiteEnergia", g.LimiteEnergia);
        }
    }

    // Ajustes de processador e de placa de vídeo (com os gráficos do driver) só valem no hardware em que foram feitos:
    // noutro, voltam aos da referência. Nome atual vazio é hardware ainda não lido e não troca nada.
    public static List<string> DescartarDeOutroHardware(Config c, Config referencia, string processador, string placaDeVideo)
    {
        var avisos = new List<string>();
        if (Outro(c.Hardware.Processador, processador))
        {
            avisos.Add($"Processador: ajustes feitos no {c.Hardware.Processador}, não aplicados no {processador}.");
            ManterArea(c, referencia, "processador");
        }
        if (Outro(c.Hardware.PlacaDeVideo, placaDeVideo))
        {
            avisos.Add($"Placa de vídeo: ajustes feitos na {c.Hardware.PlacaDeVideo}, não aplicados na {placaDeVideo}.");
            ManterArea(c, referencia, "placaDeVideo");
            ManterArea(c, referencia, "graficos");
        }
        if (processador.Length > 0) c.Hardware.Processador = processador;
        if (placaDeVideo.Length > 0) c.Hardware.PlacaDeVideo = placaDeVideo;
        return avisos;
    }

    // Área sem faixas lidas neste PC não tem como conferir o que veio de fora: fica como estava, em vez de recusar a importação inteira.
    public static List<string> ManterNaoLidas(Config c, Config referencia, Faixas f)
    {
        var avisos = new List<string>();
        foreach (var (area, nome) in new[] { ("processador", "Processador"), ("placaDeVideo", "Placa de vídeo"), ("graficos", "Ajustes gráficos"), ("telas", "Telas") })
        {
            if (f.AreasLidas.Contains(area)) continue;
            var antes = Json.Texto(c);
            ManterArea(c, referencia, area);
            if (Json.Texto(c) != antes) avisos.Add($"{nome}: as faixas deste hardware ainda não foram lidas; os ajustes importados não foram aplicados.");
        }
        return avisos;
    }

    static bool Outro(string feito, string atual) => feito.Length > 0 && atual.Length > 0 && !feito.Equals(atual, StringComparison.OrdinalIgnoreCase);

    // Áreas que dependem do hardware: processador, placaDeVideo, graficos e telas. Perfil e jogo levam o valor do de mesmo nome na referência.
    public static void ManterArea(Config c, Config referencia, string area)
    {
        Perfil? Ref(Perfil p) => referencia.Perfis.FirstOrDefault(x => x.Nome == p.Nome);
        PerfilJogo? RefJogo(PerfilJogo j) => referencia.Jogos.Lista.FirstOrDefault(x => string.Equals(x.Executavel, j.Executavel, StringComparison.OrdinalIgnoreCase));
        static T? Copia<T>(T? v) where T : class => v is null ? null : Json.Copia(v);
        switch (area)
        {
            case "processador":
                c.Processador = Json.Copia(referencia.Processador);
                foreach (var p in c.Perfis) p.Processador = Copia(Ref(p)?.Processador);
                foreach (var j in c.Jogos.Lista) j.Processador = Copia(RefJogo(j)?.Processador);
                break;
            case "placaDeVideo":
                c.PlacaDeVideo = Json.Copia(referencia.PlacaDeVideo);
                foreach (var p in c.Perfis) p.PlacaDeVideo = Copia(Ref(p)?.PlacaDeVideo);
                break;
            case "graficos":
                c.Jogos.Global = Json.Copia(referencia.Jogos.Global);
                foreach (var p in c.Perfis) p.Graficos = Copia(Ref(p)?.Graficos);
                foreach (var j in c.Jogos.Lista) j.Graficos = Copia(RefJogo(j)?.Graficos);
                break;
            case "telas":
                c.Telas = Json.Copia(referencia.Telas);
                break;
        }
    }

    public static int? Dentro(Faixas f, string chave, int? v)
    {
        if (v is null || !f.Campos.TryGetValue(chave, out var x) || !x.Disponivel) return v;
        return (int)Math.Clamp(v.Value, x.Min, x.Max);
    }

    // Marcas do perfil pronto que só viram watts com a faixa do processador lida.
    public const int PptMaximo = -1, PptEco = -2;

    // Sem modo Eco informado pelo processador, o Eco fica nos limites de fábrica.
    public static int? Ppt(Faixas f, int? v)
    {
        if (v is null || !f.Campos.TryGetValue("processador.ppt", out var x) || !x.Disponivel) return v;
        return v switch { PptMaximo => (int)x.Max, PptEco => Eco(f), _ => (int)Math.Clamp(v.Value, x.Min, x.Max) };
    }

    // O limite do modo Eco depende do fabricante e da geração do processador: quem informa é o processador.
    public static int? Eco(Faixas? f) => f?.Campos.GetValueOrDefault("processador.pptEco") is { Disponivel: true, Atual: double w } ? (int)w : null;

    // eco, padrao, maximo ou nulo para um limite escolhido à mão.
    public static string? ModoPpt(int? ppt, Faixas? f)
    {
        if (ppt is null) return "padrao";
        if (ppt == PptMaximo) return "maximo";
        if (ppt == PptEco) return "eco";
        if (f?.Campos.GetValueOrDefault("processador.ppt") is not { Disponivel: true } x) return null;
        return ppt == (int)x.Max ? "maximo" : ppt == Eco(f) ? "eco" : null;
    }

    // Sem a ventoinha do processador ou sem a bomba do water cooler, o processador fica sem refrigeração.
    public static bool NuncaPara(string id) => id is "cpu" or "bomba";

    // Mínimo das que nunca param: a porcentagem calibrada em que começa a girar, com folga.
    public static int Minimo(string id, Calibracao? c) => !NuncaPara(id) ? 0 : c is null || c.Inicio <= 0 ? 30 : Math.Min(60, c.Inicio + 6);

    // Curvas e valor fixo das que nunca param sobem até o mínimo delas, em todo lugar que guarda ventoinhas.
    public static void AjustarMinimos(Config c, Func<string, int> minimo)
    {
        void Subir(IEnumerable<SaidaVentoinha> saidas)
        {
            foreach (var s in saidas.Where(s => NuncaPara(s.Id)))
            {
                int m = minimo(s.Id);
                if (s.Fixo < m) s.Fixo = m;
                foreach (var p in s.Curva) if (p.P < m) p.P = m;
            }
        }
        Subir(c.Ventoinhas.Saidas);
        foreach (var n in c.NiveisVentoinhas.Values) Subir(n.Saidas);
        foreach (var p in c.Perfis) if (p.Ventoinhas is { } v) Subir(v.Saidas);
    }
}
