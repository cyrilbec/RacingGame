namespace RacingGame.Host;

/// <summary>Fabrique unique de l'hôte : traduit <see cref="HostLaunch"/> et ouvre les services d'un processus.</summary>
public sealed class HostFactory : IHostFactory
{
    private readonly HostReplayService _replays = new();
    private readonly HostUserDataService _userData = new();
    private readonly PresentationServices _presentation = new();

    public IHostReplays Replays => _replays;
    public IHostUserData UserData => _userData;
    public IPresentationServices Presentation => _presentation;
    public IHostDescriptions Descriptions { get; } = new HostDescriptions();
    public ILauncherServices Launcher { get; } = new LauncherServices();

    /// <summary>Vérification : retouche des options de chaque partie créée par les services ouverts ; nulle en jeu.</summary>
    internal Func<HostOptions, HostOptions>? Configure { get; init; }

    public IHostServices Open(in HostLaunch launch) => new HostServices(launch, Configure);
}

/// <summary>Services d'un processus : crée des parties (<see cref="GameHost"/>), donne les réglages et les catalogues. Mince : délègue aux classes de l'hôte.</summary>
internal sealed class HostServices : IHostServices
{
    private readonly HostLaunch _launch;
    private readonly HostContent _content;
    private readonly HostCatalog _catalog = new();
    private HostSettings? _settings;
    private GameHost? _last;

    private readonly Func<HostOptions, HostOptions>? _configure;

    internal HostServices(in HostLaunch launch, Func<HostOptions, HostOptions>? configure = null)
    {
        _launch = launch;
        _configure = configure;
        _content = HostOptionsMapping.ContentOf(in launch);
    }

    public IGameSession CreateSession(in SessionStart start, in HostCallbacks callbacks)
    {
        HostOptions options = HostOptionsMapping.ToOptions(in _launch, in start) with
        {
            Content = _content,
            IsKeyDown = callbacks.IsKeyDown is { } keyState ? keyState.Invoke : null,
            Log = callbacks.Log is { } log ? log.Invoke : null,
            WiperGeometryProvider = callbacks.WiperGeometry is { } wipers ? wipers.Invoke : null,
            HoodMountProvider = callbacks.HoodMount is { } hood ? hood.Invoke : null,
        };
        GameHost host = GameHost.Create(_configure is null ? options : _configure(options));
        try
        {
            host.Compose();
        }
        catch
        {
            host.Dispose();
            throw;
        }
        _last = host;
        return host;
    }

    public IHostSettings Settings => _last?.Settings ?? (_settings ??= HostSettings.Open(_content.UserDataDirectory));

    public IHostCatalog Catalog => _catalog;
    public IHostReplays Replays { get; } = new HostReplayService();
    public IHostUserData UserData { get; } = new HostUserDataService();
    public IPresentationServices Presentation { get; } = new PresentationServices();

    public void Dispose() => _last = null;
}
