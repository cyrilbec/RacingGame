using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>Valeurs que la publication du solveur ne porte pas (commandes, météo, tampons). Défaut = 0.</summary>
internal readonly record struct FrameInputs(
    float Throttle01 = 0f, float Brake01 = 0f, float Clutch01 = 0f, float SteeringWheelRadians = 0f,
    uint SkidPointCount = 0, uint RubberRevision = 0, uint WaterRevision = 0,
    float WheelRadiusMeters = 0f, float FrontWheelRadiusMeters = 0f, VehicleBodyMotion? BodyMotion = null,
    float Steering01 = 0f, float Handbrake01 = 0f, bool InputHudVisible = false, bool SuspensionHubVisible = false, bool TyresHudVisible = false,
    bool SimulationRunning = false, IReadOnlyList<float>? DamageMaxCrushMeters = null,
    bool Faulted = false, long FaultTick = 0)
{
    /// <summary>Commandes affichées du HUD des entrées (braquage, gaz, frein, embrayage, frein à main).</summary>
    public FrameInputs WithCommands(in InputHudState hud) => this with
    {
        Throttle01 = hud.Throttle, Brake01 = hud.Brake, Clutch01 = hud.Clutch, Steering01 = hud.Steering, Handbrake01 = hud.Handbrake
    };
}

/// <summary>Remplit une <see cref="FrameView"/> depuis la publication interpolée, sans allocation.</summary>
internal static class FrameViewBuilder
{
    // La caisse (State) est dans VehicleFrame, qui porte aussi VehiclePresentation.
    public static void Fill(in VehicleFrame interpolated, in StageStatus status, long tick, uint attemptId,
        double simulatedSeconds, in CameraPose camera, EngineCoordinates coordinates, ref FrameView view,
        in FrameInputs inputs = default)
    {
        VehicleState state = interpolated.State;
        VehiclePresentation presentation = interpolated.Presentation;

        view.Version = FrameView.CurrentVersion;
        view.AttemptId = attemptId;
        view.Tick = tick;
        view.SimulatedSeconds = simulatedSeconds;
        view.Body.Position = coordinates.Position(state.PositionMeters);
        view.Body.Rotation = coordinates.Rotation(state.Orientation);

        view.Dynamics.SpeedMps = state.LinearVelocityMps.Length();
        view.Dynamics.EngineRpm = state.EngineRpm;
        view.Dynamics.Gear = state.Gear;
        view.Inputs.SteeringWheelRadians = inputs.SteeringWheelRadians;
        view.Inputs.Throttle01 = inputs.Throttle01;
        view.Inputs.Brake01 = inputs.Brake01;
        view.Inputs.Clutch01 = inputs.Clutch01;
        view.Inputs.Steering01 = inputs.Steering01;
        view.Inputs.Handbrake01 = inputs.Handbrake01;
        view.Inputs.InputHudVisible = inputs.InputHudVisible ? (byte)1 : (byte)0;
        view.Inputs.SuspensionHubVisible = inputs.SuspensionHubVisible ? (byte)1 : (byte)0;
        view.Inputs.TyresHudVisible = inputs.TyresHudVisible ? (byte)1 : (byte)0;

        FillStage(in status, inputs.SimulationRunning, ref view.Stage);
        view.Ground.SkidPointCount = inputs.SkidPointCount;
        view.Ground.RubberRevision = inputs.RubberRevision;
        view.Ground.WaterRevision = inputs.WaterRevision;
        view.Health.Faulted = inputs.Faulted ? (byte)1 : (byte)0;
        view.Health.FaultTick = inputs.Faulted ? inputs.FaultTick : 0;

        FillWheels(in presentation, in state, coordinates, inputs.WheelRadiusMeters, inputs.FrontWheelRadiusMeters, ref view);
        FillDynamics(in presentation, in state, inputs.BodyMotion, ref view.Dynamics);
        FillDamage(in presentation, inputs.DamageMaxCrushMeters, ref view.Damage);
        FillDashboard(in presentation, in status, ref view.Dashboard);
        FillPowertrain(in presentation, ref view.Powertrain);
    }

