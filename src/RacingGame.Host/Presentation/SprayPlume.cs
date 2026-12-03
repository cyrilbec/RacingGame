using System.Numerics;

namespace RacingGame.Host.Presentation;

/// <summary>Plume settings; defaults are the contract constants (plan 40).</summary>
internal readonly record struct SprayPlumeSettings
{
    public const float DefaultGrooveDrainageM2PerS = 0.05f, DefaultMistFractionMax = 0.05f;
    public const float DefaultDropDiameterMeters = 1e-3f, DefaultCriticalWeber = 12f;
    public const float DefaultAirDensityKgPerM3 = 1.2f, DefaultSurfaceTensionNPerM = 0.072f;
    public const float DefaultEmitIntervalSeconds = 0.1f, DefaultMinPuffKg = 0.01f;
    public const float DefaultWakeCarryRatio = 0.6f, DefaultVelocityDecaySeconds = 0.8f;
    public const float DefaultInitialRadiusMeters = 0.5f, DefaultTurbulentDiffusivityM2PerS = 0.5f;
    public const float DefaultMassDecaySeconds = 2.5f, DefaultMaxAgeSeconds = 6f, DefaultRiseRatio = 0.5f;
    public const float DefaultExtinctionM2PerKg = 30f, DefaultCollectionEfficiency = 0.5f;

    public SprayPlumeSettings() { }

    public float GrooveDrainageM2PerS { get; init; } = DefaultGrooveDrainageM2PerS;
    public float MistFractionMax { get; init; } = DefaultMistFractionMax;
    public float DropDiameterMeters { get; init; } = DefaultDropDiameterMeters;
    public float CriticalWeber { get; init; } = DefaultCriticalWeber;
    public float AirDensityKgPerM3 { get; init; } = DefaultAirDensityKgPerM3;
    public float SurfaceTensionNPerM { get; init; } = DefaultSurfaceTensionNPerM;
    public float EmitIntervalSeconds { get; init; } = DefaultEmitIntervalSeconds;
    public float MinPuffKg { get; init; } = DefaultMinPuffKg;
    public float WakeCarryRatio { get; init; } = DefaultWakeCarryRatio;
    public float VelocityDecaySeconds { get; init; } = DefaultVelocityDecaySeconds;
    public float InitialRadiusMeters { get; init; } = DefaultInitialRadiusMeters;
    public float TurbulentDiffusivityM2PerS { get; init; } = DefaultTurbulentDiffusivityM2PerS;
    public float MassDecaySeconds { get; init; } = DefaultMassDecaySeconds;
    public float MaxAgeSeconds { get; init; } = DefaultMaxAgeSeconds;
    public float RiseRatio { get; init; } = DefaultRiseRatio;
    public float ExtinctionM2PerKg { get; init; } = DefaultExtinctionM2PerKg;
    public float CollectionEfficiency { get; init; } = DefaultCollectionEfficiency;
}

/// <summary>One car's input for a plume step; wheels ordered FL, FR, RL, RR.</summary>
internal readonly record struct SprayCarInput(Vector3 PositionMeters, Quaternion Orientation, Vector3 VelocityMps,
    Vector3 RearEmitterBodyMeters, Vector4 SprayKgPerS, Vector4 WaterDepthMeters);

internal readonly record struct SprayRates(float BowKgPerS, float JetKgPerS, float MistKgPerS);

internal readonly record struct SprayPuff(Vector3 CenterMeters, Vector3 VelocityMps, float RadiusMeters,
    float MassKg, float OpticalDepth, float AgeSeconds);

/// <summary>Spray plume of the cars: bow wave / jet / mist split, wake puffs, concentration, windscreen intake.</summary>
internal sealed class SprayPlume
{
    public const int MaxCars = 32, PuffsPerCar = 64;

    private readonly SprayPlumeSettings _s;
    private readonly Vector3[] _c0 = new Vector3[MaxCars * PuffsPerCar];
    private readonly Vector3[] _u0 = new Vector3[MaxCars * PuffsPerCar];
    private readonly float[] _m0 = new float[MaxCars * PuffsPerCar];
    private readonly float[] _age = new float[MaxCars * PuffsPerCar];
    private readonly int[] _start = new int[MaxCars];
    private readonly int[] _count = new int[MaxCars];
    private readonly float[] _mass = new float[MaxCars];
    private readonly float[] _since = new float[MaxCars];
    private readonly SprayRates[] _rates = new SprayRates[MaxCars * 4];

    public SprayPlume(SprayPlumeSettings settings) => _s = settings;

    public static SprayRates Split(float sprayKgPerS, float waterDepthMeters, float speedMps, in SprayPlumeSettings s)
    {
        if (!float.IsFinite(sprayKgPerS) || !float.IsFinite(waterDepthMeters) || !float.IsFinite(speedMps)
            || sprayKgPerS < 0f || waterDepthMeters < 0f || speedMps < 0f)
            return default;
        float vc = MathF.Sqrt(s.CriticalWeber * s.SurfaceTensionNPerM / (s.AirDensityKgPerM3 * s.DropDiameterMeters));
        float q = waterDepthMeters * speedMps;
        float fJet = q > 0f ? MathF.Min(1f, s.GrooveDrainageM2PerS / q) : 1f;
        float t = Math.Clamp((speedMps - 0.5f * vc) / (1.5f * vc), 0f, 1f);
        float fMist = s.MistFractionMax * t * t * (3f - 2f * t);
        float dry = 1f - fMist;
        return new SprayRates(dry * (1f - fJet) * sprayKgPerS, dry * fJet * sprayKgPerS, fMist * sprayKgPerS);
    }

    public void Reset()
    {
        Array.Clear(_start); Array.Clear(_count); Array.Clear(_mass); Array.Clear(_since); Array.Clear(_rates);
    }

