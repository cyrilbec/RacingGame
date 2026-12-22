using RacingGame.Physics.Contracts;

namespace RacingGame.AI.Limit;

/// <summary>Gear choice of the driver at the limit: up near the redline, down as soon as the lower gear stays under it, with a gap so that a shift is not undone at once.</summary>
public struct GearSelector
{
    private const float UpShare = .97f, DownShare = .88f, CooldownSeconds = .12f;
    private float _cooldown;

    public int Gear { get; private set; }

    public static GearSelector First => new() { Gear = 1 };

    public int Update(float dt, float speed, float engineRpm, float drivenRadius, in VehicleSpecs specs)
    {
        _cooldown = MathF.Max(0f, _cooldown - dt);
        if (_cooldown > 0f) return Gear;
        float[] ratios = specs.ForwardGearRatios!;
        float redline = specs.EngineRedlineRpm, shaft = speed / drivenRadius * 60f / MathF.Tau * specs.FinalDriveRatio;
        // The road speed gives the engine speed of every gear; the engine itself says when the driven wheels turn a little faster.
        float now = shaft * ratios[Gear - 1];
        if (Gear < ratios.Length && MathF.Max(now, speed > 15f ? MathF.Min(engineRpm, now * 1.08f) : 0f) > redline * UpShare) Gear++;
        else if (Gear > 1 && shaft * ratios[Gear - 2] < redline * DownShare) Gear--;
        else return Gear;
        _cooldown = CooldownSeconds;
        return Gear;
    }
}
