using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>
/// Page « Réglages » : réglage mécanique de la voiture par circuit (groupe <c>setup</c> du catalogue). Aucune règle : les réglages
/// proposés, leurs bornes, pas et écarts à l'origine viennent du catalogue ; la page ajoute la ligne d'état (quand le réglage s'applique).
/// </summary>
public sealed class SetupPage : UserControl
{
    private readonly IOptionCatalog _catalog;
    private readonly OptionReader _reader;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 12, 12, 0), Opacity = 0.85 };
    private long _revision = -1;

    public SetupPage(IOptionCatalog catalog)
    {
        _catalog = catalog;
        _reader = new OptionReader(catalog, ["setup"]);
        DockPanel page = new();
        DockPanel.SetDock(_status, Dock.Top);
        page.Children.Add(_status);
        page.Children.Add(_reader);
        Content = page;
        Refresh();
    }

    /// <summary>À appeler à chaque image : relit l'état si le catalogue a changé.</summary>
    public void Tick()
    {
        _reader.Tick();
        if (_catalog.Revision != _revision) Refresh();
    }

    private void Refresh()
    {
        _revision = _catalog.Revision;
        _status.Text = _catalog.GetState("setup.status").Value.Choice ?? "";
    }
}