    /// <summary>Push-to-pass et hybride : tout à zéro sans bloc <c>engine.pushToPass</c> ni <c>engine.hybrid</c>.</summary>
    private static void FillPowertrain(in VehiclePresentation presentation, ref PowertrainView target)
    {
        if (presentation.Powertrain is not { } p)
        {
            target = default;
            return;
        }
        target.PushToPassPresent = p.PushToPassPresent ? (byte)1 : (byte)0;
        target.PushToPassActive = p.PushToPassActive ? (byte)1 : (byte)0;
        target.HybridPresent = p.HybridPresent ? (byte)1 : (byte)0;
        target.PushToPassRemainingSeconds = p.PushToPassRemainingSeconds;
        target.PushToPassCooldownSeconds = p.PushToPassCooldownSeconds;
        target.HybridEnergyKj = p.HybridEnergyKj;
        target.HybridEnergy01 = p.HybridEnergy01;
        target.HybridPowerKw = p.HybridPowerKw;
    }

    /// <summary>
    /// 1 si la caméra est sous l'un des passages couverts, 0 sinon : règle du shader de pluie de Godot (<c>RainParticles</c>), |avance| &lt; demi-longueur,
    /// |côté| &lt; demi-largeur et hauteur sous la sous-face, avance corrigée du biais. Repère ISO 8855 ; le côté est le produit vectoriel plan direction x décalage.
    /// </summary>
    internal static float Sheltered(IReadOnlyList<UnderpassInfo>? passes, Vector3 position)
    {
        if (passes is null) return 0f;
        for (int i = 0; i < passes.Count; i++)
        {
            UnderpassInfo pass = passes[i];
            float ox = position.X - pass.CenterMeters.X, oy = position.Y - pass.CenterMeters.Y;
            float side = oy * pass.Forward.X - ox * pass.Forward.Y;
            float along = ox * pass.Forward.X + oy * pass.Forward.Y - pass.SkewMeters * side;
            if (MathF.Abs(along) < 0.5f * pass.LengthMeters && MathF.Abs(side) < 0.5f * pass.WidthMeters
                && position.Z < pass.CenterMeters.Z + pass.CeilingMeters) return 1f;
        }
        return 0f;
    }

    private static void FillStage(in StageStatus status, bool simulationRunning, ref StageView stage)
    {
        stage.ElapsedSeconds = status.ElapsedSeconds;
        stage.DeltaSeconds = status.DeltaSeconds ?? 0.0;
        stage.BestSeconds = status.BestSeconds ?? 0.0;
        stage.Progress01 = status.Progress;
        stage.CheckpointsPassed = status.CheckpointsPassed;
        stage.CheckpointCount = status.CheckpointCount;
        stage.State = status.IsFinished ? 2 : status.IsRunning ? 1 : 0;
        stage.Flags = (byte)((status.DeltaSeconds.HasValue ? 1 : 0) | (status.BestSeconds.HasValue ? 2 : 0) | (simulationRunning ? 4 : 0));
        stage.HasDelta = status.DeltaSeconds.HasValue ? (byte)1 : (byte)0;
        stage.HasBest = status.BestSeconds.HasValue ? (byte)1 : (byte)0;
    }

    /// <summary>29 signaux du solveur ; l'hôte ajoute l'état de la spéciale et l'écart au meilleur tour, que le client écrivait avant la publication.</summary>
    private static void FillDashboard(in VehiclePresentation presentation, in StageStatus status, ref DashboardView target)
    {
        DashboardSignals signals = presentation.Dashboard;
        signals.Set((int)DashboardSignalId.StageState, status.IsFinished ? 2f : status.IsRunning ? 1f : 0f);
        if (status.DeltaSeconds is { } lapDelta) signals.Set((int)DashboardSignalId.LapDeltaSeconds, (float)lapDelta);
        ulong mask = 0;
        for (int i = 0; i < DashboardSignal.Count; i++)
        {
            bool available = signals.TryGet(i, out float value);
            target.Values[i] = value;
            if (available) mask |= 1UL << i;
        }
        target.AvailableMask = mask;
    }

