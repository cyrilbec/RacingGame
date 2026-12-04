using RacingGame.Controls;

namespace RacingGame.Host;

/// <summary>Réglages d'un moteur côté launcher (contrat-session.md). Un seul <see cref="ControlsService"/> interne, sans boucle.</summary>
public sealed class HostUserData : IDisposable
{
    private readonly ControlsService _controls;
    private bool _disposed;

    private HostUserData(HostContent content, ControlsService controls)
    {
        _controls = controls;
        Options = OptionCatalog.Open(content, controls);
    }

    public static HostUserData Open(HostContent content, nint window, Func<int, bool>? isKeyDown = null) => Open(content, window, isKeyDown, []);

    /// <summary>Variante de vérification : backends de commandes fournis (périphériques simulés), sans matériel.</summary>
    internal static HostUserData Open(HostContent content, nint window, Func<int, bool>? isKeyDown, IReadOnlyList<IControlBackend> backends) =>
        new(content, new ControlsService(new ControlsServiceOptions
        {
            UserDataDirectory = content.UserDataDirectory,
            WindowHandle = window,
            IsKeyDown = isKeyDown,
            Backends = backends,
        }));

    public OptionCatalog Options { get; }

    /// <summary>Commandes : prompt 10.</summary>
    public HostControls Controls => throw new NotImplementedException();

    /// <summary>Lecture seule quand un jeu de ce moteur tourne : prompt 06.</summary>
    public bool IsReadOnly => false;

    public void Update(double deltaSeconds) { }

    public void Reload() => Options.Reload();

    public void Flush() => Options.Flush();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _controls.Dispose();
    }
}
