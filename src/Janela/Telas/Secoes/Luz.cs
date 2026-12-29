using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using SetupHub.Janela.Kit;
using SetupHub.Nucleo;

namespace SetupHub.Janela.Telas.Secoes;

sealed class Luz : Tela
{
    readonly HashSet<string> sel = new();
    readonly List<(string id, Caixa caixa, FitaLed fita, TextBlock plano)> saidas = new();
    readonly List<(string nome, Botao b, FitaLed amostra)> planos = new();
    Pilha listaSaidas = null!;
    Lado gradePlanos = null!;
    Botao novo = null!, acaoPlano = null!;
    Cartao cartaoEfeito = null!;
    FitaLed previa = null!;
    Escolha tipo = null!;
    Linha linhaTipo = null!, linhaSinc = null!, linhaPrograma = null!, linhaNoite = null!;
    EditorLuz editor = null!;
    TextBlock nota = null!;
    Chave sinc = null!, apagar = null!, noite = null!;
    DispatcherTimer animacao = null!;
    double t;

    protected override FrameworkElement Montar()
    {
        novo = Botao.Contorno("Novo efeito", Novo);
        novo.HorizontalAlignment = HorizontalAlignment.Stretch;
        novo.VerticalAlignment = VerticalAlignment.Stretch;
        novo.Height = double.NaN; novo.MinHeight = P.E(56);
        gradePlanos = new Lado(8, 2) { Margin = new Thickness(-8, 0, -8, 4) };
        animacao = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        animacao.Tick += (_, _) => { t += 0.1; Animar(); };
        return new Pilha(Paleta.Vao, new Lado(Paleta.Vao, new Cartao("Efeitos", null, Pilha.Cresce(gradePlanos)), new Pilha(Paleta.Vao, Pilha.Cresce(MontarEfeito()), MontarSaidas())));
    }

    Cartao MontarEfeito()
    {
        acaoPlano = Botao.Contorno("Restaurar padrão", () => _ = AcaoPlano());
        previa = new FitaLed(28) { Margin = new Thickness(0, 0, 0, 10) };
        tipo = new Escolha(P.Longo, PreviaLuz.Tipos.Select(x => (x.Id, x.Nome)));
        tipo.Escolheu += v => _ = AplicarTipo(v);
        editor = new EditorLuz(Gravar);
        nota = K.Nota("Requer o SetupHub em execução.");
        return cartaoEfeito = new Cartao("", acaoPlano, previa, linhaTipo = new Linha("Tipo", null, tipo), editor.Raiz, nota);
    }

    Cartao MontarSaidas()
    {
        sinc = new Chave();
        sinc.Mudou += on => _ = Definir("luz.sincronizar", on);
        apagar = new Chave();
        apagar.Mudou += on => _ = Definir("luz.apagarComTela", on);
        noite = new Chave();
        noite.Mudou += on => _ = Definir("luz.noiteQuente", on);
        listaSaidas = new Pilha(0);
        linhaPrograma = new Linha("", "serviços de luz parados pelo SetupHub", K.T("pode ser removido", 15, P.Morno));
        linhaPrograma.Visivel(false);
        return new Cartao("Saídas", null, linhaSinc = new Linha("Mesmo efeito em todas", null, sinc), listaSaidas, linhaPrograma,
            new Linha("Apagar com a tela desligada", null, apagar), linhaNoite = new Linha("Luz mais quente à noite", null, noite));
    }

    void MontarListaSaidas(Config c)
    {
        if (saidas.Select(s => s.id).SequenceEqual(c.Luz.Saidas.Select(s => s.Id))) return;
        saidas.Clear(); listaSaidas.Children.Clear(); sel.Clear();
        foreach (var s in c.Luz.Saidas)
        {
            var id = s.Id;
            sel.Add(id);
            var caixa = new Caixa(true);
            var fita = new FitaLed();
            var plano = K.T("", 13, P.Secundario);
            var nome = K.Col(0, K.T(s.Nome), K.T(AcoesLuz.Tipo(id), 13, P.Apagado));
            var b = new Botao { MinHeight = P.E(46), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(-8, 0, -8, 0), Child = K.Grade("auto 1.4* * 90", 12, caixa, nome, fita, plano) };
            b.Clique += () => { if (!sel.Remove(id)) sel.Add(id); Pintar(); };
            saidas.Add((id, caixa, fita, plano));
            listaSaidas.Children.Add(b);
        }
    }

