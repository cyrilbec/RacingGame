using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>What a gearbox kind changes in the shift logic, as named effects. The only place that reads <see cref="GearboxKind"/>.</summary>
internal readonly record struct GearboxBehavior(
    bool AllowsManualGate,
    bool UsesSynchronizerTorque,
    bool KeepsGearEngagedDuringShift,
    bool MatchesDogDownshift,
    bool CutsTorqueAtOnce,
    bool LimitsRecoverySpeedExcess,
    float ForwardShiftTorqueScale,
    bool UsesFixedShiftClutch,
    float FixedShiftClutch)
{
    /// <summary>Behavior before <c>Configure</c>: the synchronized gearbox.</summary>
    public static GearboxBehavior Default { get; } = From(GearboxKind.Synchronized);

    public static GearboxBehavior From(GearboxKind kind) => new(
        AllowsManualGate: kind == GearboxKind.Synchronized,
        UsesSynchronizerTorque: kind == GearboxKind.Synchronized,
        KeepsGearEngagedDuringShift: kind == GearboxKind.Planetary,
        MatchesDogDownshift: kind == GearboxKind.Dog,
        CutsTorqueAtOnce: kind == GearboxKind.Dog,
        LimitsRecoverySpeedExcess: kind != GearboxKind.Planetary,
        ForwardShiftTorqueScale: kind == GearboxKind.Planetary ? .55f : 0f,
        UsesFixedShiftClutch: kind == GearboxKind.Planetary,
        FixedShiftClutch: .55f);
}
