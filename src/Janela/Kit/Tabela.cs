using System.Windows;
using System.Windows.Controls;

namespace SetupHub.Janela.Kit;

// Só as linhas à vista existem na tela: a lista pode ter milhares.
sealed class Tabela : ItemsControl
{
    public sealed record Celulas(string Nome, string Antes, string Agora, bool Destaque);

    sealed class LinhaTabela : ContentControl
    {
        readonly TextBlock nome = K.T(""), antes = K.T("", 15, K.P.Apagado), agora = K.T("");

        public LinhaTabela()
        {
            Focusable = false;
            Content = new Border { Height = K.P.E(34), BorderBrush = K.P.Linha, BorderThickness = new Thickness(0, 1, 0, 0), Child = Colunas(nome, antes, agora) };
        }

        public void Mostrar(Celulas c)
        {
            nome.Text = c.Nome; antes.Text = c.Antes; agora.Text = c.Agora;
            agora.Foreground = c.Destaque ? K.P.Texto : K.P.Apagado;
            ToolTip = c.Nome;
        }
    }

    public static Grid Colunas(UIElement a, UIElement b, UIElement c)
    {
        var g = K.Grade("2.6* * *", 12, a, b, c);
        g.Margin = new Thickness(0, 0, 14, 0);
        return g;
    }

    public Tabela()
    {
        Focusable = false;
        var rolagem = new FrameworkElementFactory(typeof(ScrollViewer));
        rolagem.SetValue(ScrollViewer.CanContentScrollProperty, true);
        rolagem.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        rolagem.SetValue(FocusableProperty, false);
        rolagem.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        Template = new ControlTemplate(typeof(Tabela)) { VisualTree = rolagem };
        ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
        VirtualizingPanel.SetIsVirtualizing(this, true);
        VirtualizingPanel.SetVirtualizationMode(this, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(this, ScrollUnit.Pixel);
    }

    protected override bool IsItemItsOwnContainerOverride(object item) => false;
    protected override DependencyObject GetContainerForItemOverride() => new LinhaTabela();
    protected override void PrepareContainerForItemOverride(DependencyObject e, object item) => ((LinhaTabela)e).Mostrar((Celulas)item);
    protected override void ClearContainerForItemOverride(DependencyObject e, object item) { }
}
