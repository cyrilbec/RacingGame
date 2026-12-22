namespace RacingGame.AI.Limit;

/// <summary>
/// What a vehicle can do at the limit, measured on the solver with the lateral and longitudinal demands combined (g-g-v), and what the driver
/// has to command to hold every point of it: road-wheel angle, sideslip and pedal. Unlike <see cref="DriverCapability"/> (straight line, then a friction
/// ellipse), it knows that a car turns harder while it brakes lightly and that the two axles do not saturate together.
/// Accelerations are those of the car over flat tarmac (drag included), in m/s²; the lateral one is positive to the left.
/// </summary>
public sealed class LimitEnvelope
{
    /// <summary>Longitudinal levels of the tables, as a share of the braking limit (negative) or of the drive limit (positive).</summary>
    public static readonly float[] Levels = [-1f, -.85f, -.7f, -.5f, -.3f, -.12f, 0f, .25f, .5f, .75f, 1f];
    /// <summary>Lateral stations of the steering and sideslip tables: shares of the lateral limit, from zero to one.</summary>
    public const int LateralStations = 9;
    public const int ZeroLevel = 6;

    private readonly float[] _speeds, _brake, _drive, _lateral, _steer, _slip, _pedal;

    public LimitEnvelope(LimitEnvelopeData data)
    {
        int nv = data.SpeedsMps.Length, nl = Levels.Length;
        if (nv < 2 || data.BrakeMps2.Length != nv || data.DriveMps2.Length != nv || data.LateralMps2.Length != nv * nl || data.Pedal.Length != nv * nl ||
            data.SteerRad.Length != nv * nl * LateralStations || data.SideslipRad.Length != nv * nl * LateralStations)
            throw new ArgumentException("The limit envelope tables do not have the size of their axes.", nameof(data));
        for (int i = 1; i < nv; i++)
            if (!(data.SpeedsMps[i] > data.SpeedsMps[i - 1])) throw new ArgumentException("Envelope speeds must increase.", nameof(data));
        foreach (float[] table in new[] { data.SpeedsMps, data.BrakeMps2, data.DriveMps2, data.LateralMps2, data.SteerRad, data.SideslipRad, data.Pedal })
            foreach (float value in table)
                if (!float.IsFinite(value)) throw new ArgumentException("Envelope values must be finite.", nameof(data));
        if (data.BrakeMps2.Any(v => v <= 0f)) throw new ArgumentException("The braking limit must be positive.", nameof(data));
        Data = data;
        (_speeds, _brake, _drive, _steer, _slip, _pedal) = (data.SpeedsMps, data.BrakeMps2, data.DriveMps2, data.SteerRad, data.SideslipRad, data.Pedal);
        _lateral = data.LateralMps2;
    }

    public LimitEnvelopeData Data { get; }
    public float MaxSpeedMps => Data.MaxSpeedMps;

    private int Row(float speed, out float t)
    {
        int last = _speeds.Length - 2, i = 0;
        while (i < last && speed >= _speeds[i + 1]) i++;
        t = Math.Clamp((speed - _speeds[i]) / (_speeds[i + 1] - _speeds[i]), 0f, 1f);
        return i;
    }

    /// <summary>Strongest braking on a straight road, in m/s² (positive).</summary>
    public float BrakeLimit(float speed) { int i = Row(speed, out float t); return float.Lerp(_brake[i], _brake[i + 1], t); }
    /// <summary>Strongest acceleration on a straight road, in m/s² (negative past the top speed).</summary>
    public float DriveLimit(float speed) { int i = Row(speed, out float t); return float.Lerp(_drive[i], _drive[i + 1], t); }

    private float LevelAcceleration(int row, int level) => Levels[level] < 0f ? Levels[level] * _brake[row] : Levels[level] * _drive[row];

    /// <summary>Highest lateral acceleration held while the car accelerates at <paramref name="longitudinal"/> (negative: braking).</summary>
    public float LateralLimit(float speed, float longitudinal)
    {
        int i = Row(speed, out float t);
        return float.Lerp(RowLateral(i, longitudinal), RowLateral(i + 1, longitudinal), t);
    }

    private float RowLateral(int row, float longitudinal)
    {
        int l = LevelOf(row, longitudinal, out float u), at = row * Levels.Length;
        return float.Lerp(_lateral[at + l], _lateral[at + l + 1], u);
    }

    private int LevelOf(int row, float longitudinal, out float u)
    {
        float share = longitudinal < 0f ? longitudinal / _brake[row] : longitudinal / MathF.Max(_drive[row], .05f);
        int l = 0;
        while (l < Levels.Length - 2 && share >= Levels[l + 1]) l++;
        u = Math.Clamp((share - Levels[l]) / (Levels[l + 1] - Levels[l]), 0f, 1f);
        return l;
    }

