using System.Runtime.CompilerServices;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Racine de composition sans moteur : ouvre une partie par la fabrique de l'hôte (<see cref="IHostFactory"/>) comme le client Godot ; l'hôte compose lui-même les commandes.</summary>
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

    private NativeHost(IHostServices services, IGameSession host, StrongBox<WiperGeometry?> wipers)
    {
        _services = services;
        Host = host;
        _wipers = wipers;
    }

    private readonly IHostServices _services;

    public IGameSession Host { get; }

    /// <summary>Vérification : fabrique décorée et horloge des hôtes créés ensuite (voir <see cref="NativeHostFactory.Injection"/>).</summary>
    internal static (IHostFactory Factory, TimeProvider Clock)? Injection
    {
        get => NativeHostFactory.Injection;
        set => NativeHostFactory.Injection = value;
    }

    /// <summary>Horloge qui date les appuis remis par <see cref="NotifyKey"/>.</summary>
    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>Repère du moteur cible, pour les champs du bloc visuel exprimés dans ce repère.</summary>
    private HostEngine Engine { get; init; }

    private IPresentationServices? _presentation;

    public static NativeHost Create(NativeHostOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);
        IHostFactory factory = NativeHostFactory.Current;
        IHostServices? services = null;
        IGameSession? host = null;
        try
        {
            StrongBox<WiperGeometry?> wipers = new();
            (HostLaunch launch, SessionStart start) = Plan(factory, o);
            services = factory.Open(in launch);
            host = services.CreateSession(in start, new HostCallbacks(o.IsKeyDown is { } keys ? keys.Invoke : _ => false, o.Log is { } log ? log.Invoke : null,
                () => wipers.Value));
            host.SetFocused(o.Focused);
            return new NativeHost(services, host, wipers) { Clock = NativeHostFactory.InjectedClock ?? TimeProvider.System, Engine = o.Engine, _presentation = factory.Presentation };
        }
        catch
        {
            host?.Dispose();
            services?.Dispose();
            throw;
        }
    }

    /// <summary>Ouverture et partie : dossier (celui du moteur si absent) et choix de la partie ; aucune règle propre.</summary>
    private static (HostLaunch Launch, SessionStart Start) Plan(IHostFactory factory, NativeHostOptions o)
    {
        string dir = o.UserDataDirectory ?? factory.UserData.UserDataDirectory(o.Engine);
        IContentSource content = factory.UserData.OpenDiskContent(o.ContentRoot, dir, o.Engine);
        SessionStart start = Choose(factory, o, content);
        HostLaunch launch = new(o.Engine, o.ContentRoot, dir, o.WindowHandle, o.Audio ? HostAudio.Fmod : HostAudio.None, false, o.OwnsUserData, o.LinkName, content);
        return (launch, start with { ReplayPath = o.ReplayPath ?? start.ReplayPath, OfflineStep = o.OfflineStep, ReplayCameras = o.ReplayCameras });
    }

    /// <summary>Choix de la partie : chemin de requête, sinon dernière partie si aucun identifiant, sinon identifiants ; un seul identifiant est refusé.</summary>
    private static SessionStart Choose(IHostFactory factory, NativeHostOptions o, IContentSource content)
    {
        if (o.SessionPath is not null) return factory.UserData.LoadSessionRequest(content, ["--session", o.SessionPath]);
        if (o.VehicleId is null && o.StageId is null) return factory.UserData.LoadSessionRequest(content, []);
        if (o.VehicleId is null || o.StageId is null) throw new ArgumentException("vehicle_id et stage_id vont ensemble.");
        return new SessionStart(o.VehicleId, o.StageId);
    }

    /// <summary>Identifiants de la partie que <see cref="Create"/> lancerait, sans hôte, sans verrou ni thread.</summary>
    public static (string Vehicle, string Stage) Resolve(NativeHostOptions o)
    {
        ArgumentNullException.ThrowIfNull(o);
        IHostFactory factory = NativeHostFactory.Current;
        string dir = o.UserDataDirectory ?? factory.UserData.UserDataDirectory(o.Engine);
        SessionStart start = Choose(factory, o, factory.UserData.OpenDiskContent(o.ContentRoot, dir, o.Engine));
        return (start.VehicleId, start.StageId);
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
        return (_visuals[vehicle] ??= VehicleVisualBlock.Build(source.Visual, source.Dynamics, source.Scene, direction => _presentation!.ToEngineDirection(Engine, direction))).Info;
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
        finally
        {
            Host.Dispose();
            _services.Dispose();
        }
    }
}
