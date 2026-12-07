using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Page Commandes : quatre volets sur <see cref="IHostControls"/>. Affiche états et résultats tels quels, sans règle.</summary>
public sealed class ControlsPage : UserControl
{
    private readonly IHostControls _controls;
    private readonly IOptionCatalog _catalog;
    private readonly CapturePanel _capture;
    private readonly TextBlock _status = new() { Foreground = Brushes.OrangeRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 4) };
    private readonly TabControl _tabs;
    private readonly ControlsAssignments _assign;
    private readonly ControlsDevices _devices;
    private readonly ControlsProfiles _profiles;
    private readonly ControlsPreview _preview;
    private string _result = "";
    private long _revision = -1;

    public ControlsPage(IHostControls controls, IOptionCatalog catalog)
    {
        _controls = controls;
        _catalog = catalog;
        _capture = new CapturePanel(controls, Report);
        _assign = new ControlsAssignments(controls, catalog, Report);
        _devices = new ControlsDevices(controls, Report);
        _profiles = new ControlsProfiles(controls, Report);
        _preview = new ControlsPreview(controls);
        _tabs = new TabControl
        {
            ItemsSource = new TabItem[]
            {
                new() { Header = "Affectations", Content = _assign },
                new() { Header = "Périphériques", Content = _devices },
                new() { Header = "Profils", Content = _profiles },
                new() { Header = "Aperçu", Content = _preview },
            },
        };
        DockPanel root = new();
        DockPanel.SetDock(_capture, Dock.Top);
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_capture);
        root.Children.Add(_status);
        root.Children.Add(_tabs);
        Content = root;
    }

    /// <summary>À appeler à chaque image.</summary>
    public void Tick()
    {
        _tabs.IsEnabled = !_catalog.IsReadOnly;
        _capture.Tick();
        if (_controls.Revision != _revision)
        {
            _revision = _controls.Revision;
            RefreshStatus();
        }
        switch (_tabs.SelectedIndex)
        {
            case 0: _assign.Tick(); break;
            case 1: _devices.Tick(); break;
            case 2: _profiles.Tick(); break;
            default: _preview.Tick(); break;
        }
    }

    private void Report(HostControlsResult result)
    {
        _result = result switch
        {
            HostControlsResult.ReadOnly => "Partie en cours : commandes en lecture seule.",
            HostControlsResult.Conflict => "Conflit avec une autre commande.",
            _ => "",
        };
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        string messages = string.Join(Environment.NewLine, _controls.Messages);
        _status.Text = _result.Length == 0 ? messages : messages.Length == 0 ? _result : _result + Environment.NewLine + messages;
    }
}
