using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RacingGame.Host;

namespace RacingGame.Launcher;

public sealed partial class MainWindow : Window
{
    private readonly LauncherModel _model = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private OptionReader? _gamePage;
    private OptionReader? _graphicsPage;
    private OptionReader? _hudPage;
    private SetupPage? _setupPage;
    private ControlsPage? _controlsPage;
    private FeedbackPage? _feedbackPage;
    private IOptionCatalog? _bound;
    private int _boundCount = -1;
    private bool _inGame;
    private WindowState _stateBeforeGame;
    private int _shown;
    private double _last;

    public MainWindow()
    {
        InitializeComponent();
        EngineBox.ItemsSource = new[] { "Godot", "Unreal" };
        EngineBox.SelectedIndex = 0;
        EngineBox.SelectionChanged += OnEngineChanged;
        PageList.ItemsSource = new[] { "Partie", "Commandes", "Retour de force", "Graphismes", "HUD", "Réglages" };
        PageList.SelectedIndex = 0;
        PageList.SelectionChanged += (_, _) => ShowPage();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        Activated += (_, _) => _model.SetFocused(true);
        Deactivated += (_, _) => _model.SetFocused(false);
        Opened += OnOpened;
        Closing += (_, _) => { _timer.Stop(); _model.Dispose(); };
        LaunchButton.Click += (_, _) => Launch();
        ResumeButton.Click += (_, _) => _model.Session?.Resume();
        RestartButton.Click += (_, _) => _model.Session?.Restart();
        NewSessionButton.Click += (_, _) => { if (_model.Session is { } s) { s.WindowHandle = TryGetPlatformHandle()?.Handle ?? 0; s.NewSession(); } };
        QuitButton.Click += (_, _) => _model.Session?.Quit();
        BrowseButton.Click += OnBrowse;
        ExecutableBox.TextChanged += (_, _) => _model.SetExecutablePath(ExecutableBox.Text ?? "");
        ReplayBrowseButton.Click += OnBrowseReplay;
        ReplayClearButton.Click += (_, _) => ReplayBox.Text = "";
        ReplayBox.TextChanged += (_, _) => { if (_model.Session is { } s) s.ReplayPath = string.IsNullOrWhiteSpace(ReplayBox.Text) ? null : ReplayBox.Text.Trim(); };
        _timer.Tick += OnTick;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _model.Open(TryGetPlatformHandle()?.Handle ?? 0);
        EngineBox.SelectedIndex = _model.Engine == HostEngine.Unreal ? 1 : 0;
        ExecutableBox.Text = _model.ExecutablePath;
        ReplayBox.Text = _model.Session?.ReplayPath ?? "";
        BuildPages();
        _last = _clock.Elapsed.TotalSeconds;
        _timer.Start();
    }

    private void OnEngineChanged(object? sender, SelectionChangedEventArgs e)
    {
        HostEngine engine = EngineBox.SelectedIndex == 1 ? HostEngine.Unreal : HostEngine.Godot;
        if (engine == _model.Engine || _model.Data is null) return;
        if (_model.Session is { State: not EngineSessionState.Ready })
        {
            EngineBox.SelectedIndex = _model.Engine == HostEngine.Unreal ? 1 : 0;
            return;
        }
        _model.OpenEngine(engine);
        ExecutableBox.Text = _model.ExecutablePath;
        ReplayBox.Text = _model.Session?.ReplayPath ?? "";
        BuildPages();
    }

    private void Launch()
    {
        if (_model.Session is not { } session) return;
        session.WindowHandle = TryGetPlatformHandle()?.Handle ?? 0;
        session.Launch();
    }

    private void BuildPages()
    {
        ILauncherUserData? data = _model.Data;
        _controlsPage = data is null ? null : new ControlsPage(data.Controls, data.Options);
        BindOptions();
    }

    /// <summary>Pages Partie et Retour de force liées au catalogue de la session ; reprises quand il change (état, lien, descripteurs reçus).</summary>
    private void BindOptions()
    {
        ILauncherUserData? data = _model.Data;
        IOptionCatalog? catalog = _model.Session?.Options ?? data?.Options;
        _bound = catalog;
        _boundCount = catalog?.Descriptors.Count ?? -1;
        _feedbackPage?.Leave();
        _gamePage = catalog is null ? null : new OptionReader(catalog, ["session", "weather", "time", "wildlife", "car", "view", "simulation"]);
        string filter = _graphicsPage?.Filter ?? "";
        _graphicsPage = catalog is null ? null : new OptionReader(catalog, ["render", "render-image", "render-light", "render-world", "render-mirrors"], searchable: true) { Filter = filter };
        _hudPage = catalog is null ? null : new OptionReader(catalog, ["hud"]);
        _setupPage = catalog is null ? null : new SetupPage(catalog);
        _feedbackPage = data is null || catalog is null ? null : new FeedbackPage(data.Controls, catalog);
        ShowPage();
    }

