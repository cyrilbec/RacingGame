using System.Runtime.CompilerServices;
using RacingGame.Frontend;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Racine de composition sans moteur : assemble <see cref="GameHost"/> comme le client Godot ; l'hôte compose lui-même les commandes.</summary>
internal sealed class NativeHost : IDisposable
{
    private bool _disposed;
    private SessionInfoBlock? _sessionInfo;
    private RoadMeshBlock? _roadMesh;
    private VehicleVisualBlock?[]? _visuals;
    private WindscreenWaterBlock? _windscreen;
    // Lue par l'hôte au départ (HostOptions.WiperGeometryProvider) ; écrite par rg_host_set_wiper_geometry avant lui.
    private readonly StrongBox<WiperGeometry?> _wipers;
    private bool _started;

    private NativeHost(GameHost host, StrongBox<WiperGeometry?> wipers)
    {
        Host = host;
        _wipers = wipers;
    }

    public GameHost Host { get; }

    /// <summary>Vérification : retouche des options et horloge des appuis des hôtes créés ensuite, exports compris ; null en jeu.</summary>
    internal static (Func<HostOptions, HostOptions> Configure, TimeProvider Clock)? Injection { get; set; }

    /// <summary>Horloge qui date les appuis remis par <see cref="NotifyKey"/>.</summary>
    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>Repère du moteur cible, pour les champs du bloc visuel exprimés dans ce repère.</summary>
    private HostEngine Engine { get; init; }

    public static NativeHost Create(NativeHostOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);
        GameHost? host = null;
        var injection = Injection;
        try
        {
            StrongBox<WiperGeometry?> wipers = new();
            HostOptions options = BuildOptions(o) with { WiperGeometryProvider = () => wipers.Value };
            host = GameHost.Create(injection is { } injected ? injected.Configure(options) : options);
            host.Compose();
            host.SetFocused(o.Focused);
            return new NativeHost(host, wipers) { Clock = injection?.Clock ?? TimeProvider.System, Engine = options.Content.Engine };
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
            OfflineStep = o.OfflineStep,
            ReplayCameras = o.ReplayCameras,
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

    /// <summary>
    /// Bloc natif du visuel d'un véhicule (0 = joueur, 1..n = adversaires), construit au premier appel puis réutilisé (libéré par
    /// <see cref="Dispose"/>). Hors bornes : <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public unsafe RgVehicleVisualInfo* VehicleVisual(int vehicle)
    {
        SessionInfo info = Host.Info;
        if (vehicle < 0 || vehicle > info.Opponents.Count)
            throw new ArgumentOutOfRangeException(nameof(vehicle), $"véhicule {vehicle} hors bornes (0 à {info.Opponents.Count}).");
        _visuals ??= new VehicleVisualBlock?[info.Opponents.Count + 1];
        VehicleInfo source = vehicle == 0 ? info.Vehicle : info.Opponents[vehicle - 1];
        return (_visuals[vehicle] ??= VehicleVisualBlock.Build(source.Visual, source.Dynamics, source.Scene, new EngineCoordinates(Engine switch
        {
            HostEngine.Unreal => EngineAxes.Unreal,
            HostEngine.Unity => EngineAxes.Unity,
            _ => EngineAxes.Godot,
        }))).Info;
    }

    /// <summary>Copie native du maillage de la superposition, faite à la première demande (<paramref name="mesh"/> construit) puis réutilisée.</summary>
    public RoadMeshBlock RoadMesh(OverlayMeshInfo mesh) => _roadMesh ??= RoadMeshBlock.Build(mesh);

    public void Start()
    {
        Host.Start();
        _started = true;
    }

    /// <summary>
    /// Géométrie des balais lue par le client sur son modèle, prise au départ. Après lui : <see cref="InvalidOperationException"/> ;
    /// bloc invalide : <see cref="ArgumentException"/>.
    /// </summary>
    public void SetWiperGeometry(in RgWiperGeometry geometry)
    {
        if (_started) throw new InvalidOperationException("la géométrie des balais se transmet avant rg_host_start.");
        _wipers.Value = geometry.ToGeometry(Host.Info.Vehicle.Visual.Wipers?.Blades.Count ?? 0);
    }

    /// <summary>Eau du pare-brise de la dernière image ; bloc vide tant que rg_host_set_windscreen n'a pas été appelé.</summary>
    public unsafe void WindscreenWater(RgWindscreenWater* output) => (_windscreen ??= new WindscreenWaterBlock()).Fill(Host.Buffers.Windscreen, output);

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
        _roadMesh?.Dispose();
        _windscreen?.Dispose();
        foreach (VehicleVisualBlock? visual in _visuals ?? []) visual?.Dispose();
        // Flush des contrôles, puis l'hôte (qui libère les commandes et arrête le retour de force : volant sans couple résiduel).
        try { Host.FlushControls(); }
        finally { Host.Dispose(); }
    }
}
