using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary>Cockpit settings: ABS and TC levels, brake bias and engine map, resolved from the driver's selection.</summary>
public sealed partial class VehicleSimulator
{
    /// <summary>ABS level in use: 0 off, otherwise 1..levels. Null when the vehicle's ABS is fixed or absent.</summary>
    private int? AbsLevel => _specs.Cockpit?.Abs is { } levels && _specs.Abs is not null
        ? levels.Clamp(_inputs.Cockpit.AbsLevel ?? levels.DefaultLevel) : null;

    private int? TcLevel => _specs.Cockpit?.TractionControl is { } levels && _specs.TractionControl is not null
        ? levels.Clamp(_inputs.Cockpit.TcLevel ?? levels.DefaultLevel) : null;

    /// <summary>Front brake share offset from the default, in percentage points; zero when the balance is fixed.</summary>
    private float BrakeBiasOffsetPercent => _specs.Cockpit?.BrakeBias is { } bias
        ? bias.Clamp(_inputs.Cockpit.BrakeBiasOffsetPercent ?? 0f) : 0f;

    private int? EngineMapIndex => _specs.Cockpit?.EngineMaps is { Length: > 0 } maps
        ? Math.Clamp(_inputs.Cockpit.EngineMap ?? _specs.Cockpit.DefaultEngineMap, 0, maps.Length - 1) : null;

    private EngineMapSpecs? EngineMap => EngineMapIndex is { } index ? _specs.Cockpit!.EngineMaps![index] : null;

    private int? ThrottleLevel => _specs.Cockpit?.ThrottleShape is { } shape
        ? shape.Clamp(_inputs.Cockpit.ThrottleLevel ?? shape.DefaultLevel) : null;

    /// <summary>Pedal travel turned into throttle demand by the selected throttle shape (identity without the setting).</summary>
    private float ShapedThrottle(float pedal) => ThrottleLevel is { } level ? _specs.Cockpit!.ThrottleShape!.Shape(pedal, level) : pedal;

    /// <summary>Front share of the total brake torque at a zero offset.</summary>
    private float DefaultFrontBrakeShare()
    {
        float front = _specs.EffectiveFrontBrakeTorqueNm, rear = _specs.EffectiveRearBrakeTorqueNm;
        return front / (front + rear);
    }

    private float FrontBrakeShare() => Math.Clamp(DefaultFrontBrakeShare() + BrakeBiasOffsetPercent * 0.01f, 0.05f, 0.95f);
}