    void MontarPlanos(Config c)
    {
        var nomes = c.Luz.Planos.Select(p => p.Nome).ToList();
        if (planos.Count > 0 && planos.Select(p => p.nome).SequenceEqual(nomes)) return;
        planos.Clear(); gradePlanos.Children.Clear();
        foreach (var nome in nomes)
        {
            var amostra = new FitaLed();
            var textos = K.Col(8, K.T(nome), amostra);
            textos.VerticalAlignment = VerticalAlignment.Center;
            var b = new Botao { MinHeight = P.E(56), Padding = new Thickness(12, 6, 12, 6), Child = textos };
            b.Clique += () => _ = AcoesLuz.Plano(Alvo(), nome);
            planos.Add((nome, b, amostra));
            gradePlanos.Children.Add(b);
        }
        gradePlanos.Children.Add(novo);
    }

    void Novo()
    {
        var nome = new CampoTexto(P.Longo, "Nome do efeito");
        Botao criar = null!;
        System.Windows.Controls.Primitives.Popup painel = null!;
        void Criar()
        {
            if (nome.Texto.Length == 0) return;
            painel.IsOpen = false;
            _ = AcoesLuz.SalvarPlano(nome.Texto);
        }
        criar = Botao.Cheio("Criar", Criar);
        criar.IsEnabled = false;
        nome.Editou += s => criar.IsEnabled = s.Length > 0;
        nome.Confirmou += _ => Criar();
        painel = K.Suspenso(novo, K.Col(8, K.T("Cópia do efeito em uso", 13, P.Secundario), K.Lin(8, nome, criar)), new Thickness(12));
        painel.IsOpen = true;
        nome.Focar();
    }

    List<string> Alvo()
    {
        var todas = Cfg?.Luz.Saidas.Select(s => s.Id).ToList() ?? new();
        return Cfg?.Luz.Sincronizar == true || sel.Count == 0 ? todas : todas.Where(sel.Contains).ToList();
    }

    async Task AplicarTipo(string id)
    {
        if (Cfg is not { } c || Alvo() is not { Count: > 0 } alvo) return;
        await AcoesLuz.Gravar(c, alvo, AcoesLuz.NovoEfeito(id, AcoesLuz.EfeitoDa(c, alvo[0])), $"{PreviaLuz.DoTipo(id).Nome}.");
    }

    Task AcaoPlano()
    {
        if (Cfg is not { } c || AcoesLuz.PlanoDasSaidas(c, Alvo()) is not { } nome) return Task.CompletedTask;
        return c.Luz.Planos.Any(p => p.Nome == nome && p.Pronto) ? AcoesLuz.RestaurarPlano(nome) : AcoesLuz.ExcluirPlano(nome);
    }

    Task Gravar(EfeitoLuz ef, string ok) => Cfg is { } c ? AcoesLuz.Gravar(c, Alvo(), ef, ok) : Task.CompletedTask;

