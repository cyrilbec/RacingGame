using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>Damage computation level (docs/degats.md). <see cref="Off"/> never calls the damage model.</summary>
public enum DamageMode : byte { Off, VisualOnly, Full }

/// <summary>Body zone a collision sphere belongs to; ground probes are always <see cref="Floor"/>.</summary>
public enum DamageZone : byte { Front, FrontLeft, FrontRight, Left, Right, RearLeft, RearRight, Rear, Floor, Roof }

/// <summary>Automatic zone attribution for a collision sphere that has no <c>damageZone</c> field.</summary>
public static class DamageZoneRules
{
    /// <summary>Centers at least this far from the axle midpoint (m) along X belong to a front or rear zone.</summary>
    public const float EndDistanceMeters = 1f;
    /// <summary>End spheres at least this far from the centre line (m) belong to a corner zone.</summary>
    public const float CornerOffsetMeters = 0.3f;
    /// <summary>Remaining spheres at least this far from the centre line (m) belong to a side zone.</summary>
    public const float SideOffsetMeters = 0.6f;
    /// <summary>Remaining central spheres at least this high (m) belong to the roof, the others to the floor.</summary>
    public const float RoofHeightMeters = 0.8f;

    /// <summary>Zone of a sphere centre (X forward, Y left, Z up, axle midpoint on the ground).</summary>
    public static DamageZone FromCenter(Vector3 center)
    {
        bool left = center.Y > 0f;
        if (MathF.Abs(center.X) >= EndDistanceMeters)
        {
            bool front = center.X > 0f;
            if (MathF.Abs(center.Y) >= CornerOffsetMeters)
                return front ? (left ? DamageZone.FrontLeft : DamageZone.FrontRight)
                    : (left ? DamageZone.RearLeft : DamageZone.RearRight);
            return front ? DamageZone.Front : DamageZone.Rear;
        }
        if (MathF.Abs(center.Y) >= SideOffsetMeters) return left ? DamageZone.Left : DamageZone.Right;
        return center.Z >= RoofHeightMeters ? DamageZone.Roof : DamageZone.Floor;
    }
}

/// <summary>Crush law of one body zone (contrat-specs.md).</summary>
public sealed record DamageZoneSpec
{
    /// <summary>Energy an event absorbs elastically before any permanent crush, in joules.</summary>
    public float ElasticEnergyJ { get; init; } = 1000f;
    /// <summary>Crushing force once the elastic energy is exceeded, in newtons.</summary>
    public float PlateauForceN { get; init; } = 200000f;
    /// <summary>Largest cumulated crush of the zone, in metres.</summary>
    public float MaxCrushMeters { get; init; } = 0.4f;

    internal bool IsValid => ElasticEnergyJ >= 0f && float.IsFinite(ElasticEnergyJ) && PlateauForceN > 0f &&
        float.IsFinite(PlateauForceN) && MaxCrushMeters > 0f && float.IsFinite(MaxCrushMeters);
}

public sealed record DamageWheelSpecs
{
    public float BendImpulseNs { get; init; } = 900f;
    public float BreakImpulseNs { get; init; } = 2500f;
    public float BendLoadN { get; init; } = 30000f;
    public float BreakLoadN { get; init; } = 45000f;
    public float ToePerNsRad { get; init; } = 0.00002f;
    public float CamberPerNsRad { get; init; } = 0.00001f;
    public float BrokenToeRad { get; init; } = 0.12f;
    public float BrokenCamberRad { get; init; } = -0.08f;
    public float RackOffsetPerNsRad { get; init; } = 0.00001f;
    public float MaxRackOffsetRad { get; init; } = 0.05f;
    public float SlowLeakLoadN { get; init; } = 38000f;
    public float BurstLoadN { get; init; } = 50000f;
    public float SlowLeakBarPerSecond { get; init; } = 0.05f;
    public float BurstBarPerSecond { get; init; } = 1.5f;

    internal bool IsValid => BendImpulseNs > 0f && BreakImpulseNs >= BendImpulseNs && BendLoadN > 0f &&
        BreakLoadN >= BendLoadN && ToePerNsRad >= 0f && CamberPerNsRad >= 0f && MaxRackOffsetRad >= 0f &&
        SlowLeakLoadN > 0f && BurstLoadN >= SlowLeakLoadN && SlowLeakBarPerSecond >= 0f && BurstBarPerSecond >= 0f &&
        float.IsFinite(BrokenToeRad) && float.IsFinite(BrokenCamberRad);
}

public sealed record DamageAeroSpecs
{
    public float SplitterCrushMeters { get; init; } = 0.10f;
    public float SplitterDetachEnergyJ { get; init; } = 8000f;
    public float FrontDownforceLossDetached { get; init; } = 0.45f;
    public float FrontBalanceShiftDetached { get; init; } = -0.06f;
    public float WingCrushMeters { get; init; } = 0.08f;
    public float WingDetachEnergyJ { get; init; } = 6000f;
    public float RearDownforceLossDetached { get; init; } = 0.55f;
    public float DragChangeDetached { get; init; } = -0.08f;

