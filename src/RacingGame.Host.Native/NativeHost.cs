using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Racine de composition sans moteur : assemble <see cref="GameHost"/> comme le client Godot ; l'hôte compose lui-même les commandes.</summary>
internal sealed class NativeHost : IDisposable
{
    private bool _disposed;
    private SessionInfoBlock? _sessionInfo;

    private NativeHost(GameHost host) => Host = host;

    public GameHost Host { get; }

    /// <summary>Vérification : retouche des options et horloge des appuis des hôtes créés ensuite, exports compris ; null en jeu.</summary>
    internal static (Func<HostOptions, HostOptions> Configure, TimeProvider Clock)? Injection { get; set; }

    /// <summary>Horloge qui date les appuis remis par <see cref="NotifyKey"/>.</summary>
    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    public static NativeHost Create(NativeHostOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);
        GameHost? host = null;
        var injection = Injection;
        try
        {
            HostOptions options = BuildOptions(o);
            host = GameHost.Create(injection is { } injected ? injected.Configure(options) : options);
            host.Compose();
            host.SetFocused(o.Focused);
            return new NativeHost(host) { Clock = injection?.Clock ?? TimeProvider.System };
        }
        catch
        {
            host?.Dispose();
            throw;
        }
    }

    /// <summary>Options de <see cref="GameHost"/> : dossier (celui du moteur si absent) et choix de la partie ; aucune règle propre.</summary>
    private static HostOptions BuildOptions(NativeHostOptions o)
    {
        string dir = o.UserDataDirectory ?? HostPaths.UserDataDirectory(o.Engine);
        HostContent content = new DirectoryHostContent(o.ContentRoot, dir, o.Engine);
        (string vehicle, string stage, HostOptions options) = Choose(o, content);
        return options with
        {
            Content = content,
            VehicleId = vehicle,
            StageId = stage,
            WindowHandle = o.WindowHandle,
            IsKeyDown = o.IsKeyDown ?? (_ => false),
            Audio = o.Audio ? HostAudio.Fmod : HostAudio.None,
            ReplayPath = o.ReplayPath ?? options.ReplayPath,
            Log = o.Log,
            OwnsUserData = o.OwnsUserData,
            LinkName = o.LinkName,
        };
    }

    /// <summary>Choix de la partie : chemin de requête, sinon dernière partie si aucun identifiant, sinon identifiants ; un seul identifiant est refusé.</summary>
    private static (string Vehicle, string Stage, HostOptions Options) Choose(NativeHostOptions o, HostContent content)
    {
        HostOptions seed = new() { Content = content, VehicleId = o.VehicleId ?? "", StageId = o.StageId ?? "" };
        SessionRequest? request = null;
        if (o.SessionPath is not null) request = SessionRequest.Load(o.SessionPath);
        else if (o.VehicleId is null && o.StageId is null) request = SessionRequest.LoadLast(content);
        else if (o.VehicleId is null || o.StageId is null) throw new ArgumentException("vehicle_id et stage_id vont ensemble.");
        HostOptions options = request?.ApplyTo(seed) ?? seed;
        return (options.VehicleId, options.StageId, options);
    }

    /// <summary>Identifiants de la partie que <see cref="Create"/> lancerait, sans hôte, sans verrou ni thread.</summary>
    public static (string Vehicle, string Stage) Resolve(NativeHostOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);
        string dir = o.UserDataDirectory ?? HostPaths.UserDataDirectory(o.Engine);
        (string vehicle, string stage, _) = Choose(o, new DirectoryHostContent(o.ContentRoot, dir, o.Engine));
        return (vehicle, stage);
    }

    /// <summary>Bloc natif des informations de session, construit au premier appel puis réutilisé (libéré par <see cref="Dispose"/>).</summary>
    public unsafe RgSessionInfo* SessionInfo => (_sessionInfo ??= SessionInfoBlock.Build(Host.Info)).Info;

    public void Start() => Host.Start();

    public void Tick(double dt, ref FrameView view)
    {
        Host.UpdateControls(dt);
        Host.Tick(dt, ref view);
    }

    public void NotifyKey(int code) => Host.NotifyKeyPress(code, Clock.GetTimestamp());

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
