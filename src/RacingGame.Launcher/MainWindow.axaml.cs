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
    private ControlsPage? _controlsPage;
    private FeedbackPage? _feedbackPage;
    private int _shown;
    private double _last;

    public MainWindow()
    {
        InitializeComponent();
        EngineBox.ItemsSource = new[] { "Godot" };
        EngineBox.SelectedIndex = 0;
        PageList.ItemsSource = new[] { "Partie", "Commandes", "Retour de force" };
        PageList.SelectedIndex = 0;
        PageList.SelectionChanged += (_, _) => ShowPage();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        Activated += (_, _) => _model.SetFocused(true);
        Deactivated += (_, _) => _model.SetFocused(false);
        Opened += OnOpened;
        Closing += (_, _) => { _timer.Stop(); _model.Dispose(); };
        LaunchButton.Click += (_, _) => _model.Session?.Launch();
        BrowseButton.Click += OnBrowse;
        ExecutableBox.TextChanged += (_, _) => _model.SetExecutablePath(ExecutableBox.Text ?? "");
        _timer.Tick += OnTick;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _model.Open(TryGetPlatformHandle()?.Handle ?? 0);
        ExecutableBox.Text = _model.ExecutablePath;
        BuildPages();
        _last = _clock.Elapsed.TotalSeconds;
        _timer.Start();
    }

    private void BuildPages()
    {
        HostUserData? data = _model.Data;
        _gamePage = data is null
            ? null
            : new OptionReader(data.Options, ["session", "weather", "car", "view", "render", "simulation"]);
        _controlsPage = data is null ? null : new ControlsPage(data.Controls, data.Options);
        _feedbackPage = data is null ? null : new FeedbackPage(data.Controls, data.Options);
        ShowPage();
    }

    private void ShowPage()
    {
        int index = PageList.SelectedIndex;
        if (_shown == 2 && index != 2) _feedbackPage?.Leave();
        _shown = index;
        Control? page = index switch { 1 => _controlsPage, 2 => _feedbackPage, _ => _gamePage };
        LaunchBar.IsVisible = index == 0;
        PageHost.Content = page ?? new TextBlock { Text = _model.OpenError ?? "", Margin = new Avalonia.Thickness(12) };
    }

    private void OnTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        _model.Update(now - _last);
        _last = now;
        _gamePage?.Tick();
        if (PageList.SelectedIndex == 1) _controlsPage?.Tick();
        if (PageList.SelectedIndex == 2) _feedbackPage?.Tick();
        EngineSession? session = _model.Session;
        bool running = session?.State == EngineSessionState.Running;
        StateText.Text = session is null ? "" : running ? "Partie en cours" : "Prêt";
        LaunchButton.IsEnabled = session?.CanLaunch == true;
        ErrorText.Text = session?.Error ?? _model.OpenError ?? "";
        ExecutableBox.IsEnabled = session is not null && !running;
        BrowseButton.IsEnabled = ExecutableBox.IsEnabled;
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
}
