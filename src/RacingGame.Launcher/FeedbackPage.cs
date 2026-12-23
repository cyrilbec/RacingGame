using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Page Retour de force : groupes <c>ffb</c> et <c>outputs</c> (sorties de ressenti : télémétrie sortante, canal tactile) par le lecteur générique, état du volant, sortie et actionneur, test d'effet. Aucune règle.</summary>
public sealed class FeedbackPage : UserControl
{
    private readonly IHostControls _controls;
    private readonly IOptionCatalog _catalog;
    private readonly OptionReader _reader;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 8) };
    private readonly TextBlock _result = new() { Foreground = Brushes.OrangeRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 0) };
    private readonly ComboBox _output = new() { Width = 420 };
    private readonly Button _start;
    private readonly Button _stop;
    private readonly StackPanel _top;
    private IReadOnlyList<HostFfbOutput> _outputs = [];
    private long _revision = -1;
    private bool _updating;

    public FeedbackPage(IHostControls controls, IOptionCatalog catalog)
    {
        _controls = controls;
        _catalog = catalog;
        _reader = new OptionReader(catalog, ["ffb", "outputs"]);
        _start = ControlsUi.Btn("Lancer un essai bref", Start);
        _stop = ControlsUi.Btn("Arrêter", Stop);
        _output.SelectionChanged += (_, _) => SelectOutput();
        _top = new StackPanel
        {
            Children =
            {
                _status,
                ControlsUi.Row(ControlsUi.Label("Sortie et actionneur", 240), _output),
                ControlsUi.Row(_start, _stop),
                _result,
                new TextBlock
                {
                    Text = "Tenez le volant avant l'essai. La plage de rotation et les paramètres internes d'une base MOZA se règlent dans MOZA Pit House.",
                    Opacity = 0.6, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 4),
                },
            },
        };
        DockPanel root = new();
        DockPanel.SetDock(_top, Dock.Top);
        root.Children.Add(_top);
        root.Children.Add(_reader);
        Content = root;
    }

    /// <summary>Faux hors <c>Ready</c> : état du volant, sortie et test d'effet inactifs (le jeu tient le volant).</summary>
    public bool DevicesActive { get; set; } = true;

    /// <summary>À appeler à chaque image tant que la page est affichée.</summary>
    public void Tick()
    {
        bool locked = _catalog.IsReadOnly;
        _top.IsEnabled = !locked && DevicesActive;
        _reader.Tick();
        if (_controls.Revision != _revision)
        {
            _revision = _controls.Revision;
            RefreshOutputs();
        }
        string status = _controls.FeedbackStatus;
        if (_status.Text != status) _status.Text = status;
        bool running = _controls.IsFeedbackTestRunning;
        _start.IsEnabled = !running;
        _stop.IsEnabled = running;
    }

    /// <summary>À appeler en quittant la page : arrête le test d'effet.</summary>
    public void Leave() => _controls.StopFeedbackTest();

    private void RefreshOutputs()
    {
        _outputs = _controls.FeedbackOutputs;
        _updating = true;
        try
        {
            _output.ItemsSource = _outputs.Select(o => o.Label).ToArray();
            _output.SelectedIndex = -1;
            for (int i = 0; i < _outputs.Count; i++)
                if (_outputs[i].Selected) { _output.SelectedIndex = i; break; }
        }
        finally { _updating = false; }
    }

    private void SelectOutput()
    {
        int i = _output.SelectedIndex;
        if (_updating || i < 0 || i >= _outputs.Count || _outputs[i].Selected) return;
        _result.Text = _controls.SelectFeedbackOutput(_outputs[i].DeviceId, _outputs[i].ActuatorCode) switch
        {
            HostControlsResult.ReadOnly => "Partie en cours : retour de force en lecture seule.",
            _ => "",
        };
    }

    private void Start()
    {
        _result.Text = _controls.StartFeedbackTest() ? "" : _controls.FeedbackStatus;
    }

    private void Stop()
    {
        _controls.StopFeedbackTest();
        _result.Text = "";
    }
}
