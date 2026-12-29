using System.Windows;
using System.Windows.Controls;

namespace SetupHub.Janela.Kit;

sealed class Cartao : Border
{
    public readonly Pilha Corpo;
    readonly TextBlock? titulo;

    public Cartao(string? titulo, UIElement? direita, params UIElement?[] filhos) : this(titulo is null ? null : K.Titulo(titulo), direita, filhos) { }

    public Cartao(UIElement? cabeca, UIElement? direita, params UIElement?[] filhos)
    {
        Corpo = new Pilha(0);
        this.titulo = cabeca as TextBlock;
        if (cabeca is not null || direita is not null)
        {
            Corpo.Children.Add(new Border { Height = K.P.E(48), Child = direita is null ? cabeca : K.Grade("* auto", 12, cabeca, direita) });
        }
        foreach (var f in filhos) if (f is not null) Corpo.Children.Add(f);
        Background = K.P.Sup; CornerRadius = new CornerRadius(Paleta.RaioCartao); Padding = new Thickness(16, 0, 16, 8);
        if (K.P.Claro) { BorderBrush = K.P.Linha; BorderThickness = new Thickness(1); }
        Child = Corpo;
    }

    public string Titulo { set { if (titulo is not null) titulo.Text = value; } }

    public Cartao Com(params UIElement[] filhos) { foreach (var f in filhos) Corpo.Children.Add(f); return this; }
}

sealed class Linha : Border
{
    readonly TextBlock nome;
    readonly StackPanel textos;
    TextBlock? sub;

    public Linha(string nome, string? sub, UIElement? controle, double altura = 46, bool traco = true)
    {
        this.nome = Inteiro(K.T(nome));
        textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { this.nome } };
        if (controle is FrameworkElement { VerticalAlignment: VerticalAlignment.Stretch } c) c.VerticalAlignment = VerticalAlignment.Center;
        Child = K.Grade("* auto", 16, textos, controle);
        MinHeight = K.P.E(altura);
        Padding = new Thickness(0, 4, 0, 4);
        if (traco) { BorderBrush = K.P.Linha; BorderThickness = new Thickness(0, 1, 0, 0); }
        Sub = sub;
    }

    static TextBlock Inteiro(TextBlock t) { t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; return t; }

    public string Nome { get => nome.Text; set => nome.Text = value; }

    public string? Sub
    {
        set
        {
            if (string.IsNullOrEmpty(value)) { sub?.Visivel(false); return; }
            if (sub is null) textos.Children.Add(sub = Inteiro(K.T("", 13, K.P.Apagado)));
            sub.Text = value;
            sub.Visivel(true);
        }
    }

    public bool Ligada { set { IsEnabled = value; textos.Opacity = value ? 1 : 0.5; } }
}