    /// <summary>Pose de la caméra affichée, en repère moteur ; écrite par le module <c>camera</c>.</summary>
    internal static void FillCameraPose(in CameraPose camera, EngineCoordinates coordinates, ref CameraView target)
    {
        target.Pose.Position = coordinates.Position(camera.PositionIso);
        target.Pose.Rotation = coordinates.Rotation(camera.RotationIso);
        target.FovDegrees = camera.FovDegrees;
    }

    /// <summary>État publié de la caméra de vue (cycle des vues, siège, regard arrière, caméra libre) ; la pose est remplie par <see cref="FillCameraPose"/>.</summary>
    public static void FillCamera(CameraRig rig, EngineCoordinates coordinates, ref CameraView camera)
    {
        camera.ViewIndex = rig.ViewIndex;
        camera.SeatForwardMeters = rig.Seat.ForwardMeters;
        camera.SeatUpMeters = rig.Seat.UpMeters;
        camera.FreeActive = rig.FreeActive ? (byte)1 : (byte)0;
        camera.FreeFlying = rig.FreeFlying ? (byte)1 : (byte)0;
        camera.LookingBack = rig.IsLookingBack ? (byte)1 : (byte)0;
        camera.FreeDistanceMeters = rig.FreeDistanceMeters;
        camera.FreeElevationDegrees = rig.FreeElevationDegrees;
        camera.FreePivot = coordinates.Position(rig.FreePivotIso);
    }

    /// <summary>État publié du rejeu ; sans rejeu (<paramref name="status"/> nul), tout reste à 0.</summary>
    public static void FillReplay(in ReplayStatus? status, ref ReplayView replay)
    {
        if (status is not { } s)
        {
            replay = default;
            return;
        }
        replay.Active = 1;
        replay.UserPaused = s.UserPaused ? (byte)1 : (byte)0;
        replay.Ended = s.Ended ? (byte)1 : (byte)0;
        replay.AwaitingStart = s.AwaitingStart ? (byte)1 : (byte)0;
        replay.TimeScale = s.TimeScale;
        replay.LatestTick = s.LatestTick;
        replay.SimulationSeconds = s.SimulationSeconds;
        replay.StageProgress = s.StageProgress;
    }

