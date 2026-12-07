using System.Numerics;
using RacingGame.Host.Presentation;

namespace RacingGame.Host;

/// <summary>Services de présentation : fabrique des objets de logique et fonctions pures de l'hôte, sans état partagé.</summary>
internal sealed class PresentationServices : IPresentationServices
{
    public IKeychainDynamics CreateKeychain(KeychainPendulumSettings? settings, IReadOnlyList<KeychainPlane>? planes, IReadOnlyList<KeychainBox>? boxes) =>
        new KeychainPendulumDynamics(settings, planes, boxes);

    public (Vector3 E1, Vector3 E2) KeychainTwistFrame(Vector3 direction) => KeychainPendulumDynamics.TwistFrame(direction);

    public IDriverBodyDynamics CreateDriverBody() => new DriverBodyDynamics();

    public IWindowNetDynamics CreateWindowNet() => new WindowNetDynamics();

    public IWindscreenWater CreateWindscreenWater(WindscreenWaterSpecs specs, int bladeCount, WindscreenGlass glass, WindscreenDropSpecs dropSpecs) =>
        new WindscreenWater(specs, bladeCount, glass, dropSpecs);

    public IDashboardLights CreateDashboardLights(DashboardLightsConfiguration configuration) => new DashboardLightsEngine(configuration);

    public IDashboardRehearsal CreateDashboardRehearsal(DashboardDisplayInfo? display, float idleRpm, float redlineRpm, float waterAlarmC, float oilAlarmC,
        float fuelDensityKgPerLiter, float pitLimitKph, IReadOnlyList<string> engineMapNames) =>
        new DashboardRehearsal(display, idleRpm, redlineRpm, waterAlarmC, oilAlarmC, fuelDensityKgPerLiter, pitLimitKph, engineMapNames);

    public DashboardLightsConfiguration? ReadDashboardLights(IContentSource content, string manifestPath) =>
        HostSettings.ReadDashboardLights(HostContent.From(content), manifestPath);

    public bool TryGetDashboardSignalIndex(string name, out int index) => DashboardSignalIds.TryGetIndex(name, out index);

    public (Vector3 Hood, Vector3 Rear) ComputeCameraAnchors(float frontAxleOffsetMeters, float wheelbaseMeters, float wheelRadiusMeters,
        float centerOfMassHeightMeters, float staticSagMeters, float centerOfMassLateralOffsetMeters, Vector3 minMeters, Vector3 maxMeters) =>
        CameraAnchorRules.Compute(frontAxleOffsetMeters, wheelbaseMeters, wheelRadiusMeters, centerOfMassHeightMeters, staticSagMeters,
            centerOfMassLateralOffsetMeters, minMeters, maxMeters);

    public int SelectWakeCars(in FrameView view, Span<WakeCar> output) => WakeSelector.Select(in view, output);

    public WeatherLookView ComputeWeatherLook(in WeatherBaseCommand dry, float clouds, float rain, float ground) => HostWeatherLook.Compute(in dry, clouds, rain, ground);

    public bool TryMeasureTire(ReadOnlySpan<Vector3> pointsAfd, out float outer, out float rim, out float half) =>
        HostTireGeometry.TryMeasure(pointsAfd, out outer, out rim, out half);

    public float ScatterUnit(int x, int z, int salt) => SceneRules.Unit(x, z, salt);

    public Vector3 ToEngineDirection(HostEngine engine, Vector3 iso) => new RacingGame.Frontend.EngineCoordinates(engine switch
    {
        HostEngine.Unreal => RacingGame.Frontend.EngineAxes.Unreal,
        HostEngine.Unity => RacingGame.Frontend.EngineAxes.Unity,
        _ => RacingGame.Frontend.EngineAxes.Godot,
    }).Direction(iso);

    public Vector3 ToGodotPosition(Vector3 iso) => HostCoordinates.ToGodotPosition(iso);