    /// <summary>Index 0 = player, i + 1 = opponent i.</summary>
    public void Step(float dt, ReadOnlySpan<SprayCarInput> cars)
    {
        if (!float.IsFinite(dt) || dt < 0f) return;
        for (int car = 0; car < MaxCars; car++)
        {
            int b = car * PuffsPerCar;
            for (int k = 0; k < _count[car]; k++) _age[b + (_start[car] + k) % PuffsPerCar] += dt;
            while (_count[car] > 0 && _age[b + _start[car]] > _s.MaxAgeSeconds)
            {
                _start[car] = (_start[car] + 1) % PuffsPerCar;
                _count[car]--;
            }
            if (car >= cars.Length)
            {
                for (int w = 0; w < 4; w++) _rates[car * 4 + w] = default;
                continue;
            }
            ref readonly SprayCarInput c = ref cars[car];
            if (!Finite(c.PositionMeters) || !Finite(c.VelocityMps) || !Finite(c.RearEmitterBodyMeters)
                || !Finite(c.Orientation) || !Finite(c.SprayKgPerS) || !Finite(c.WaterDepthMeters))
            {
                for (int w = 0; w < 4; w++) _rates[car * 4 + w] = default;
                continue;
            }
            float v = c.VelocityMps.Length();
            float mist = 0f;
            for (int w = 0; w < 4; w++)
            {
                var r = Split(Comp(c.SprayKgPerS, w), Comp(c.WaterDepthMeters, w), v, _s);
                _rates[car * 4 + w] = r;
                mist += r.MistKgPerS;
            }
            _mass[car] += mist * dt;
            _since[car] += dt;
            if (_since[car] >= _s.EmitIntervalSeconds)
            {
                _since[car] -= _s.EmitIntervalSeconds;
                if (_since[car] >= _s.EmitIntervalSeconds) _since[car] = 0f;
                if (_mass[car] >= _s.MinPuffKg)
                {
                    int slot;
                    if (_count[car] == PuffsPerCar)
                    {
                        slot = _start[car];
                        _start[car] = (_start[car] + 1) % PuffsPerCar;
                    }
                    else slot = (_start[car] + _count[car]++) % PuffsPerCar;
                    int i = b + slot;
                    _c0[i] = c.PositionMeters + Vector3.Transform(c.RearEmitterBodyMeters, c.Orientation);
                    _u0[i] = _s.WakeCarryRatio * c.VelocityMps;
                    _m0[i] = _mass[car];
                    _age[i] = 0f;
                    _mass[car] = 0f;
                }
            }
        }
    }

    public SprayRates Rates(int car, int wheel) => _rates[car * 4 + wheel];

    public int PuffCount(int car) => _count[car];

    /// <summary>k = 0: oldest puff.</summary>
    public SprayPuff Puff(int car, int k)
    {
        int i = car * PuffsPerCar + (_start[car] + k) % PuffsPerCar;
        Evaluate(i, out var centre, out var u, out float sigma, out float m);
        float depth = _s.ExtinctionM2PerKg * m / (2f * MathF.PI * sigma * sigma);
        return new SprayPuff(centre, u, sigma, m, depth, _age[i]);
    }

    public float Concentration(Vector3 pointMeters, int excludedCar)
    {
        float total = 0f;
        for (int car = 0; car < MaxCars; car++)
        {
            if (car == excludedCar) continue;
            for (int k = 0; k < _count[car]; k++)
                total += Term(car * PuffsPerCar + (_start[car] + k) % PuffsPerCar, pointMeters, out _);
        }
        return total;
    }

    public float WindscreenIntake(Vector3 pointMeters, Vector3 velocityMps, int excludedCar)
    {
        float total = 0f;
        Vector3 weighted = Vector3.Zero;
        for (int car = 0; car < MaxCars; car++)
        {
            if (car == excludedCar) continue;
            for (int k = 0; k < _count[car]; k++)
            {
                float t = Term(car * PuffsPerCar + (_start[car] + k) % PuffsPerCar, pointMeters, out var u);
                if (t <= 0f) continue;
                total += t;
                weighted += t * u;
            }
        }
        if (total <= 0f) return 0f;
        return _s.CollectionEfficiency * total * (velocityMps - weighted / total).Length();
    }

    private void Evaluate(int i, out Vector3 centre, out Vector3 u, out float sigma, out float mass)
    {
        float t = _age[i];
        float s0 = _s.InitialRadiusMeters;
        sigma = s0 + MathF.Sqrt(2f * _s.TurbulentDiffusivityM2PerS * t);
        mass = _m0[i] * MathF.Exp(-t / _s.MassDecaySeconds);
        float decay = MathF.Exp(-t / _s.VelocityDecaySeconds);
        u = _u0[i] * decay;
        centre = _c0[i] + _u0[i] * (_s.VelocityDecaySeconds * (1f - decay))
            + new Vector3(0f, 0f, _s.RiseRatio * (sigma - s0));
    }

    private float Term(int i, Vector3 p, out Vector3 u)
    {
        Evaluate(i, out var centre, out u, out float sigma, out float m);
        float d2 = Vector3.DistanceSquared(p, centre);
        float lim = 4f * sigma;
        if (d2 > lim * lim) return 0f;
        const float TwoPi15 = 15.749609945722419f;
        return m / (TwoPi15 * sigma * sigma * sigma) * MathF.Exp(-d2 / (2f * sigma * sigma));
    }

    private static float Comp(Vector4 v, int w) => w switch { 0 => v.X, 1 => v.Y, 2 => v.Z, _ => v.W };
    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    private static bool Finite(Vector4 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);
    private static bool Finite(Quaternion q) => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W);
}
