using System.Diagnostics;
using RacingGame.Audio.Fmod;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Racine de composition sans moteur : assemble <see cref="ControlsService"/> et <see cref="GameHost"/> comme le client Godot.</summary>
internal sealed class NativeHost : IDisposable
{
    private bool _disposed;
    private SessionInfoBlock? _sessionInfo;

    private NativeHost(GameHost host, ControlsService controls)
    {
        Host = host;
        Controls = controls;
    }

    public GameHost Host { get; }
    public ControlsService Controls { get; }

    public static NativeHost Create(NativeHostOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);
        string dir = o.UserDataDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Godot", "app_userdata", "RacingGame");
        ControlsService controls = new(new ControlsServiceOptions
        {
            UserDataDirectory = dir,
            WindowHandle = o.WindowHandle,
            KeyboardElements = NativeKeys.Elements,
            DefaultKeyboard = NativeKeys.DefaultKeyboard,
            IsKeyDown = o.IsKeyDown ?? (_ => false),
            EscapeKeyCode = HostOptions.GodotEscapeKeyCode,
            Focused = o.Focused
        });
        GameHost? host = null;
        try
        {
            host = GameHost.Create(new HostOptions
            {
                Content = new DirectoryHostContent(o.ContentRoot, dir, o.Engine),
                VehicleId = o.VehicleId,
                StageId = o.StageId,
                Controls = controls,
                AudioBackendContextFactory = o.Audio ? (c => new FmodCoreAudioBackend(c.Profile, c.Banks, c.Warn)) : null,
                ReplayPath = o.ReplayPath,
                Log = o.Log
            });
            host.Compose();
            return new NativeHost(host, controls);
        }
        catch
        {
            try { host?.Dispose(); }
            finally { controls.Dispose(); }
            throw;
        }
    }

    /// <summary>Bloc natif des informations de session, construit au premier appel puis réutilisé (libéré par <see cref="Dispose"/>).</summary>
    public unsafe RgSessionInfo* SessionInfo => (_sessionInfo ??= SessionInfoBlock.Build(Host.Info)).Info;

    public void Start() => Host.Start();

    public void Tick(double dt, ref FrameView view)
    {
        Controls.Update(dt);
        Host.Tick(dt, ref view);
    }

    public void NotifyKey(int code) => Controls.NotifyKeyPress(code, Stopwatch.GetTimestamp());

    public void SetFocused(bool focused) => Controls.SetFocused(focused);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _sessionInfo?.Dispose();
        // Ordre du client Godot : Flush des contrôles, hôte, contrôles. Un échec d'une étape ne doit pas empêcher les suivantes :
        // Controls.Dispose arrête le retour de force (volant sans couple résiduel).
        try { Controls.Flush(); }
        finally
        {
            try { Host.Dispose(); }
            finally { Controls.Dispose(); }
        }
    }
}
