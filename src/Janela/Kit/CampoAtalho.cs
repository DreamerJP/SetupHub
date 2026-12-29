using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SetupHub.Janela.Kit;

sealed class CampoAtalho : Botao
{
    readonly TextBlock texto;
    string? atual;
    bool gravando;
    public bool AceitaVazio;
    public event Action<string?>? Gravou;

    public CampoAtalho()
    {
        Height = K.P.E(34); Width = K.P.Medio; HorizontalAlignment = HorizontalAlignment.Right; VerticalAlignment = VerticalAlignment.Center;
        BorderThickness = new Thickness(1); BorderBrush = K.P.Borda; Fundo = K.P.Poco;
        texto = K.T("");
        texto.HorizontalAlignment = HorizontalAlignment.Center;
        Child = texto;
        Clique += () => { gravando = true; Escrever("pressionar o atalho", false); Focus(); };
        PreviewKeyDown += Tecla;
        LostKeyboardFocus += (_, _) => { if (gravando) { gravando = false; Mostrar(); } };
    }

    public void Definir(string? a)
    {
        atual = a;
        if (!gravando) Mostrar();
    }

    void Escrever(string t, bool valor) { texto.Text = t; texto.Foreground = valor ? K.P.Texto : K.P.Apagado; }

    void Mostrar()
    {
        bool tem = !string.IsNullOrEmpty(atual);
        Escrever(tem ? atual!.Replace("+", " ") : "sem atalho", tem);
        ToolTip = AceitaVazio && tem ? "Clique e pressione o novo atalho. Esc cancela, Delete remove." : "Clique e pressione o novo atalho. Esc cancela.";
    }

    void Tecla(object sender, KeyEventArgs e)
    {
        if (!gravando) return;
        e.Handled = true;
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (k == Key.Escape) { gravando = false; Mostrar(); return; }
        if (k is Key.Delete or Key.Back && AceitaVazio) { Gravar(null); return; }
        if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        var m = Keyboard.Modifiers;
        if (m == ModifierKeys.None) { Escrever("requer Ctrl, Alt ou Shift", false); return; }
        var partes = new List<string>();
        if (m.HasFlag(ModifierKeys.Control)) partes.Add("Ctrl");
        if (m.HasFlag(ModifierKeys.Alt)) partes.Add("Alt");
        if (m.HasFlag(ModifierKeys.Shift)) partes.Add("Shift");
        partes.Add(k is >= Key.D0 and <= Key.D9 ? ((int)(k - Key.D0)).ToString() : k is >= Key.NumPad0 and <= Key.NumPad9 ? ((int)(k - Key.NumPad0)).ToString() : k.ToString());
        var novo = string.Join("+", partes);
        if (!Nucleo.Validacao.AtalhoValido(novo)) { Escrever("requer letra, número ou F1 a F12", false); return; }
        Gravar(novo);
    }

    void Gravar(string? novo)
    {
        gravando = false;
        atual = novo;
        Mostrar();
        Gravou?.Invoke(novo);
    }
}
