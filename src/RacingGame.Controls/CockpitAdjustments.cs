using RacingGame.Physics.Contracts;

namespace RacingGame.Controls;

/// <summary>Result of one cockpit step: the settings after it, the message to announce, and whether anything was adjustable.</summary>
public readonly record struct CockpitStep(VehicleUserSettings Settings, string Message, bool Changed);

/// <summary>Pure rules of the cockpit and seat adjustments; no state, no event.</summary>
public static class CockpitAdjustments
{
    /// <summary>Selection sent to the solver: stored choices bounded by the vehicle's own limits.</summary>
    public static CockpitSelection Selection(CockpitSpecs? cockpit, VehicleUserSettings stored)
    {
        CockpitSelection selection = default;
        if (cockpit?.Abs is { } abs && stored.AbsLevel is { } absLevel) selection.AbsLevel = abs.Clamp(absLevel);
        if (cockpit?.TractionControl is { } tc && stored.TcLevel is { } tcLevel) selection.TcLevel = tc.Clamp(tcLevel);
        if (cockpit?.BrakeBias is { } bias && stored.BrakeBiasOffsetPercent is { } offset)
            selection.BrakeBiasOffsetPercent = bias.Clamp(offset);
        if (cockpit?.ThrottleShape is { } shape && stored.ThrottleLevel is { } throttleLevel)
            selection.ThrottleLevel = shape.Clamp(throttleLevel);
        if (cockpit?.EngineMaps is { Length: > 0 } maps && stored.EngineMap is { } map)
            selection.EngineMap = Math.Clamp(map, 0, maps.Length - 1);
        return selection;
    }

    /// <summary>One ABS, TC, brake bias, throttle map or engine map step. Not adjustable on this vehicle: unchanged settings and a message saying so.</summary>
    public static CockpitStep Adjust(CockpitSpecs? cockpit, VehicleUserSettings current, ControlActionKind kind,
        float defaultFrontBrakePercent)
    {
        switch (kind)
        {
            case ControlActionKind.AbsIncrease or ControlActionKind.AbsDecrease:
                return SetAbs(cockpit, current, (current.AbsLevel ?? cockpit?.Abs?.DefaultLevel ?? 0) + (kind == ControlActionKind.AbsIncrease ? 1 : -1));
            case ControlActionKind.TcIncrease or ControlActionKind.TcDecrease:
                return SetTc(cockpit, current, (current.TcLevel ?? cockpit?.TractionControl?.DefaultLevel ?? 0) + (kind == ControlActionKind.TcIncrease ? 1 : -1));
            case ControlActionKind.BrakeBiasForward or ControlActionKind.BrakeBiasRearward:
                float step = cockpit?.BrakeBias?.StepPercent ?? 0f;
                return SetBrakeBias(cockpit, current, (current.BrakeBiasOffsetPercent ?? 0f) + (kind == ControlActionKind.BrakeBiasForward ? step : -step),
                    defaultFrontBrakePercent);
            case ControlActionKind.ThrottleShapeIncrease or ControlActionKind.ThrottleShapeDecrease:
                return SetThrottle(cockpit, current, (current.ThrottleLevel ?? cockpit?.ThrottleShape?.DefaultLevel ?? 0)
                    + (kind == ControlActionKind.ThrottleShapeIncrease ? 1 : -1));
            default:
                if (cockpit?.EngineMaps is not { Length: > 1 } maps) return Fixed(current, "Cartographie moteur non réglable sur ce véhicule");
                int index = Math.Clamp(current.EngineMap ?? cockpit.DefaultEngineMap, 0, maps.Length - 1);
                return SetEngineMap(cockpit, current, (index + (kind == ControlActionKind.EngineMapNext ? 1 : maps.Length - 1)) % maps.Length);
        }
    }

    /// <summary>Sets the ABS level (bounded by the vehicle's levels); the default level is stored as null.</summary>
    public static CockpitStep SetAbs(CockpitSpecs? cockpit, VehicleUserSettings current, int level)
    {
        if (cockpit?.Abs is not { } abs) return Fixed(current, "ABS non réglable sur ce véhicule");
        int absLevel = abs.Clamp(level);
        return new((current with { AbsLevel = absLevel == abs.DefaultLevel ? null : absLevel }).Normalized(),
            absLevel == 0 ? "ABS coupé" : $"ABS {absLevel}", true);
    }

