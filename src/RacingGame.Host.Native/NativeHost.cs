using System.Diagnostics;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Racine de composition sans moteur : assemble <see cref="GameHost"/> comme le client Godot ; l'hôte compose lui-même les commandes.</summary>
internal sealed class NativeHost : IDisposable
{
    private bool _disposed;
    private SessionInfoBlock? _sessionInfo;

    private NativeHost(GameHost host) => Host = host;

    public GameHost Host { get; }

    public static NativeHost Create(NativeHostOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);
        string dir = o.UserDataDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Godot", "app_userdata", "RacingGame");
        GameHost? host = null;
        try
        {
            host = GameHost.Create(new HostOptions
            {
                Content = new DirectoryHostContent(o.ContentRoot, dir, o.Engine),
                VehicleId = o.VehicleId,
                StageId = o.StageId,
                WindowHandle = o.WindowHandle,
                IsKeyDown = o.IsKeyDown ?? (_ => false),
                Audio = o.Audio ? HostAudio.Fmod : HostAudio.None,
                ReplayPath = o.ReplayPath,
                Log = o.Log
            });
            host.Compose();
            host.SetFocused(o.Focused);
            return new NativeHost(host);
        }
        catch
        {
            host?.Dispose();
            throw;
        }
    }

    /// <summary>Bloc natif des informations de session, construit au premier appel puis réutilisé (libéré par <see cref="Dispose"/>).</summary>
    public unsafe RgSessionInfo* SessionInfo => (_sessionInfo ??= SessionInfoBlock.Build(Host.Info)).Info;

    public void Start() => Host.Start();

    public void Tick(double dt, ref FrameView view)
    {
        Host.UpdateControls(dt);
        Host.Tick(dt, ref view);
    }

    public void NotifyKey(int code) => Host.NotifyKeyPress(code, Stopwatch.GetTimestamp());

    public void SetFocused(bool focused) => Host.SetFocused(focused);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _sessionInfo?.Dispose();
        // Flush des contrôles, puis l'hôte (qui libère les commandes et arrête le retour de force : volant sans couple résiduel).
        try { Host.FlushControls(); }
        finally { Host.Dispose(); }
    }
}