    void Pintar()
    {
        if (Cfg is not { } c) return;
        bool juntas = c.Luz.Sincronizar;
        sinc.Ligada = juntas;
        linhaSinc.Sub = $"{c.Luz.Saidas.Count} saídas da placa-mãe";
        linhaSinc.Visivel(c.Luz.Saidas.Count > 1);
        listaSaidas.Visivel(!juntas && c.Luz.Saidas.Count > 1);
        foreach (var s in saidas) { s.caixa.Marcada = sel.Contains(s.id); s.plano.Text = AcoesLuz.PlanoDa(c, s.id); }

        var alvo = Alvo();
        var emUso = c.Luz.Ligada && alvo.Count > 0 ? AcoesLuz.PlanoDasSaidas(c, alvo) : null;
        foreach (var p in planos) p.b.Fundo = p.nome == emUso ? P.Sup2 : Brushes.Transparent;
        var plano = c.Luz.Planos.FirstOrDefault(p => p.Nome == emUso);
        var ef = alvo.Count > 0 ? AcoesLuz.EfeitoDa(c, alvo[0]) : null;
        cartaoEfeito.Titulo = alvo.Count > 0 ? AcoesLuz.PlanoDa(c, alvo[0]) : c.Luz.Plano;
        acaoPlano.Visivel(plano is not null);
        if (plano is not null)
        {
            acaoPlano.Texto = plano.Pronto ? "Restaurar padrão" : "Excluir";
            acaoPlano.IsEnabled = !plano.Pronto || AcoesLuz.PlanoAlterado(c, plano.Nome);
        }
        linhaTipo.Visivel(plano is not { Pronto: true });
        linhaTipo.Sub = ef is null ? null : PreviaLuz.DoTipo(ef.Tipo).Descricao.TrimEnd('.').ToLower(K.Br);
        tipo.Selecionar(ef?.Tipo);
        nota.Visivel(ef is not null && CoresLuz.DependemDoSetupHub.Contains(ef.Tipo));
        editor.Mostrar(ef);
        apagar.Ligada = c.Luz.ApagarComTela;
        noite.Ligada = c.Luz.NoiteQuente;
        linhaNoite.Sub = $"das {Hora(c.Luz.NoiteInicio)} às {Hora(c.Luz.NoiteFim)}";
        Animar();
    }

    static string Hora(string h) => h.Split(':') is [var hora, var min] && int.TryParse(hora, out int n) ? min == "00" ? $"{n}h" : $"{n}h{min}" : h;

    static double Opacidade(EfeitoLuz ef) => ef.Tipo == "desligado" ? 1 : 0.25 + EditorLuz.Nivel(ef.Brilho) / 5.0 * 0.75;

    void Animar()
    {
        if (Cfg is not { } c) return;
        void Fita(FitaLed fita, EfeitoLuz ef, int leds) => fita.Mostrar(PreviaLuz.Cores(ef, leds, t, Est), Opacidade(ef));
        if (!c.Luz.Sincronizar) foreach (var s in saidas) Fita(s.fita, AcoesLuz.EfeitoDa(c, s.id), AcoesLuz.UmaCor(s.id) ? 1 : 12);
        if (Alvo() is { Count: > 0 } alvo)
        {
            var id = alvo.FirstOrDefault(x => !AcoesLuz.UmaCor(x)) ?? alvo[0];
            Fita(previa, AcoesLuz.EfeitoDa(c, id), AcoesLuz.UmaCor(id) ? 1 : 28);
        }
        foreach (var p in planos) if (PreviaLuz.DoPlano(c, p.nome) is { } ef) Fita(p.amostra, ef, 16);
    }

    static bool Instalado(string programa)
    {
        foreach (var raiz in new[] { Registry.LocalMachine, Registry.CurrentUser })
            foreach (var caminho in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            {
                try
                {
                    using var k = raiz.OpenSubKey(caminho);
                    if (k is null) continue;
                    foreach (var n in k.GetSubKeyNames())
                    {
                        using var s = k.OpenSubKey(n);
                        if (s?.GetValue("DisplayName") is string d && d.StartsWith(programa, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
                catch { }
            }
        return false;
    }

    async Task PintarPrograma()
    {
        if (Fx?.ProgramaDeLuz is not { Length: > 0 } nome) { linhaPrograma.Visivel(false); return; }
        bool instalado = await Task.Run(() => Instalado(nome));
        linhaPrograma.Nome = nome;
        linhaPrograma.Visivel(instalado);
    }

    public override void NovaConfig(Config c)
    {
        MontarListaSaidas(c);
        MontarPlanos(c);
        Pintar();
    }

    public override void Mostrada() { base.Mostrada(); animacao.Start(); _ = PintarPrograma(); }
    public override void Escondida() => animacao.Stop();
}
