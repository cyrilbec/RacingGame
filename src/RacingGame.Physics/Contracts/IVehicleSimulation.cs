using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Contracts;

/// <summary>Terrain and vehicle parameters installed before the simulation starts. <c>AdvancesTrackState</c> false: the solver
/// leaves the step of the shared water and its publication to another solver (opponent cars share the track of the player).
/// <c>BrushElements</c>: elements of the discretized brush (null: the full resolution, <see cref="PhysicsModelRevision.ElementCount"/>); opponents use <see cref="PhysicsModelRevision.OpponentElementCount"/> (plan 123, cost fallback).</summary>
public readonly record struct SimulationSetup(
    VehicleSpecs Specs, ITrackQuery Surface, ITrackCollisionQuery? Barriers = null,
    AtmosphereSpecs? Atmosphere = null, float? PitLimitKph = null,
    TrackRubberState? Rubber = null, TrackWaterState? Water = null,
    DamageMode Damage = DamageMode.Off, bool AdvancesTrackState = true, TireStartConditions? Tires = null,
    int? BrushElements = null);

public readonly record struct VehicleSpawn(
    Vector3 PositionMeters, Quaternion Orientation, int InitialGear = 1);

/// <summary>SI and ISO 8855 world coordinates at the nominal vehicle reference point.
/// Orientation maps vehicle coordinates into world coordinates.</summary>
public readonly record struct VehicleState(
    Vector3 PositionMeters, Quaternion Orientation, Vector3 LinearVelocityMps,
    Vector3 AngularVelocityRadPerSec, float EngineRpm, int Gear);

/// <summary>Null means unavailable. Wheel values are ordered front left, front right, rear left, rear right.</summary>
public readonly record struct VehiclePresentation(
    float? RoadWheelAngleRad = null, bool? BrakeLightOn = null, bool? BackfireActive = null,
    Vector4? WheelSpeedsRadPerSec = null, Vector4? CompressionMeters = null,
    Vector4? SlipRatio = null, Vector4? BrakeDiscTemperatureC = null,
    Vector4? TireTemperatureC = null, Vector4? TireWear01 = null, Vector4? TirePressureBar = null,
    TireSpatialCells TireCells = default, bool HasTireSpatialCells = false,
    Vector4? TireOptimalTemperatureC = null,
    Vector4? TireDeflectionMeters = null)
{
    /// <summary>Positive steers left.</summary>
    public Vector4? WheelSteeringAnglesRad { get; init; }
    /// <summary>Positive tilts the top outward on either side.</summary>
    public Vector4? WheelCamberAnglesRad { get; init; }
    public ActiveAeroState ActiveAero { get; init; }
    /// <summary>Pose of the four suspension corners (suspension hub drawing); null when the solver does not publish it.</summary>
    public SuspensionHubSnapshot? SuspensionHub { get; init; }
    /// <summary>Dashboard signals of the solver; every signal it does not provide is unavailable.</summary>
    public RacingGame.Physics.Dashboard.DashboardSignals Dashboard { get; init; }
    /// <summary>Current centre of mass from the axle midpoint; zero when the solver does not publish it (the static specs apply).</summary>
    public Vector3 CenterOfMassFromAxleMidpointMeters { get; init; }
    /// <summary>Model-independent tire geometry; null when the solver does not publish it.</summary>
    public TireDeformationSet? TireDeformations { get; init; }
    /// <summary>Depth of the flat spot of each tyre in millimetres (front left, front right, rear left, rear right); null when the solver does not publish it. Zero means no flat spot.</summary>
    public Vector4? TireFlatSpotDepthMm { get; init; }
    /// <summary>Cumulative emissions of each tyre (smoke, steam, spray, dust, debris); null when the solver does not publish them. Never interpolated: the client emits the difference between two images.</summary>
    public TireEmissionSet? TireEmissions { get; init; }
    /// <summary>Windscreen wipers of the physics session; null when the vehicle has none. Filled by the session, not by the solver.</summary>
    public RacingGame.Physics.Presentation.WiperPresentation? Wipers { get; init; }
    /// <summary>Hood camera support (tremor of the view); null when the session has none. Filled by the session, not by the solver; never read by the solver.</summary>
    public RacingGame.Physics.Presentation.HoodMountPresentation? HoodMount { get; init; }
    /// <summary>Damage state; null when the mode is Off or the vehicle has no <c>physics.damage</c> section.</summary>
    public DamageState? Damage { get; init; }
    /// <summary>Push-to-pass quota and hybrid energy; null when the vehicle has neither block.</summary>
    public PowertrainPresentation? Powertrain { get; init; }

    /// <summary>Same value in every field. The built-in equality is invalid on the inline arrays this type holds, so the generated
    /// equality delegates here.</summary>
    public readonly bool SameAs(in VehiclePresentation other) =>
        RoadWheelAngleRad == other.RoadWheelAngleRad && BrakeLightOn == other.BrakeLightOn &&
        BackfireActive == other.BackfireActive && WheelSpeedsRadPerSec == other.WheelSpeedsRadPerSec &&
        CompressionMeters == other.CompressionMeters && SlipRatio == other.SlipRatio &&
        BrakeDiscTemperatureC == other.BrakeDiscTemperatureC && TireTemperatureC == other.TireTemperatureC &&
        TireWear01 == other.TireWear01 && TirePressureBar == other.TirePressureBar &&
        TireCells.SameAs(other.TireCells) && HasTireSpatialCells == other.HasTireSpatialCells &&
        TireOptimalTemperatureC == other.TireOptimalTemperatureC && TireDeflectionMeters == other.TireDeflectionMeters &&
        WheelSteeringAnglesRad == other.WheelSteeringAnglesRad && WheelCamberAnglesRad == other.WheelCamberAnglesRad &&
        ActiveAero == other.ActiveAero &&
        (SuspensionHub is { } hub ? other.SuspensionHub is { } otherHub && hub.SameAs(in otherHub) : other.SuspensionHub is null) &&
        Dashboard.Equals(other.Dashboard) &&
        CenterOfMassFromAxleMidpointMeters == other.CenterOfMassFromAxleMidpointMeters &&
        TireDeformations == other.TireDeformations && TireFlatSpotDepthMm == other.TireFlatSpotDepthMm &&
        TireEmissions == other.TireEmissions && Wipers == other.Wipers && HoodMount == other.HoodMount &&
        Powertrain == other.Powertrain &&
        (Damage is { } damage ? other.Damage is { } otherDamage && damage.SameAs(in otherDamage) : other.Damage is null);

    public readonly bool Equals(VehiclePresentation other) => SameAs(in other);
    public override readonly int GetHashCode() => HashCode.Combine(RoadWheelAngleRad, WheelSpeedsRadPerSec, CompressionMeters, HasTireSpatialCells);
}

