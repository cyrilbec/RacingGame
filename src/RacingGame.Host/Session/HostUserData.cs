using RacingGame.Controls;

namespace RacingGame.Host;

/// <summary>Réglages d'un moteur côté launcher. Un seul <see cref="ControlsService"/> interne, sans boucle.</summary>
public sealed class HostUserData : ILauncherUserData
{
    private readonly ControlsService _controls;
    private readonly string _directory;
    private bool _disposed;
    private bool _readOnly;
    private double _sinceCheck, _sinceSuspendCheck;
    private readonly HostControls _hostControls;
    private readonly string[] _engineDirectories = Array.ConvertAll(Enum.GetValues<HostEngine>(), HostPaths.EngineDirectory);

    private HostUserData(HostContent content, ControlsService controls)
    {
        _controls = controls;
        _directory = content.UserDataDirectory;
        _readOnly = UserDataLock.IsHeld(_directory);
        Options = OptionCatalog.Open(content, controls);
        Options.IsReadOnly = _readOnly;
        _hostControls = new HostControls(controls, () => _readOnly) { ProfileChanged = Options.Touch };
    }

    public static HostUserData Open(HostContent content, nint window, Func<int, bool>? isKeyDown = null) => Open(content, window, isKeyDown, []);

    /// <summary>Variante de vérification : backends de commandes fournis (périphériques simulés), sans matériel ; horloge des appuis et de l'essai d'effet.</summary>
    internal static HostUserData Open(HostContent content, nint window, Func<int, bool>? isKeyDown, IReadOnlyList<IControlBackend> backends,
        TimeProvider? clock = null) =>
        new(content, new ControlsService(new ControlsServiceOptions
        {
            UserDataDirectory = content.UserDataDirectory,
            WindowHandle = window,
            IsKeyDown = isKeyDown,
            Backends = backends,
            Clock = clock,
        }));

    public OptionCatalog Options { get; }

    /// <summary>Commandes du launcher, sur le <see cref="ControlsService"/> de ce <see cref="HostUserData"/>.</summary>
    public HostControls Controls => _hostControls;

    IOptionCatalog ILauncherUserData.Options => LauncherOptions.For(Options);

    IHostControls ILauncherUserData.Controls => _hostControls;

    /// <summary>Lecture seule quand un jeu de ce moteur tourne.</summary>
    public bool IsReadOnly => _readOnly;

    /// <summary>Relit le verrou toutes les 0,5 s : <c>Flush</c> au passage en lecture seule, <c>Reload</c> au retour.</summary>
    public void Update(double deltaSeconds)
    {
        // Suspension : un jeu de n'importe quel moteur tourne, les périphériques DirectInput sont relâchés (sondé toutes les 0,05 s).
        if ((_sinceSuspendCheck += deltaSeconds) >= 0.05)
        {
            _sinceSuspendCheck = 0;
            _hostControls.SetSuspended(UserDataLock.IsAnyHeld(_engineDirectories));
        }
        _hostControls.Update(deltaSeconds);
        _sinceCheck += deltaSeconds;
        if (_sinceCheck < 0.5) return;
        _sinceCheck = 0;
        bool held = UserDataLock.IsHeld(_directory);
        if (held == _readOnly) return;
        if (held) Flush();
        _readOnly = held;
        Options.IsReadOnly = held;
        if (!held) Reload();
    }

    public void Reload() => Options.Reload();

    public void Flush() => Options.Flush();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _controls.Dispose();
    }
}
