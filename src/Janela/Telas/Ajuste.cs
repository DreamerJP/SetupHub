using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

// O que a busca encontra. O nome é o da linha na tela, que ela procura para destacar.
sealed record Ajuste(string Nome, string Secao, string? Aba = null, string? Campo = null)
{
    public string Tela => Secao == "telas" && Painel.MonitorNoSistema ? "sistema" : Secao;

    // Campo recusado ou nunca citado pelo driver não tem linha na tela.
    public bool Existe(Faixas? f) => f is null || (Secao != "luz" || f.Placa.Luz is not null) && (Campo is null || Aceito(f, Campo));

    static bool Aceito(Faixas f, string campo) => campo.StartsWith("telas.")
        ? f.Telas.Any(t => t.Suporta.Contains(campo["telas.".Length..]))
        : f.Campos.GetValueOrDefault(campo) is { Disponivel: true };

    public static readonly Ajuste[] Todos =
    [
        new("Modo de consumo", "processador", "desempenho"), new("Ajuste automático do processador", "processador", "desempenho", "processador.coTodos"),
        new("Consumo (PPT)", "processador", "manual", "processador.ppt"), new("Corrente contínua (TDC)", "processador", "manual", "processador.tdc"), new("Corrente de pico (EDC)", "processador", "manual", "processador.edc"),
        new("Temperatura máxima", "processador", "manual", "processador.limiteTemperatura"), new("Aumento do clock máximo", "processador", "manual", "processador.fmaxDeslocamento"),
        new("Escala do PBO", "processador", "manual", "processador.pboEscala"), new("Curve Optimizer", "processador", "manual", "processador.coTodos"),
        new("SMT", "processador", "manual", "processador.smt"), new("X3D Gaming Mode", "processador", "manual", "processador.x3dJogo"),

        new("Limite de energia", "placaDeVideo", null, "placaDeVideo.limiteEnergia"), new("Tensão", "placaDeVideo", null, "placaDeVideo.tensao"), new("Clock máximo", "placaDeVideo", null, "placaDeVideo.clockMax"),
        new("Clock da memória", "placaDeVideo", null, "placaDeVideo.clockMemoria"), new("Tempos rápidos da memória", "placaDeVideo", null, "placaDeVideo.memoriaRapida"), new("Cache de sombreadores", "placaDeVideo"),
        new("Nitidez na área de trabalho", "placaDeVideo", null, "graficos.nitidezAreaTrabalho"), new("Ampliar vídeos", "placaDeVideo", null, "graficos.ampliacaoVideo"),

        new("Curva das ventoinhas", "ventoinhas"), new("Temperatura de referência", "ventoinhas"), new("Calibração", "ventoinhas"), new("Suavização", "ventoinhas"), new("Histerese", "ventoinhas"), new("Parar em repouso", "ventoinhas"), new("Local no gabinete", "ventoinhas"),

        new("Efeitos de luz", "luz"), new("Brilho", "luz"), new("Mesmo efeito em todas", "luz"), new("Apagar com a tela desligada", "luz"), new("Luz mais quente à noite", "luz"),

        new("Taxa de atualização", "telas"), new("FreeSync", "telas", null, "telas.freesync"), new("G-SYNC compatível", "telas", null, "graficos.modoEnergia"), new("Resolução virtual", "telas", null, "telas.vsr"),
        new("Escala pela placa de vídeo", "telas", null, "telas.escalaGpu"), new("Modo de escala", "telas", null, "telas.modoEscala"), new("Escala inteira", "telas", null, "telas.escalaInteira"), new("Profundidade de cor", "telas", null, "telas.profundidadeCor"),
        new("Formato de cor", "telas", null, "telas.formatoPixel"), new("Saturação", "telas", null, "telas.cor"), new("Contraste", "telas", null, "telas.cor"), new("Temperatura da cor", "telas", null, "telas.cor"),
        new("Nova resolução", "telas", null, "telas.resolucoes"),

        new("Perfil do PC", "jogos", "jogos"), new("Limite de quadros", "perfis", "graficos"), new("Adicionar jogo", "jogos", "jogos"),
        .. AcoesJogos.Chaves.Select(c => new Ajuste(c.Nome, "perfis", "graficos", "graficos." + c.Chave)),
        new("Nitidez de imagem", "perfis", "graficos", "graficos.nitidez"), new("Tesselação", "perfis", "graficos", "graficos.tesselacao"), new("Suavização de bordas", "perfis", "graficos", "graficos.suavizacao"),
        new("Sincronia vertical", "perfis", "graficos", "graficos.vsync"), new("Filtro de texturas", "perfis", "graficos", "graficos.anisotropica"), new("Baixa latência", "perfis", "graficos", "graficos.modoEnergia"),
        new("Energia da placa", "perfis", "graficos", "graficos.modoEnergia"), new("Sobreposição no jogo", "jogos", "sobreposicao"), new("Posição na tela", "jogos", "sobreposicao"), new("Letra e cor", "jogos", "sobreposicao"), new("Atalho para mostrar e esconder", "jogos", "sobreposicao"),

        new("Plano de energia", "energia"), new("Consumo hoje", "energia"), new("Clock do processador", "energia"), new("Preferência de energia", "energia"), new("Núcleos ativos no mínimo", "energia"), new("Impulso do processador", "energia"),
        new("Economia do PCI Express", "energia"), new("Desligar a tela e suspender", "energia"), new("Suspensão seletiva do USB", "energia"), new("Modo de jogo", "energia"),
        new("Agendamento pela placa de vídeo", "energia"), new("Otimização de jogos em janela", "energia"), new("Taxa variável em janela", "energia", null, "telas.freesync"), new("Gravação da Xbox Game Bar", "energia"),
        new("Não perturbe durante o jogo", "energia"), new("Precisão do ponteiro", "energia"), new("Transparência das janelas", "energia"),

        new("Atalho de teclado", "perfis"), new("Ao abrir um programa", "perfis"), new("Em um horário", "perfis"), new("PC sem uso", "perfis"), new("Exportar ou importar perfil", "perfis"),

        new("Memória", "sistema"), new("Atualização da BIOS", "sistema"), new("Opções da BIOS", "sistema", null, "sistema.bios"),

        new("Tema", "configuracoes"), new("Espaçamento", "configuracoes"), new("Tamanho do texto", "configuracoes"), new("Cor do processador", "configuracoes"), new("Cor da placa de vídeo", "configuracoes"),
        new("Alertas de temperatura", "configuracoes"), new("Abrir com o Windows", "configuracoes"), new("Temperaturas ao lado do relógio", "configuracoes"), new("Ocultar o ícone do SetupHub", "configuracoes"),
        new("Atualização do SetupHub", "configuracoes"), new("Relatório para suporte", "configuracoes"), new("Quadros do Início", "configuracoes"),
    ];
}