    internal bool IsValid => SplitterCrushMeters > 0f && SplitterDetachEnergyJ > 0f && WingCrushMeters > 0f &&
        WingDetachEnergyJ > 0f && FrontDownforceLossDetached is >= 0f and <= 1f &&
        RearDownforceLossDetached is >= 0f and <= 1f && float.IsFinite(FrontBalanceShiftDetached) &&
        float.IsFinite(DragChangeDetached);
}

public sealed record DamageCoolingSpecs
{
    public DamageZone RadiatorZone { get; init; } = DamageZone.Front;
    public float EfficiencyLossPerMeter { get; init; } = 3f;
    public float LeakCrushMeters { get; init; } = 0.12f;
    public float CoolantLossPerSecond { get; init; } = 0.01f;

    internal bool IsValid => EfficiencyLossPerMeter >= 0f && LeakCrushMeters > 0f && CoolantLossPerSecond >= 0f &&
        Enum.IsDefined(RadiatorZone);
}

public sealed record DamageEngineSpecs
{
    public float OverheatWaterC { get; init; } = 125f;
    public float OverheatOilC { get; init; } = 155f;
    public float OverheatDamagePerCSecond { get; init; } = 0.0005f;
    public float OverrevRpm { get; init; } = 9700f;
    public float OverrevDamagePerRpm2Second { get; init; } = 4e-7f;
    public float InstantFailureRpm { get; init; } = 11000f;
    public float TorqueLossAtFullDamage { get; init; } = 0.6f;

    internal bool IsValid => OverheatWaterC > 0f && OverheatOilC > 0f && OverheatDamagePerCSecond >= 0f &&
        OverrevRpm > 0f && OverrevDamagePerRpm2Second >= 0f && InstantFailureRpm >= OverrevRpm &&
        TorqueLossAtFullDamage is >= 0f and <= 1f;
}

/// <summary>
/// Optional <c>physics.damage</c> section. A vehicle without it takes no damage whatever the mode.
/// Every default below is the single definition of the value (Porsche 992 GT3 R initial values).
/// </summary>
public sealed record DamageSpecs
{
    /// <summary>Contacts of a zone closer than this belong to the same event, in seconds.</summary>
    public float EventGapSeconds { get; init; } = 0.05f;

    /// <summary>Crush laws by zone name (camelCase of <see cref="DamageZone"/>); a missing zone uses <see cref="DamageZoneSpec"/> defaults.</summary>
    public Dictionary<string, DamageZoneSpec> Zones { get; init; } = DefaultZones();
    public DamageWheelSpecs Wheels { get; init; } = new();
    public DamageAeroSpecs Aero { get; init; } = new();
    public DamageCoolingSpecs Cooling { get; init; } = new();
    public DamageEngineSpecs Engine { get; init; } = new();

    /// <summary>Camel-case name of a zone, as written in the manifest.</summary>
    public static string ZoneName(DamageZone zone) => char.ToLowerInvariant(zone.ToString()[0]) + zone.ToString()[1..];

    /// <summary>Crush law of a zone.</summary>
    public DamageZoneSpec Zone(DamageZone zone) =>
        Zones.TryGetValue(ZoneName(zone), out DamageZoneSpec? spec) ? spec : new DamageZoneSpec();

    private static Dictionary<string, DamageZoneSpec> DefaultZones() => new()
    {
        ["front"] = new() { ElasticEnergyJ = 1200, PlateauForceN = 250000, MaxCrushMeters = 0.60f },
        ["frontLeft"] = new() { ElasticEnergyJ = 1000, PlateauForceN = 200000, MaxCrushMeters = 0.45f },
        ["frontRight"] = new() { ElasticEnergyJ = 1000, PlateauForceN = 200000, MaxCrushMeters = 0.45f },
        ["left"] = new() { ElasticEnergyJ = 600, PlateauForceN = 150000, MaxCrushMeters = 0.20f },
        ["right"] = new() { ElasticEnergyJ = 600, PlateauForceN = 150000, MaxCrushMeters = 0.20f },
        ["rearLeft"] = new() { ElasticEnergyJ = 1000, PlateauForceN = 200000, MaxCrushMeters = 0.45f },
        ["rearRight"] = new() { ElasticEnergyJ = 1000, PlateauForceN = 200000, MaxCrushMeters = 0.45f },
        ["rear"] = new() { ElasticEnergyJ = 1200, PlateauForceN = 220000, MaxCrushMeters = 0.50f },
        ["floor"] = new() { ElasticEnergyJ = 6000, PlateauForceN = 400000, MaxCrushMeters = 0.05f },
        ["roof"] = new() { ElasticEnergyJ = 1500, PlateauForceN = 120000, MaxCrushMeters = 0.25f }
    };

    internal bool IsValid => EventGapSeconds is > 0f and <= 1f && Zones is not null &&
        Zones.All(pair => Enum.TryParse(pair.Key, true, out DamageZone zone) && ZoneName(zone) == pair.Key && pair.Value is { IsValid: true }) &&
        Wheels is { IsValid: true } && Aero is { IsValid: true } && Cooling is { IsValid: true } && Engine is { IsValid: true };
}
