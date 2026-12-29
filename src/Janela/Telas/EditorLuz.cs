using System.Windows;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas;

// Ajustes do efeito que está nas saídas escolhidas; cada mudança vai na hora.
sealed class EditorLuz
{
    public readonly Pilha Raiz;
    readonly Func<EfeitoLuz, string, Task> gravar;
    EfeitoLuz? atual;
    readonly Segmentado quantas, vel, dir;
    readonly Linha linhaQuantas, linhaCores, linhaArco, linhaFonte, linhaVel, linhaDir, linhaBrilho;
    readonly List<CorEscolha> livres = new();
    readonly List<(Linha linha, CampoNum temp, CorEscolha cor)> rotuladas = new();
    readonly Chave arco;
    readonly Escolha fonte;
    readonly Deslizante brilho;

    public static int Nivel(double brilho) => Math.Clamp((int)Math.Ceiling(brilho / 20), 1, 5);

    public EditorLuz(Func<EfeitoLuz, string, Task> gravar)
    {
        this.gravar = gravar;
        quantas = new Segmentado(new[] { ("1", "1"), ("2", "2"), ("3", "3"), ("4", "4") });
        quantas.Escolheu += v => Mudar(ef =>
        {
            int n = int.Parse(v);
            while (ef.Cores.Count < n) ef.Cores.Add(AcoesLuz.CoresIniciais[ef.Cores.Count]);
            if (ef.Cores.Count > n) ef.Cores = ef.Cores.Take(n).ToList();
        }, $"{v} {(v == "1" ? "cor" : "cores")}.");
        for (int i = 0; i < 4; i++) livres.Add(Cor(i));
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            var temp = new CampoNum("°C") { AceitaVazio = false };
            temp.Confirmou += v => { if (v is double d) Mudar(ef => ef.Temperaturas[k] = (int)Math.Round(d), "Faixa de temperatura atualizada."); };
            var cor = Cor(i);
            rotuladas.Add((new Linha("", null, K.Lin(12, temp, cor)), temp, cor));
        }
        arco = new Chave();
        arco.Mudou += on => Mudar(ef => ef.ArcoIris = on, on ? "Cores do arco-íris." : "Cores escolhidas.");
        fonte = new Escolha(K.P.Longo);
        fonte.Escolheu += v => Mudar(ef => ef.Fonte = v, "Leitura atualizada.");
        vel = new Segmentado(new[] { ("0", "Lenta"), ("1", "Média"), ("2", "Rápida") });
        vel.Escolheu += v => Mudar(ef => ef.Velocidade = int.Parse(v), "Velocidade atualizada.");
        dir = new Segmentado(new[] { ("fora", "Para fora"), ("dentro", "Para dentro") });
        dir.Escolheu += v => Mudar(ef => ef.Direcao = v, "Direção atualizada.");
        brilho = new Deslizante(1, 5, 1, v => $"{v:0} de 5", K.P.Longo);
        brilho.Mudou += v => Mudar(ef => ef.Brilho = (int)v * 20, $"Brilho em {v:0} de 5.");

        Raiz = new Pilha(0,
            linhaQuantas = new Linha("Número de cores", null, quantas),
            linhaCores = new Linha("Cores", null, K.Lin(8, livres.ToArray<UIElement>())));
        foreach (var r in rotuladas) Raiz.Children.Add(r.linha);
        foreach (var l in new[]
        {
            linhaArco = new Linha("Arco-íris", "cores definidas pelo controlador", arco), linhaFonte = new Linha("Leitura", null, fonte),
            linhaVel = new Linha("Velocidade", null, vel), linhaDir = new Linha("Direção", null, dir), linhaBrilho = new Linha("Brilho", null, brilho),
        }) Raiz.Children.Add(l);
    }

    CorEscolha Cor(int i)
    {
        var c = new CorEscolha();
        c.Escolheu += cor => Mudar(ef => { while (ef.Cores.Count <= i) ef.Cores.Add(cor); ef.Cores[i] = cor; }, "Cor atualizada.");
        return c;
    }

    void Mudar(Action<EfeitoLuz> m, string ok)
    {
        if (atual is null) return;
        var n = Json.Copia(atual);
        m(n);
        Mostrar(n);
        _ = gravar(n, ok);
    }

    public void Mostrar(EfeitoLuz? ef)
    {
        atual = ef is null ? null : Json.Copia(ef);
        Raiz.Visivel(ef is not null && ef.Tipo != "desligado");
        if (ef is null) return;
        var t = PreviaLuz.DoTipo(ef.Tipo);
        bool corEscolhida = !(t.ArcoIris && ef.ArcoIris);

        linhaQuantas.Visivel(t.Cores == -1); linhaCores.Visivel(t.Cores == -1);
        linhaQuantas.Ligada = corEscolhida; linhaCores.Ligada = corEscolhida;
        quantas.Selecionar(Math.Clamp(ef.Cores.Count, 1, 4).ToString());
        for (int i = 0; i < livres.Count; i++)
        {
            livres[i].Visivel(i < Math.Max(1, ef.Cores.Count));
            livres[i].Definir(ef.Cores.ElementAtOrDefault(i) ?? AcoesLuz.CoresIniciais[i]);
        }

        bool temperatura = ef.Tipo == "temperatura";
        for (int i = 0; i < rotuladas.Count; i++)
        {
            var (linha, temp, cor) = rotuladas[i];
            linha.Visivel(i < t.Cores);
            linha.Ligada = corEscolhida;
            if (i >= t.Cores) continue;
            linha.Nome = t.Rotulos[i];
            temp.Visivel(temperatura);
            temp.Definir(temperatura ? ef.Temperaturas.ElementAtOrDefault(i) : null);
            cor.Definir(ef.Cores.ElementAtOrDefault(i) ?? ef.Cores.LastOrDefault() ?? "#FFFFFF");
        }

        linhaArco.Visivel(t.ArcoIris);
        arco.Ligada = ef.ArcoIris;
        linhaFonte.Visivel(t.Fonte);
        if (t.Fonte)
        {
            fonte.Opcoes(ef.Tipo == "carga"
                ? new[] { ("cpu", "Uso do processador"), ("gpu", "Uso da placa de vídeo") }
                : new[] { ("cpu", "Processador"), ("gpu", "Placa de vídeo"), ("maior", "A maior das duas") });
            fonte.Selecionar(ef.Fonte);
        }
        linhaVel.Visivel(t.Velocidade);
        vel.Selecionar(ef.Velocidade.ToString());
        linhaDir.Visivel(t.Direcao);
        dir.Selecionar(ef.Direcao);
        brilho.Valor = Nivel(ef.Brilho);
    }
}
