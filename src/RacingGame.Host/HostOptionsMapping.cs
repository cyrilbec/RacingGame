namespace RacingGame.Host;

/// <summary>Traduction des données de création du contrat (<see cref="HostLaunch"/>, <see cref="SessionStart"/>) en options de l'hôte.</summary>
internal static class HostOptionsMapping
{
    public static HostContent ContentOf(in HostLaunch launch)
    {
        string dir = launch.UserDataDirectory ?? HostPaths.UserDataDirectory(launch.Engine);
        return new DirectoryHostContent(launch.ContentRoot, dir, launch.Engine);
    }

    public static HostOptions ToOptions(in HostLaunch launch, in SessionStart start) => new()
    {
        Content = ContentOf(in launch),
        VehicleId = start.VehicleId,
        StageId = start.StageId,
        WindowHandle = launch.WindowHandle,
        SimulatedControls = launch.SimulatedControls,
        OwnsUserData = launch.OwnsUserData,
        Audio = launch.Audio,
        LinkName = launch.LinkName,
        ReplayPath = start.ReplayPath,
        ReplayStartsPaused = start.ReplayStartsPaused,
        ReplayVerdictMessage = start.ReplayVerdictMessage,
        ReplayCameras = start.ReplayCameras,
        OfflineStep = start.OfflineStep,
        FuelLoadKg = start.FuelLoadKg,
        DriverMassKg = start.DriverMassKg,
        LiveryId = start.LiveryId,
        RubberLevel = start.RubberLevel,
        Conditions = start.Conditions ?? HostConditions.Dry,
        Opponents = start.Opponents ?? [],
        RaceLaps = start.RaceLaps,
        NetLatencyMs = start.NetLatencyMs,
        NetLossPercent = start.NetLossPercent,
        AiPipeline = start.AiPipeline,
        AiLevel = start.AiLevel,
        Multiplayer = start.Multiplayer,
        JoinCode = start.JoinCode,
        HostPort = start.HostPort,
        HostKey = start.HostKey,
        Ghost = start.Ghost,
        // Seul Godot lit les zones d'herbe ; Unreal (modèle par pavé) ne les lit pas encore : ni calcul ni mémoire pour lui tant qu'il n'est pas migré.
        GrassZones = launch.Engine == HostEngine.Godot,
        WorkshopPipe = Workshop.WorkshopMessage.PipeName,
    };
}

/// <summary>Requête de session écrite par le launcher ou le menu, vue comme données de création.</summary>
internal static class SessionRequestExtensions
{
    public static SessionStart ToStart(this SessionRequest request) => new(request.VehicleId, request.StageId, request.ReplayPath,
        FuelLoadKg: request.FuelLoadKg, DriverMassKg: request.DriverMassKg, RubberLevel: request.RubberLevel,
        Conditions: request.Conditions, Opponents: request.Opponents, LiveryId: request.LiveryId, RaceLaps: request.RaceLaps, Ghost: request.Ghost,
        NetLatencyMs: request.NetLatencyMs, NetLossPercent: request.NetLossPercent, AiPipeline: request.AiPipeline,
        Multiplayer: request.Multiplayer, JoinCode: request.JoinCode, HostPort: request.HostPort, HostKey: request.HostKey, AiLevel: request.AiLevel);
}