    private static void FillWheels(in VehiclePresentation presentation, in VehicleState state, EngineCoordinates coordinates,
        float wheelRadiusMeters, float frontWheelRadiusMeters, ref FrameView view)
    {
        // Vitesse de rotation mesurée ; sinon vitesse avant de la caisse sur le rayon de roue de chaque essieu (avant 0 = même rayon).
        Vector4 wheelSpeeds;
        if (presentation.WheelSpeedsRadPerSec is { } measured) wheelSpeeds = measured;
        else
        {
            float forwardSpeed = Vector3.Transform(state.LinearVelocityMps, Quaternion.Inverse(state.Orientation)).X;
            float rear = wheelRadiusMeters > 0f ? forwardSpeed / wheelRadiusMeters : 0f;
            float front = frontWheelRadiusMeters > 0f ? forwardSpeed / frontWheelRadiusMeters : rear;
            wheelSpeeds = new Vector4(front, front, rear, rear);
        }
        Vector4 camber = presentation.WheelCamberAnglesRad ?? default;
        Vector4 steering = presentation.WheelSteeringAnglesRad ?? default;
        bool hasSteering = presentation.WheelSteeringAnglesRad.HasValue;
        float road = presentation.RoadWheelAngleRad ?? 0f;
        Vector4 compression = presentation.CompressionMeters ?? default;
        bool hasHub = presentation.SuspensionHub.HasValue;
        SuspensionHubSnapshot hub = presentation.SuspensionHub ?? default;

        for (int i = 0; i < 4; i++)
        {
            float steer = hasSteering ? steering[i] : i < 2 ? road : 0f;
            ref WheelView wheel = ref view.Wheels[i];
            Vector3 hubIso = state.PositionMeters;
            if (hasHub) hubIso += Vector3.Transform(hub.Wheels[i].WheelCenter, state.Orientation);
            Quaternion rotationIso = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, steer), state.Orientation);
            wheel.Hub.Position = coordinates.Position(hubIso);
            wheel.Hub.Rotation = coordinates.Rotation(rotationIso);
            wheel.SteerRadians = steer;
            wheel.SuspensionMeters = compression[i];
            wheel.AngularSpeedRadPerSec = wheelSpeeds[i];
            wheel.CamberRad = camber[i] * (i % 2 == 0 ? -1f : 1f);
        }
    }

    private static void FillDynamics(in VehiclePresentation presentation, in VehicleState state, VehicleBodyMotion? motion, ref DynamicsView dynamics)
    {
        dynamics.CenterOfMassFromAxleMidpoint = presentation.CenterOfMassFromAxleMidpointMeters;
        dynamics.BackfireActive = presentation.BackfireActive is true ? (byte)1 : (byte)0;
        dynamics.BrakeLightOn = presentation.BrakeLightOn is true ? (byte)1 : (byte)0;
        dynamics.HasWheelSpeeds = presentation.WheelSpeedsRadPerSec.HasValue ? (byte)1 : (byte)0;
        if (motion is not null)
        {
            dynamics.Motion.SpecificForce = motion.SpecificForce;
            dynamics.Motion.Velocity = motion.Velocity;
            dynamics.Motion.IsValid = motion.IsValid ? (byte)1 : (byte)0;
        }

        ref SuspensionHubView target = ref dynamics.Hub;
        target.OrientationIso = state.Orientation;
        if (presentation.SuspensionHub is not { } hub) { target.Present = 0; return; }
        target.Present = 1;
        target.WheelRadiusMeters = hub.WheelRadiusMeters;
        target.TireHalfWidthMeters = hub.TireHalfWidthMeters;
        for (int i = 0; i < 4; i++)
        {
            ref readonly SuspensionHubWheel source = ref hub.Wheels[i];
            ref SuspensionHubWheelView wheel = ref target.Wheels[i];
            wheel.Guided = source.Guided ? (byte)1 : (byte)0;
            wheel.WheelCenter = source.WheelCenter; wheel.Contact = source.Contact; wheel.WheelAxis = source.WheelAxis;
            wheel.UpperInner0 = source.UpperInner0; wheel.UpperInner1 = source.UpperInner1; wheel.UpperOuter = source.UpperOuter;
            wheel.LowerInner0 = source.LowerInner0; wheel.LowerInner1 = source.LowerInner1; wheel.LowerOuter = source.LowerOuter;
            wheel.TieRodInner = source.TieRodInner; wheel.TieRodOuter = source.TieRodOuter;
            wheel.SpringInner = source.SpringInner; wheel.SpringOuter = source.SpringOuter;
            wheel.RollCenterHeightMeters = source.RollCenterHeightMeters;
            wheel.Compression01 = source.Compression01;
        }
    }

    /// <summary>Bloc des pneus, écrit par le module <c>tyres</c> ; <paramref name="tires"/> nul : pas de déformation.</summary>
    internal static void FillTyres(in VehiclePresentation presentation, EngineCoordinates coordinates, TyresPublisher? tires, float dt, ref TyresView target)
    {
        byte presence = 0;
        target.TemperatureC = presentation.TireTemperatureC ?? default;
        target.PressureBar = presentation.TirePressureBar ?? default;
        target.Wear01 = presentation.TireWear01 ?? default;
        target.BrakeDiscTemperatureC = presentation.BrakeDiscTemperatureC ?? default;
        target.FlatSpotDepthMm = presentation.TireFlatSpotDepthMm ?? default;
        if (presentation.TireTemperatureC.HasValue) presence |= 1 << 0;
        if (presentation.TirePressureBar.HasValue) presence |= 1 << 1;
        if (presentation.TireWear01.HasValue) presence |= 1 << 2;
        if (presentation.BrakeDiscTemperatureC.HasValue) presence |= 1 << 3;
        if (presentation.TireFlatSpotDepthMm.HasValue) presence |= 1 << 5;

        Span<Vector2> cells = target.Cells;
        if (presentation.HasTireSpatialCells)
        {
            presence |= 1 << 4;
            for (int i = 0; i < cells.Length; i++) cells[i] = presentation.TireCells[i];
            // Fenêtre absente : NaN, que le HUD traite comme une fenêtre invalide.
            target.OptimalTemperatureC = presentation.TireOptimalTemperatureC ?? new Vector4(float.NaN);
        }
        else
        {
            cells.Clear();
            target.OptimalTemperatureC = default;
        }

        if (tires is not null)
        {
            presence |= 1 << 6;
            tires.Fill(in presentation, dt, ref target.Shapes);
        }

        if (presentation.TireEmissions is { } emissions)
        {
            presence |= 1 << 7;
            WriteEmission(emissions.FrontLeft, coordinates, ref target.Emissions[0]);
            WriteEmission(emissions.FrontRight, coordinates, ref target.Emissions[1]);
            WriteEmission(emissions.RearLeft, coordinates, ref target.Emissions[2]);
            WriteEmission(emissions.RearRight, coordinates, ref target.Emissions[3]);
        }
        target.Presence = presence;
        target.AeroCount = presentation.ActiveAero.Count;
        target.AeroOpenings = presentation.ActiveAero.Openings;
    }

    private static void WriteEmission(TireEmission source, EngineCoordinates coordinates, ref TireEmissionView target)
    {
        target.RubberSmokeKg = source.RubberSmokeKg;
        target.SteamKg = source.SteamKg;
        target.WaterSprayKg = source.WaterSprayKg;
        target.SoilDustKg = source.SoilDustKg;
        target.SoilDebrisKg = source.SoilDebrisKg;
        target.EjectionVelocity = coordinates.Direction(source.EjectionVelocityMps);
        target.Surface = (int)source.Surface;
    }

    /// <summary>Balais d'essuie-glace, écrits par le module <c>wipers</c>.</summary>
    internal static void FillWipers(in VehiclePresentation presentation, ref WipersView target)
    {
        if (presentation.Wipers is not { } wipers) { target = default; return; }
        target.BladeCount = wipers.BladeCount;
        target.YawRad = wipers.YawRad;
        target.DriveAnglesRad = wipers.DriveAnglesRad;
        target.LiftRad = wipers.LiftRad;
    }

    private static void FillDamage(in VehiclePresentation presentation, IReadOnlyList<float>? maxCrushMeters, ref DamageView target)
    {
        DamageState damage = presentation.Damage ?? DamageState.Intact;
        for (int z = 0; z < DamageZoneValues.Length; z++) target.CrushMeters[z] = damage.CrushMeters[z];
        target.EngineDamage01 = damage.EngineDamage01;
        target.CoolantFraction01 = damage.CoolantFraction01;
        target.RackOffsetRad = damage.RackOffsetRad;
        target.BrokenWheelMask = damage.BrokenWheelMask;
        target.SplitterDetached = damage.SplitterDetached ? (byte)1 : (byte)0;
        target.WingDetached = damage.WingDetached ? (byte)1 : (byte)0;
        target.EngineSeized = damage.EngineSeized ? (byte)1 : (byte)0;
        for (int z = 0; z < DamageZoneValues.Length; z++)
            target.ZoneWeight01[z] = maxCrushMeters is null ? 0f
                : Math.Clamp(damage.CrushMeters[z] / MathF.Max(maxCrushMeters[z], 1e-4f), 0f, 1f);
        target.DamageWarning = presentation.Dashboard.TryGet(DashboardSignal.DamageWarning, out float warning) && warning >= 0.5f ? (byte)1 : (byte)0;
    }
}