public readonly record struct VehicleFrame(VehicleState State, VehiclePresentation Presentation = default)
{
    public ForceFeedbackOutput? ForceFeedback { get; init; }
    public GearChangeTelemetry? GearChange { get; init; }

    /// <summary>Same value in every field. The built-in equality is invalid on the inline arrays of the presentation, so the
    /// generated equality delegates here.</summary>
    public readonly bool SameAs(in VehicleFrame other) =>
        State == other.State && Presentation.SameAs(other.Presentation) &&
        ForceFeedback == other.ForceFeedback && GearChange == other.GearChange;

    public readonly bool Equals(VehicleFrame other) => SameAs(in other);
    public override readonly int GetHashCode() => HashCode.Combine(State, ForceFeedback, GearChange);

    internal static VehicleFrame FromSnapshot(in VehicleRenderSnapshot state) => new(
        new VehicleState(state.PositionMeters, state.Orientation, state.LinearVelocityMps,
            state.AngularVelocityRadPerSec, state.EngineRpm, state.Gear),
        new VehiclePresentation(
            state.SteeringAngleRad, state.IsBrakeLightOn, state.IsBackfireTriggered,
            state.HasWheelAngularSpeeds ? new Vector4(state.WheelAngularSpeedFrontLeftRadPerSec,
                state.WheelAngularSpeedFrontRightRadPerSec, state.WheelAngularSpeedRearLeftRadPerSec,
                state.WheelAngularSpeedRearRightRadPerSec) : null,
            new Vector4(state.SuspensionCompressionFrontLeftMeters, state.SuspensionCompressionFrontRightMeters,
                state.SuspensionCompressionRearLeftMeters, state.SuspensionCompressionRearRightMeters),
            new Vector4(state.TireSlipRatioFrontLeft, state.TireSlipRatioFrontRight,
                state.TireSlipRatioRearLeft, state.TireSlipRatioRearRight),
            new Vector4(state.BrakeDiscTempFrontLeftC, state.BrakeDiscTempFrontRightC,
                state.BrakeDiscTempRearLeftC, state.BrakeDiscTempRearRightC),
            new Vector4(state.TireTempFrontLeftC, state.TireTempFrontRightC,
                state.TireTempRearLeftC, state.TireTempRearRightC), state.TireWear01, state.TirePressureBar,
            state.TireCells, state.HasTireSpatialCells,
                state.HasTireSpatialCells ? state.TireOptimalTemperatureC : null,
            state.HasTireDeflection ? state.TireDeflectionMeters : null)
            {
                WheelSteeringAnglesRad = state.WheelSteeringAnglesRad,
                WheelCamberAnglesRad = state.WheelCamberAnglesRad,
                ActiveAero = state.ActiveAero,
                SuspensionHub = state.HasSuspensionHub ? state.SuspensionHub : null,
                Dashboard = state.Dashboard,
                CenterOfMassFromAxleMidpointMeters = state.CenterOfMassFromAxleMidpointMeters,
                TireDeformations = state.HasTireDeformations ? state.TireDeformations : null,
                TireFlatSpotDepthMm = state.TireFlatSpotDepthMm,
                TireEmissions = state.HasTireEmissions ? state.TireEmissions : null,
                Damage = state.HasDamage ? state.Damage : null,
                Powertrain = state.Powertrain
            }){ ForceFeedback = state.ForceFeedback, GearChange = state.GearChange };
}

/// <summary>A configured solver. Reset and Step run on one owner thread and return complete value snapshots.</summary>
public interface IVehicleSimulation
{
    VehicleFrame Reset(in VehicleSpawn spawn);
    VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command);
}

/// <summary>Optional native diagnostics. External and legacy solvers need not implement it.</summary>
public interface IPhysicsTelemetrySource
{
    bool TryReadTelemetry(out PhysicsTelemetry telemetry);
}
