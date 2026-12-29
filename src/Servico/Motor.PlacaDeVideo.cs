using SetupHub.Nucleo;
using SetupHub.Servico.Hardware.PlacasDeVideo;

namespace SetupHub.Servico;

sealed partial class Motor
{
    // Uma instalação de driver tira e devolve o adaptador mais de uma vez.
    const int EsperaDriverAssentar = 5000, EsperaOutraPlacaFirmar = 120000;
    static readonly int[] NovasTentativas = { 30000, 120000 };
    string? outraPlaca;
    long outraPlacaDesde;

    IDisposable? vigiaDeVideo;
    Timer? relogioDeVideo;
    int tentativaDeVideo;
    public Action? ReiniciarProcesso;

    void VigiarPlacaDeVideo()
    {
        relogioDeVideo = new Timer(_ => ConferirPlacaDeVideo(), null, Timeout.Infinite, Timeout.Infinite);
        vigiaDeVideo = AdaptadoresVideo.Vigiar(() => { try { relogioDeVideo?.Change(EsperaDriverAssentar, Timeout.Infinite); } catch (ObjectDisposedException) { } });
        if (vigiaDeVideo is null) Registro.Aviso("O Windows não aceitou avisar troca de placa ou de driver de vídeo: a mudança só será vista ao reiniciar o serviço.");
    }

    // O driver pode terminar de carregar depois do serviço.
    void TentarPlacaDeVideoDeNovo()
    {
        if (ajustesVideo is { Pronto: false } && tentativaDeVideo < NovasTentativas.Length) relogioDeVideo?.Change(NovasTentativas[tentativaDeVideo++], Timeout.Infinite);
    }

    // As bibliotecas do driver ficam carregadas no processo: só um processo novo carrega as da versão instalada.
    void ConferirPlacaDeVideo()
    {
        try
        {
            if (parado) return;
            var agora = PecasPc.Identificar();
            // Sem driver de fabricante conhecido a troca ainda está no meio: o adaptador volta a avisar quando terminar.
            if (agora.PlacaDeVideo.Modelo.Length == 0) return;
            if (EsperarOutraPlaca(agora.PlacaDeVideo.Modelo) is > 0 and int falta) { relogioDeVideo?.Change(falta, Timeout.Infinite); return; }
            string? motivo = !agora.MesmaPlacaDeVideo(faixas.Pecas) ? $"placa de vídeo ou driver mudou para \"{agora.PlacaDeVideo.Modelo}\", driver {agora.DriverDeVideo}"
                : LigacaoComDriverMudou(agora.PlacaDeVideo) ? "o driver de vídeo foi recarregado" : null;
            if (motivo is null) { TentarPlacaDeVideoDeNovo(); return; }
            if (tarefa is { Rodando: true } || !rodando) { relogioDeVideo?.Change(NovasTentativas[0], Timeout.Infinite); return; }
            Registro.Info($"Reiniciando o serviço: {motivo}.");
            Parar(false);
            ReiniciarProcesso?.Invoke();
        }
        catch (Exception e) { Registro.Erro("Conferir a placa de vídeo", e); }
    }

    // Com duas placas, a do processador pode aparecer sozinha enquanto o driver da dedicada é instalado: adotá-la apagaria os ajustes da dedicada.
    int EsperarOutraPlaca(string modelo)
    {
        var conhecida = faixas.Pecas.PlacaDeVideo.Modelo;
        if (conhecida.Length == 0 || modelo == conhecida) { outraPlaca = null; return 0; }
        if (outraPlaca != modelo) { outraPlaca = modelo; outraPlacaDesde = Environment.TickCount64; }
        return (int)Math.Max(0, EsperaOutraPlacaFirmar - (Environment.TickCount64 - outraPlacaDesde));
    }

    bool LigacaoComDriverMudou(Peca placa)
    {
        if (ajustesVideo is null) return !sensores.TemGpu;
        if (ajustesVideo.Pronto) return !ajustesVideo.Responde();
        using var nova = AjustesPlacaDeVideoPorFabricante.Para(placa);
        nova?.Abrir();
        return nova is { Pronto: true };
    }
}