    /// <summary>Longitudinal range left while the car holds <paramref name="lateral"/> (absolute value), in m/s²: the strongest braking and the strongest drive.
    /// Past the lateral limit both collapse on the level that turns the hardest.</summary>
    public void LongitudinalRange(float speed, float lateral, out float braking, out float drive)
    {
        int i = Row(speed, out float t);
        RowRange(i, lateral, out float b0, out float d0);
        RowRange(i + 1, lateral, out float b1, out float d1);
        braking = float.Lerp(b0, b1, t);
        drive = float.Lerp(d0, d1, t);
    }

    private void RowRange(int row, float lateral, out float braking, out float drive)
    {
        int nl = Levels.Length, at = row * nl, peak = 0;
        for (int l = 1; l < nl; l++) if (_lateral[at + l] > _lateral[at + peak]) peak = l;
        if (lateral >= _lateral[at + peak]) { braking = drive = LevelAcceleration(row, peak); return; }
        int b = peak;
        while (b > 0 && _lateral[at + b - 1] >= lateral) b--;
        braking = b == 0 ? LevelAcceleration(row, 0) : Cross(row, b - 1, b, lateral);
        int d = peak;
        while (d < nl - 1 && _lateral[at + d + 1] >= lateral) d++;
        drive = d == nl - 1 ? LevelAcceleration(row, nl - 1) : Cross(row, d + 1, d, lateral);
    }

    private float Cross(int row, int below, int above, float lateral)
    {
        int at = row * Levels.Length;
        float low = _lateral[at + below], high = _lateral[at + above];
        float u = high - low < 1e-4f ? 1f : (lateral - low) / (high - low);
        return float.Lerp(LevelAcceleration(row, below), LevelAcceleration(row, above), u);
    }

    /// <summary>Steady-state command of a point of the envelope: road-wheel angle beyond the kinematic one (L·κ) and sideslip of the car, for a left turn
    /// when <paramref name="lateral"/> is positive. Past the limit the values of the limit hold.</summary>
    public void SteadyState(float speed, float longitudinal, float lateral, out float extraSteerRad, out float sideslipRad)
    {
        int i = Row(speed, out float t);
        RowSteady(i, longitudinal, MathF.Abs(lateral), out float s0, out float b0);
        RowSteady(i + 1, longitudinal, MathF.Abs(lateral), out float s1, out float b1);
        float sign = lateral < 0f ? -1f : 1f;
        extraSteerRad = sign * float.Lerp(s0, s1, t);
        sideslipRad = sign * float.Lerp(b0, b1, t);
    }

    private void RowSteady(int row, float longitudinal, float lateral, out float steer, out float slip)
    {
        int l = LevelOf(row, longitudinal, out float u);
        LevelSteady(row, l, lateral, out float s0, out float b0);
        LevelSteady(row, l + 1, lateral, out float s1, out float b1);
        steer = float.Lerp(s0, s1, u);
        slip = float.Lerp(b0, b1, u);
    }

    private void LevelSteady(int row, int level, float lateral, out float steer, out float slip)
    {
        int cell = row * Levels.Length + level, at = cell * LateralStations;
        float x = Math.Clamp(lateral / MathF.Max(_lateral[cell], .5f), 0f, 1f) * (LateralStations - 1);
        int k = Math.Min((int)x, LateralStations - 2);
        steer = float.Lerp(_steer[at + k], _steer[at + k + 1], x - k);
        slip = float.Lerp(_slip[at + k], _slip[at + k + 1], x - k);
    }

    /// <summary>Pedal that gives an acceleration on a straight road: positive is the throttle, negative the brake.</summary>
    public float Pedal(float speed, float longitudinal)
    {
        int i = Row(speed, out float t);
        return float.Lerp(RowPedal(i, longitudinal), RowPedal(i + 1, longitudinal), t);
    }

    private float RowPedal(int row, float longitudinal)
    {
        int l = LevelOf(row, longitudinal, out float u), at = row * Levels.Length;
        return float.Lerp(_pedal[at + l], _pedal[at + l + 1], u);
    }
}

/// <summary>Tables of a <see cref="LimitEnvelope"/>, row by speed, then longitudinal level, then lateral station.</summary>
public sealed record LimitEnvelopeData
{
    public required float[] SpeedsMps { get; init; }
    public required float[] BrakeMps2 { get; init; }
    public required float[] DriveMps2 { get; init; }
    public required float[] LateralMps2 { get; init; }
    /// <summary>Road-wheel angle beyond the kinematic one, in radians.</summary>
    public required float[] SteerRad { get; init; }
    /// <summary>Sideslip of the car (direction of the velocity minus heading), in radians.</summary>
    public required float[] SideslipRad { get; init; }
    /// <summary>Pedal on a straight road: throttle when positive, brake when negative.</summary>
    public required float[] Pedal { get; init; }
    public required float MaxSpeedMps { get; init; }
    /// <summary>Radius that turns the rotation of a free wheel into road speed, over the nominal one.</summary>
    public float FrontRollingRatio { get; init; } = .97f;
    public float RearRollingRatio { get; init; } = .97f;
}
