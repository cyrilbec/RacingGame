using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>Uniform atmosphere. Wind is a velocity in world ISO 8855 coordinates.</summary>
public readonly record struct AtmosphereSpecs(float AirDensityKgPerM3, Vector3 WindVelocityMps)
{
    public static AtmosphereSpecs Standard { get; } = new(1.225f, Vector3.Zero);

    internal bool IsValid => AeroValidation.Nonnegative(AirDensityKgPerM3) &&
        float.IsFinite(WindVelocityMps.LengthSquared());
}

/// <summary>Optional multipliers for one solver step. Clean air is (1, 1).</summary>
public readonly record struct AeroWake(float DragScale, float DownforceScale, float FrontDeficit = 0f,
    float CenterDeficit = 0f, float RearDeficit = 0f)
{
    public const float MaxDeficit = .9f;
    public static AeroWake CleanAir { get; } = new(1f, 1f);

    internal bool HasDeficit => FrontDeficit > 0f || CenterDeficit > 0f || RearDeficit > 0f;
    internal bool IsValid => AeroValidation.Unit(DragScale) && AeroValidation.Unit(DownforceScale) &&
        Deficit(FrontDeficit) && Deficit(CenterDeficit) && Deficit(RearDeficit);

    private static bool Deficit(float value) => value is >= 0f and <= MaxDeficit;
}

public sealed record AerodynamicsSpec
{
    public AeroBodySpec? Body { get; init; }
    public AeroElementSpec[] Elements { get; set; } = [];
    public AeroMapSpec? AeroMap { get; init; }
    public ActiveAeroGroupSpec[] ActiveAero { get; set; } = [];
    public AeroCoolingSpec CoolingDrag { get; init; }
    public float FrontReferenceHeightMeters { get; set; } = .15f;
    public float RearReferenceHeightMeters { get; set; } = .15f;

    internal const int MaxActiveGroups = 4;

    internal bool IsValid =>
        Body is { IsValid: true } && Elements is not null &&
        ActiveAero is { Length: <= MaxActiveGroups } &&
        ActiveAero.All(group => group is { IsValid: true }) &&
        ActiveAero.Select(group => group.Id).Distinct(StringComparer.Ordinal).Count() == ActiveAero.Length &&
        Elements.All(element => element is { IsValid: true } && HasGroup(element.ActiveGroup)) &&
        (AeroMap is null || (AeroMap.IsValid && HasGroup(AeroMap.ActiveGroup))) &&
        CoolingDrag.IsValid && AeroValidation.Nonnegative(FrontReferenceHeightMeters) &&
        AeroValidation.Nonnegative(RearReferenceHeightMeters);

    private bool HasGroup(string? id) => id is null || ActiveAero.Any(group => group.Id == id);
}

public sealed record AeroBodySpec
{
    public float AreaM2 { get; init; }
    public float DragCoefficient { get; init; }
    /// <summary>Positive is lift. Element and map downforce coefficients have the opposite sign.</summary>
    public float LiftCoefficient { get; init; }
    public float[] PositionMeters { get; set; } = [];
    public float MomentReferenceLengthMeters { get; set; } = 1f;
    /// <summary>Roll, pitch and yaw damping. q × area × value × angular velocity gives N·m.</summary>
    public float[] RotationDampingMeterSeconds { get; set; } = [0f, 0f, 0f];
    public AeroBodyYawPoint[] YawPolar { get; set; } = [];
    /// <summary>Planform area for the crossflow drag in flight (m2); 0 disables it.</summary>
    public float PlanformAreaM2 { get; init; }
    /// <summary>Centroid of the planform [x, y, z] in the geometric frame; empty = <see cref="PositionMeters"/>.</summary>
    public float[] PlanformCentroidMeters { get; set; } = [];
    /// <summary>Crossflow drag coefficient (0 to 2), read only when the planform area is positive.</summary>
    public float CrossflowDragCoefficient { get; init; } = 1.15f;

    private bool IsPlanformValid => AeroValidation.Nonnegative(PlanformAreaM2) && PlanformCentroidMeters is not null &&
        (PlanformCentroidMeters.Length == 0 || AeroValidation.Vector(PlanformCentroidMeters)) &&
        (PlanformAreaM2 == 0f || CrossflowDragCoefficient is >= 0f and <= 2f);

    internal bool IsValid => AeroValidation.Positive(AreaM2) && AeroValidation.Nonnegative(DragCoefficient) && IsPlanformValid &&
        float.IsFinite(LiftCoefficient) && AeroValidation.Vector(PositionMeters) &&
        AeroValidation.Positive(MomentReferenceLengthMeters) &&
        AeroValidation.Vector(RotationDampingMeterSeconds) && RotationDampingMeterSeconds.All(AeroValidation.Nonnegative) &&
        YawPolar is not null && (YawPolar.Length == 0 ||
            (YawPolar[0].AngleDeg == -180f && YawPolar[^1].AngleDeg == 180f &&
            YawPolar[0] with { AngleDeg = 180f } == YawPolar[^1] &&
            YawPolar.All(point => point.IsValid) && AeroValidation.Increasing(YawPolar.Select(point => point.AngleDeg))));
}