    public static CockpitStep SetTc(CockpitSpecs? cockpit, VehicleUserSettings current, int level)
    {
        if (cockpit?.TractionControl is not { } tc) return Fixed(current, "Antipatinage non réglable sur ce véhicule");
        int tcLevel = tc.Clamp(level);
        return new((current with { TcLevel = tcLevel == tc.DefaultLevel ? null : tcLevel }).Normalized(),
            tcLevel == 0 ? "Antipatinage coupé" : $"Antipatinage {tcLevel}", true);
    }

    /// <summary>Sets the front brake share offset; rounding to the step keeps repeated presses from drifting.</summary>
    public static CockpitStep SetBrakeBias(CockpitSpecs? cockpit, VehicleUserSettings current, float offsetPercent, float defaultFrontBrakePercent)
    {
        if (cockpit?.BrakeBias is not { } bias) return Fixed(current, "Répartition de freinage non réglable sur ce véhicule");
        float offset = bias.Clamp(MathF.Round(offsetPercent / bias.StepPercent) * bias.StepPercent);
        return new((current with { BrakeBiasOffsetPercent = MathF.Abs(offset) < 1e-4f ? null : offset }).Normalized(),
            $"Répartition {defaultFrontBrakePercent + offset:0.0} % AV", true);
    }

    public static CockpitStep SetThrottle(CockpitSpecs? cockpit, VehicleUserSettings current, int level)
    {
        if (cockpit?.ThrottleShape is not { } shape) return Fixed(current, "Cartographie de pédale non réglable sur ce véhicule");
        int throttleLevel = shape.Clamp(level);
        return new((current with { ThrottleLevel = throttleLevel == shape.DefaultLevel ? null : throttleLevel }).Normalized(),
            $"Pédale THR {throttleLevel}", true);
    }

    public static CockpitStep SetEngineMap(CockpitSpecs? cockpit, VehicleUserSettings current, int index)
    {
        if (cockpit?.EngineMaps is not { Length: > 1 } maps) return Fixed(current, "Cartographie moteur non réglable sur ce véhicule");
        index = Math.Clamp(index, 0, maps.Length - 1);
        return new((current with { EngineMap = index == cockpit.DefaultEngineMap ? null : index }).Normalized(),
            maps[index].Name.Length > 0 ? $"Cartographie {index + 1} · {maps[index].Name}" : $"Cartographie {index + 1}", true);
    }

    private static CockpitStep Fixed(VehicleUserSettings current, string message) => new(current, message, false);

    /// <summary>One seat step, rounded; <see cref="ControlActionKind.SeatReset"/> (or any other kind) gives the default seat.</summary>
    public static (SeatAdjustment Seat, string Message) AdjustSeat(SeatAdjustment seat, ControlActionKind kind)
    {
        string message;
        switch (kind)
        {
            case ControlActionKind.SeatForward or ControlActionKind.SeatBackward:
                seat = seat with { ForwardMeters = seat.ForwardMeters
                    + (kind == ControlActionKind.SeatForward ? 1 : -1) * SeatAdjustment.ForwardStepMeters };
                seat = seat.Clamped();
                message = $"Siège  {seat.ForwardMeters * 100f:+0.0;-0.0;0.0} cm";
                break;
            case ControlActionKind.SeatUp or ControlActionKind.SeatDown:
                seat = seat with { UpMeters = seat.UpMeters
                    + (kind == ControlActionKind.SeatUp ? 1 : -1) * SeatAdjustment.UpStepMeters };
                seat = seat.Clamped();
                message = $"Hauteur  {seat.UpMeters * 100f:+0.0;-0.0;0.0} cm";
                break;
            case ControlActionKind.SeatPitchUp or ControlActionKind.SeatPitchDown:
                seat = seat with { PitchDegrees = seat.PitchDegrees
                    + (kind == ControlActionKind.SeatPitchUp ? 1 : -1) * SeatAdjustment.PitchStepDegrees };
                seat = seat.Clamped();
                message = $"Regard  {seat.PitchDegrees:+0.0;-0.0;0.0}°";
                break;
            default:
                seat = default;
                message = "Siège réinitialisé";
                break;
        }
        // Rounding keeps repeated half-centimetre steps from drifting away from zero.
        return (new(MathF.Round(seat.ForwardMeters, 4), MathF.Round(seat.UpMeters, 4), MathF.Round(seat.PitchDegrees, 3)), message);
    }
}
