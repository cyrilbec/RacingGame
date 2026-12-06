using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Physics.Contracts;

/// <summary>One value per <see cref="DamageZone"/>, indexed by <c>(int)zone</c>.</summary>
[InlineArray(DamageZoneValues.Length)]
public struct DamageZoneValues
{
    public const int Length = 10;
    private float _element0;

    /// <summary>Same value in every zone; the built-in equality is invalid on an inline array.</summary>
    public readonly bool SameAs(in DamageZoneValues other) =>
        MemoryMarshal.CreateReadOnlySpan(in _element0, Length)
            .SequenceEqual(MemoryMarshal.CreateReadOnlySpan(in other._element0, Length));
}

/// <summary>
/// Published damage state. Computed at the end of step n, read during step n + 1.
/// A field without its model holds its intact value; prefer <see cref="Intact"/> over <c>default</c>.
/// </summary>
public struct DamageState
{
    /// <summary>Cumulated permanent crush of each zone, in metres.</summary>
    public DamageZoneValues CrushMeters;
    /// <summary>Energy of the last (or current) event of each zone, in joules.</summary>
    public DamageZoneValues LastEventEnergyJ;
    /// <summary>Energy absorbed by the crushable contacts since the reset, in joules.</summary>
    public float TotalAbsorbedEnergyJ;
    /// <summary>One per event that exceeded the elastic threshold of its zone.</summary>
    public int EventCount;
    public Vector4 ToeOffsetRad, CamberOffsetRad;
    public byte BrokenWheelMask;
    public float RackOffsetRad;
    public Vector4 TireLeakBarPerSecond;
    public bool SplitterDetached, WingDetached;
    /// <summary>1 = intact.</summary>
    public float FrontDownforceScale, RearDownforceScale, DragScale;
    /// <summary>1 = intact.</summary>
    public float CoolingEfficiency01, CoolantFraction01;
    public float EngineDamage01;
    public bool EngineSeized;

    /// <summary>State of a new vehicle: no crush, every factor at 1.</summary>
    public static DamageState Intact => new()
    {
        FrontDownforceScale = 1f, RearDownforceScale = 1f, DragScale = 1f,
        CoolingEfficiency01 = 1f, CoolantFraction01 = 1f
    };

    /// <summary>Same value in every field; the built-in equality is invalid because of the inline arrays.</summary>
    public readonly bool SameAs(in DamageState other) =>
        CrushMeters.SameAs(in other.CrushMeters) && LastEventEnergyJ.SameAs(in other.LastEventEnergyJ) &&
        TotalAbsorbedEnergyJ == other.TotalAbsorbedEnergyJ && EventCount == other.EventCount &&
        ToeOffsetRad == other.ToeOffsetRad && CamberOffsetRad == other.CamberOffsetRad &&
        BrokenWheelMask == other.BrokenWheelMask && RackOffsetRad == other.RackOffsetRad &&
        TireLeakBarPerSecond == other.TireLeakBarPerSecond &&
        SplitterDetached == other.SplitterDetached && WingDetached == other.WingDetached &&
        FrontDownforceScale == other.FrontDownforceScale && RearDownforceScale == other.RearDownforceScale &&
        DragScale == other.DragScale && CoolingEfficiency01 == other.CoolingEfficiency01 &&
        CoolantFraction01 == other.CoolantFraction01 && EngineDamage01 == other.EngineDamage01 &&
        EngineSeized == other.EngineSeized;
}