public readonly record struct AeroBodyYawPoint(float AngleDeg, float DragFactor, float LiftFactor,
    float SideCoefficient, float YawMomentCoefficient)
{
    internal bool IsValid => AeroValidation.Nonnegative(DragFactor) && AeroValidation.Nonnegative(LiftFactor) &&
        float.IsFinite(SideCoefficient) && float.IsFinite(YawMomentCoefficient);
}

public abstract record AeroFlowSpec
{
    public float YawStallAngleDeg { get; init; } = 180f;
    public float YawStallTransitionDeg { get; init; } = 12f;
    public float StalledDownforceRetention { get; init; } = .25f;
    public float StallTimeSeconds { get; init; } = .012f;
    public float ReattachTimeSeconds { get; init; } = .045f;
    public float FlexRatePerKPa { get; init; }
    public float MaxFlexReduction { get; init; } = .3f;
    public string? ActiveGroup { get; init; }

    internal bool IsFlowValid => YawStallAngleDeg is > 0f and <= 180f &&
        AeroValidation.Positive(YawStallTransitionDeg) && AeroValidation.Unit(StalledDownforceRetention) &&
        AeroValidation.Positive(StallTimeSeconds) && AeroValidation.Positive(ReattachTimeSeconds) &&
        AeroValidation.Nonnegative(FlexRatePerKPa) && AeroValidation.Unit(MaxFlexReduction);
}

public enum AeroElementKind { Wing, GroundEffectSurface, Splitter, Diffuser, Airbrake }

public sealed record AeroElementSpec : AeroFlowSpec
{
    public AeroElementKind Kind { get; init; }
    public float[] PositionMeters { get; set; } = [];
    public float AreaM2 { get; init; }
    public float DragCoefficient { get; init; }
    public float DownforceCoefficient { get; init; }
    public float OptimalRideHeightMeters { get; set; } = .12f;
    public float StallRideHeightMeters { get; init; }
    public float StallTransitionMeters { get; set; } = .015f;
    public float GroundEffectFadeMeters { get; init; }
    public float GroundEffectGain { get; init; }
    public float AirborneDownforceFraction { get; set; } = 1f;
    /// <summary>Opt in for an independent device whose loads are excluded from the map.</summary>
    public bool AddWithAeroMap { get; init; }
    public float TrimScale { get; set; } = 1f;
    /// <summary>Downforce lost to a wake deficit d: the downforce is also multiplied by max(0, 1 - sensitivity * d).</summary>
    public float WakeSensitivity { get; init; }

    internal bool IsValid => IsFlowValid && Enum.IsDefined(Kind) && AeroValidation.Sensitivity(WakeSensitivity) && AeroValidation.Vector(PositionMeters) &&
        AeroValidation.Positive(AreaM2) && AeroValidation.Nonnegative(DragCoefficient) &&
        float.IsFinite(DownforceCoefficient) && AeroValidation.Nonnegative(TrimScale) &&
        AeroValidation.Nonnegative(StallRideHeightMeters) && AeroValidation.Positive(StallTransitionMeters) &&
        AeroValidation.Positive(OptimalRideHeightMeters) && AeroValidation.Nonnegative(GroundEffectFadeMeters) &&
        (GroundEffectFadeMeters == 0f || GroundEffectFadeMeters > OptimalRideHeightMeters) &&
        (StallRideHeightMeters == 0f || StallRideHeightMeters < OptimalRideHeightMeters) &&
        AeroValidation.Nonnegative(GroundEffectGain) && AeroValidation.Unit(AirborneDownforceFraction);
}

/// <summary>Incremental aero package over the body. Grid rows are front heights, columns rear heights.</summary>
public sealed record AeroMapSpec : AeroFlowSpec
{
    public float[] FrontHeightsMeters { get; set; } = [];
    public float[] RearHeightsMeters { get; set; } = [];
    public AeroMapCell[][] Cells { get; set; } = [];
    public float StallRideHeightMeters { get; init; }
    public float StallTransitionMeters { get; set; } = .015f;
    public float GroundEffectFadeStartMeters { get; set; } = .2f;
    public float GroundEffectFadeMeters { get; set; } = .65f;
    public float AirborneDownforceCoefficient { get; init; }
    public float? AirborneDragCoefficient { get; init; }
    public float RollLossPerRadian { get; init; }
    public float RollSplitPerRadian { get; init; }
    public float SteeringLossPerRadian { get; init; }
    public float RearDownforceScale { get; set; } = 1f;
    public float DragScale { get; set; } = 1f;
    public float WakeSensitivityFront { get; init; }
    public float WakeSensitivityRear { get; init; }
    /// <summary>
    /// Distance of air travelled for the downforce to follow a change of attitude, yaw or wake (m, 0 to <see cref="MaxFlowLagMeters"/>).
    /// The coefficient, the balance and the wake factors follow their steady value with a time constant L / V, not the dynamic pressure; 0 = instant.
    /// </summary>
    public float FlowLagLengthMeters { get; init; }
    public AeroMapYawPoint[] YawPolar { get; set; } = [];

