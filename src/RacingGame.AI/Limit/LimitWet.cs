namespace RacingGame.AI.Limit;

/// <summary>
/// What the water leaves the driver at the limit, node by node of its line, read from a <see cref="WetGripField"/> every <see cref="WetGripField.RefreshSeconds"/> (<c>contrat-parts.md</c>, § 7):
/// the grip <c>μ_e</c> of a node is the smallest one of the <see cref="LookAheadMeters"/> that follow it (the driver brakes for a puddle it has not reached), and the speed cap of a node
/// is the aquaplaning cap propagated backwards at <see cref="BrakeShare"/> of the braking the wet road allows. The arrays are allocated once; the step only reads them.
/// </summary>
public sealed class LimitWet
{
    /// <summary>Distance read ahead for the grip, in metres, and the share of the braking limit taken to slow down for a cap.</summary>
    public const float LookAheadMeters = 150f, BrakeShare = .4f;

    /// <summary>Share of the aquaplaning cap of <see cref="WetGripField"/> the driver at the limit keeps: the lift of the tyre starts at 0.75 of the onset speed, the field caps at 0.9 of it, and a driver at the limit of the grip cannot afford to lose a third of it.</summary>
    public const float CapScale = WetCapOnsetShare / WetGripField.AquaplaningMargin;
    private const float WetCapOnsetShare = .75f;

    /// <summary>Share of the wet grip a driver at the limit dares to take, and the loss of grip from which it takes all of this caution. Measured: at 0.8 the IndyCar leaves the line at Long Beach under 50 mm/h, at 0.65 it laps; the water under the line is a mean of three samples, and a tyre on a wet road gives its grip with less warning than on a dry one.</summary>
    public const float WetMargin = .65f, FullCautionLoss = .5f;

    private readonly WetGripField _field;
    private readonly DrivableCorridor _corridor;
    private readonly LimitEnvelope _envelope;
    private readonly float[] _grip, _cap;

    public LimitWet(WetGripField field, DrivableCorridor corridor, LimitEnvelope envelope)
    {
        _field = field;
        _corridor = corridor;
        _envelope = envelope;
        _grip = new float[corridor.Count];
        _cap = new float[corridor.Count];
        Array.Fill(_grip, 1f);
        Array.Fill(_cap, float.PositiveInfinity);
    }

    /// <summary>Grip of the water under the line (before the look-ahead), the one the history keeps: mean over the line.</summary>
    public float MeanGrip => _field.MeanGrip;

    /// <summary>Grip a driver at <paramref name="node"/> reads, in (0, 1.5].</summary>
    public float GripAt(int node) => _grip[_corridor.Index(node)];

    /// <summary>Speed cap at <paramref name="node"/> in m/s, infinity when there is none.</summary>
    public float CapAt(int node) => _cap[_corridor.Index(node)];

    /// <summary>Reads the water again: the field, then the look-ahead grip and the propagated cap.</summary>
    public void Refresh()
    {
        _field.Refresh();
        MinimumAhead(_field.Grip, _corridor.SpacingMeters, LookAheadMeters, _corridor.IsLoop, _grip);
        for (int i = 0; i < _grip.Length; i++) _grip[i] = Careful(_grip[i]);
        PropagateCap(_field.SpeedCap, _grip, _corridor.SpacingMeters, _corridor.IsLoop, _envelope, _cap, CapScale);
    }

    /// <summary>Grip a driver counts on when the road gives <paramref name="grip"/>: unchanged on a dry road (exactly), <see cref="WetMargin"/> times it from <see cref="FullCautionLoss"/> of lost grip, and a share of that in between.</summary>
    public static float Careful(float grip)
    {
        float loss = 1f - grip;
        return loss <= 0f ? grip : grip * MathF.Pow(WetMargin, MathF.Min(1f, loss / FullCautionLoss));
    }

    /// <summary>Smallest value of the node and of the nodes that follow it over <paramref name="meters"/> (at least one node past it); a loop wraps through node zero, an open course ends with its last node.</summary>
    public static void MinimumAhead(IReadOnlyList<float> values, float spacingMeters, float meters, bool loop, Span<float> result)
    {
        int count = values.Count, reach = Math.Max(1, (int)MathF.Round(meters / spacingMeters));
        for (int i = 0; i < count; i++)
        {
            float low = values[i];
            for (int k = 1; k <= reach; k++)
            {
                int j = i + k;
                if (j >= count) { if (!loop) break; j %= count; }
                if (values[j] < low) low = values[j];
            }
            result[i] = low;
        }
    }

    /// <summary>
    /// Cap of every node: its own cap, and the speed from which the car still slows down to the cap of the next node at <see cref="BrakeShare"/> × grip × the braking limit
    /// (<c>v² = v_next² + 2 a ds</c>). On a loop it starts at the lowest cap and goes round once.
    /// </summary>
    public static void PropagateCap(IReadOnlyList<float> caps, ReadOnlySpan<float> grip, float spacingMeters, bool loop, LimitEnvelope envelope, Span<float> result, float scale = 1f)
    {
        int count = caps.Count, lowest = 0;
        for (int i = 0; i < count; i++) { result[i] = caps[i] * scale; if (caps[i] < caps[lowest]) lowest = i; }
        if (float.IsPositiveInfinity(caps[lowest])) return;
        int span = loop ? count : count - 1;
        for (int n = 1; n <= span; n++)
        {
            int next = loop ? (lowest - n + 1 + count) % count : count - n, i = loop ? (lowest - n + count) % count : count - n - 1;
            if (float.IsPositiveInfinity(result[next])) continue;
            float a = BrakeShare * grip[next] * MathF.Abs(envelope.BrakeLimit(result[next]));
            result[i] = MathF.Min(result[i], MathF.Sqrt(result[next] * result[next] + 2f * a * spacingMeters));
        }
    }
}