    public Vector3 ToIsoPosition(Vector3 godot) => HostCoordinates.ToIsoPosition(godot);

    public Quaternion ToGodotRotation(Quaternion iso) => HostCoordinates.ToGodotRotation(iso);

    public ulong HashChunk(ReadOnlySpan<byte> rgb, int first, int end, int lateralCells, int width) => SceneRules.HashChunk(rgb, first, end, lateralCells, width);

    public byte[] BuildVergeMap(ReadOnlySpan<float> triangles, Vector2 origin) => SceneRules.BuildVergeMap(triangles, origin);
}

/// <summary>Lecture d'un rejeu : délègue à <see cref="HostReplays"/>.</summary>
internal sealed class HostReplayService : IHostReplays
{
    public bool TryPrepare(IContentSource content, string path, string diskPath, out HostReplayPlayback? playback, out string error) =>
        HostReplays.TryPrepare(HostContent.From(content), path, diskPath, out playback, out error);
}

/// <summary>Dossier utilisateur : délègue à <see cref="HostPaths"/>, <see cref="UserDataMigration"/>, <see cref="HostSettings"/> et <see cref="HostUserData"/>.</summary>
internal sealed class HostUserDataService : IHostUserData, IHostStartup
{
    public string UserDataDirectory(HostEngine engine) => HostPaths.UserDataDirectory(engine);

    public string? ResolveContentRoot(string? explicitRoot) => HostPaths.ResolveContentRoot(explicitRoot);

    public int CopyMissing(string legacyDirectory, string userDataDirectory) => UserDataMigration.CopyMissing(legacyDirectory, userDataDirectory);

    public IContentSource OpenDiskContent(string root, string? userDataDirectory, HostEngine engine) =>
        new DirectoryHostContent(root, userDataDirectory ?? HostPaths.UserDataDirectory(engine), engine);

    public SessionStart LoadSessionRequest(IContentSource content, IReadOnlyList<string> userArguments)
    {
        for (int i = 0; i < userArguments.Count; i++)
            if (userArguments[i] == "--replay")
                return ReplayStart(content, i + 1 < userArguments.Count ? userArguments[i + 1] : "");
        SessionRequest request = SessionRequest.TryFromCommandLine(userArguments, out string? path) && path is not null
            ? SessionRequest.Load(path)
            : SessionRequest.LoadLast(HostContent.From(content));
        return request.ReplayPath is { } replay ? ReplayStart(content, replay) : request.ToStart();
    }

    // Un rejeu apporte son véhicule, sa spéciale et ses conditions ; un verdict d'avertissement démarre en pause.
    private static SessionStart ReplayStart(IContentSource content, string path)
    {
        if (!HostReplays.TryPrepare(HostContent.From(content), path, path, out HostReplayPlayback? playback, out string error) || playback is null)
            throw new InvalidDataException(error);
        return new SessionStart(playback.VehicleId, playback.StageId, playback.FilePath,
            playback.Verdict == HostReplayVerdict.Avertissement, playback.VerdictMessage);
    }

    public IHostMenuOptions OpenMenu(IContentSource content, nint window) => new MenuOptions(HostUserData.Open(HostContent.From(content), window), content.UserDataDirectory);

    private sealed class MenuOptions(HostUserData data, string userDataDirectory) : IHostMenuOptions
    {
        public IReadOnlyList<OptionDescriptor> Descriptors => data.Options.Descriptors;

        public OptionState GetState(string id) => data.Options.GetState(id);

        public OptionSetResult Set(string id, OptionValue value) => data.Options.Set(id, value);

        public SessionStart SaveSessionRequest()
        {
            SessionRequest request = data.Options.BuildRequest();
            request.Save(Path.Combine(userDataDirectory, SessionRequest.FileName));
            return request.ToStart();
        }

        public void Flush() => data.Flush();

        public void Dispose() => data.Dispose();
    }
}
