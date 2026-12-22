using RacingGame.Physics.Contracts;

namespace RacingGame.AI.Limit;

/// <summary>
/// Where the driver holds the deployment button of a hybrid car: the energy of a lap goes to the stations where a joule saves the most time, those at full
/// throttle with the longest road left before the next braking. Computed once, with the speed profile.
/// </summary>
public static class HybridPlan
{
    /// <summary>Below this speed the grip, not the power, holds the car back.</summary>
    private const float LowestSpeedMps = 22f;

    /// <summary>Acceleration the electric motor adds at each station, in m/s² (zero: button released), for at most <paramref name="kilojoules"/> taken from the storage in a lap.</summary>
    public static float[] Boost(LimitPath path, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> speed, in VehicleSpecs specs, float kilojoules)
    {
        int count = speed.Length;
        float[] boost = new float[count];
        if (specs.Hybrid is not { } hybrid || kilojoules <= 0f) return boost;
        float[] worth = new float[count];
        int slowest = 0;
        for (int i = 1; i < count; i++) if (speed[i] < speed[slowest]) slowest = i;
        float left = 0f;
        for (int n = count; n > 0; n--)
        {
            int i = (slowest + n) % count, next = (i + 1) % count;
            // A joule spent here is speed kept until the brakes: seconds saved per J, times the mass.
            left = speed[next] < speed[i] ? 0f : left + path.StepMeters / (speed[i] * speed[i] * speed[i]);
            envelope.LongitudinalRange(speed[i], LimitProfile.LateralDemand(path.Curvature[i], path.Bank[i], speed[i]) / use.Lateral, out _, out float drive);
            worth[i] = speed[i] > LowestSpeedMps && drive > .97f * envelope.DriveLimit(speed[i]) ? left : 0f;
        }
        int[] order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;
        Array.Sort(order, (a, b) => worth[a] != worth[b] ? worth[b].CompareTo(worth[a]) : a.CompareTo(b));
        float watts = 1000f * hybrid.MotorMaxPowerKw, spent = 0f;
        foreach (int i in order)
        {
            float joules = watts / hybrid.DeployEfficiency * path.StepMeters / speed[i];
            if (worth[i] <= 0f || spent + joules > 1000f * kilojoules) break;
            spent += joules;
            boost[i] = watts * (specs.DrivetrainEfficiency ?? .9f) / (specs.MassKg * speed[i]);
        }
        return boost;
    }
}