    private void ShowPage()
    {
        int index = PageList.SelectedIndex;
        if (_shown == 2 && index != 2) _feedbackPage?.Leave();
        _shown = index;
        ILauncherSession? session = _model.Session;
        bool paused = session?.State == EngineSessionState.Paused;
        if (paused) index = session!.PausedPage == "ffb" ? 2 : 0;
        Control? page = index switch { 1 => _controlsPage, 2 => _feedbackPage, 3 => _graphicsPage, 4 => _hudPage, 5 => _setupPage, _ => _gamePage };
        LaunchBar.IsVisible = index is 0 or 5 && !paused;
        PageHost.Content = page ?? new TextBlock { Text = _model.OpenError ?? "", Margin = new Avalonia.Thickness(12) };
    }

    private void OnTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        _model.Update(now - _last);
        _last = now;
        ILauncherSession? session = _model.Session;
        EngineSessionState state = session?.State ?? EngineSessionState.Ready;
        bool ready = state == EngineSessionState.Ready;
        bool paused = state == EngineSessionState.Paused;
        bool running = !ready;
        if (session is not null && (!ReferenceEquals(session.Options, _bound) || session.Options.Descriptors.Count != _boundCount)) BindOptions();
        if (running != _inGame) SetInGame(running);
        if (paused != PauseBar.IsVisible) { PauseBar.IsVisible = paused; PageList.IsVisible = !paused; ExecutableRow.IsVisible = !paused; ReplayRow.IsVisible = !paused; ShowPage(); }
        else if (paused && _shown != (session!.PausedPage == "ffb" ? 2 : 0)) ShowPage();
        if (_controlsPage is not null) _controlsPage.IsEnabled = ready;
        if (_feedbackPage is not null) _feedbackPage.DevicesActive = ready;
        _gamePage?.Tick();
        _graphicsPage?.Tick();
        _hudPage?.Tick();
        if (!paused && PageList.SelectedIndex == 5) _setupPage?.Tick();
        int page = paused ? _shown : PageList.SelectedIndex;
        if (page == 1) _controlsPage?.Tick();
        if (page == 2) _feedbackPage?.Tick();
        StateText.Text = session is null ? "" : paused ? "Pause" : running ? "Partie en cours" : "Prêt";
        LaunchButton.IsEnabled = session?.CanLaunch == true;
        ErrorText.Text = session?.Error ?? _model.OpenError ?? "";
        ExecutableBox.IsEnabled = session is not null && !running;
        BrowseButton.IsEnabled = ExecutableBox.IsEnabled;
        ReplayBox.IsEnabled = ExecutableBox.IsEnabled;
        ReplayBrowseButton.IsEnabled = ExecutableBox.IsEnabled;
        ReplayClearButton.IsEnabled = ExecutableBox.IsEnabled;
        EngineBox.IsEnabled = !running;
    }

    /// <summary>Plein écran dès que la partie tourne, laissé derrière le jeu (jamais réduit, jamais au premier plan de force) ; rendu à la fin.</summary>
    private void SetInGame(bool inGame)
    {
        _inGame = inGame;
        if (inGame)
        {
            _stateBeforeGame = WindowState;
            WindowState = WindowState.FullScreen;
        }
        else WindowState = _stateBeforeGame;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (LauncherKeys.TryGet(e.PhysicalKey, out int code)) _model.KeyDown(code);
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (LauncherKeys.TryGet(e.PhysicalKey, out int code)) _model.KeyUp(code);
    }

    private async void OnBrowse(object? sender, RoutedEventArgs e)
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Exécutable du moteur" });
        if (files.Count > 0) ExecutableBox.Text = files[0].Path.LocalPath;
    }

    private async void OnBrowseReplay(object? sender, RoutedEventArgs e)
    {
        var filter = new FilePickerFileType("Rejeu RacingGame") { Patterns = ["*.rgreplay"] };
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Rejeu", FileTypeFilter = [filter] });
        if (files.Count > 0) ReplayBox.Text = files[0].Path.LocalPath;
    }
}