    public const float MaxFlowLagMeters = 20f;

    internal bool IsValid => IsFlowValid && IsHeightAxis(FrontHeightsMeters) && IsHeightAxis(RearHeightsMeters) &&
        Cells is not null && Cells.Length == FrontHeightsMeters.Length &&
        Cells.All(row => row is not null && row.Length == RearHeightsMeters.Length && row.All(cell => cell.IsValid)) &&
        AeroValidation.Nonnegative(StallRideHeightMeters) && AeroValidation.Positive(StallTransitionMeters) &&
        AeroValidation.Nonnegative(GroundEffectFadeStartMeters) && AeroValidation.Positive(GroundEffectFadeMeters) &&
        GroundEffectFadeMeters > GroundEffectFadeStartMeters && AeroValidation.Nonnegative(AirborneDownforceCoefficient) &&
        (AirborneDragCoefficient is null || AeroValidation.Nonnegative(AirborneDragCoefficient.Value)) &&
        AeroValidation.Nonnegative(RollLossPerRadian) && AeroValidation.Nonnegative(RollSplitPerRadian) &&
        AeroValidation.Nonnegative(SteeringLossPerRadian) && AeroValidation.Nonnegative(RearDownforceScale) &&
        AeroValidation.Nonnegative(DragScale) && AeroValidation.Sensitivity(WakeSensitivityFront) &&
        AeroValidation.Sensitivity(WakeSensitivityRear) && FlowLagLengthMeters is >= 0f and <= MaxFlowLagMeters &&
        YawPolar is not null && (YawPolar.Length == 0 ||
            (YawPolar[0].AngleDeg == 0f && YawPolar[^1].AngleDeg == 180f &&
            YawPolar.All(point => point.IsValid) && AeroValidation.Increasing(YawPolar.Select(point => point.AngleDeg))));

    private static bool IsHeightAxis(float[]? axis) => axis is { Length: >= 2 } &&
        axis.All(AeroValidation.Nonnegative) && AeroValidation.Increasing(axis);
}

public readonly record struct AeroMapCell(float DownforceCoefficient, float DragCoefficient, float FrontBalance)
{
    internal bool IsValid => AeroValidation.Nonnegative(DownforceCoefficient) &&
        AeroValidation.Nonnegative(DragCoefficient) && AeroValidation.Unit(FrontBalance);

    internal static AeroMapCell Lerp(in AeroMapCell left, in AeroMapCell right, float t) => new(
        float.Lerp(left.DownforceCoefficient, right.DownforceCoefficient, t),
        float.Lerp(left.DragCoefficient, right.DragCoefficient, t),
        float.Lerp(left.FrontBalance, right.FrontBalance, t));
}

public readonly record struct AeroMapYawPoint(float AngleDeg, float DownforceRetention, float FrontBalanceOffset)
{
    internal bool IsValid => AeroValidation.Unit(DownforceRetention) &&
        FrontBalanceOffset is >= -1f and <= 1f;
}

public readonly record struct AeroCoolingSpec(float DuctOpening, float DragCoefficient, float FrontBalanceOffset)
{
    internal bool IsValid => AeroValidation.Unit(DuctOpening) && AeroValidation.Nonnegative(DragCoefficient) &&
        FrontBalanceOffset is >= -1f and <= 1f;
}

public enum AeroActivation { Driver, Brake, Automatic }

public sealed record ActiveAeroGroupSpec
{
    public string Id { get; set; } = "";
    public AeroActivation Activation { get; init; }
    public float SlewTimeSeconds { get; set; } = .18f;
    public float DragMultiplier { get; set; } = 1f;
    public float DownforceMultiplier { get; set; } = 1f;
    public float MinSpeedMps { get; init; }
    public float MaxLateralAccelerationMps2 { get; set; } = 999f;
    public float BrakeThreshold { get; set; } = .04f;
    public float MinThrottle { get; init; }

    internal bool IsValid => !string.IsNullOrWhiteSpace(Id) && Enum.IsDefined(Activation) &&
        AeroValidation.Positive(SlewTimeSeconds) && AeroValidation.Nonnegative(DragMultiplier) &&
        AeroValidation.Nonnegative(DownforceMultiplier) && AeroValidation.Nonnegative(MinSpeedMps) &&
        AeroValidation.Positive(MaxLateralAccelerationMps2) && BrakeThreshold is > 0f and <= 1f &&
        AeroValidation.Unit(MinThrottle);
}

internal static class AeroValidation
{
    internal static bool Unit(float value) => value is >= 0f and <= 1f;
    internal static bool Sensitivity(float value) => value is >= 0f and <= 20f;
    internal static bool Positive(float value) => value > 0f && float.IsFinite(value);
    internal static bool Nonnegative(float value) => value >= 0f && float.IsFinite(value);
    internal static bool Vector(float[]? value) => value is { Length: 3 } && value.All(float.IsFinite);

    internal static bool Increasing(IEnumerable<float> values)
    {
        float previous = float.NegativeInfinity;
        foreach (float value in values)
        {
            if (!(value > previous) || !float.IsFinite(value)) return false;
            previous = value;
        }
        return true;
    }
}
