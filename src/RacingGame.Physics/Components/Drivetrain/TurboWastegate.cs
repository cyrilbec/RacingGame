using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Wastegate target pressure (plan 112, contrat moteur): regulated pressure bounded by the compressor.</summary>
internal static class TurboWastegate
{
    /// <summary>Maximum compressor pressure (bar absolute) at <paramref name="rpm"/>: linear interpolation, constant outside the curve.</summary>
    public static double AvailablePressure(BoostCurvePoint[] curve, double rpm)
    {
        if (curve.Length == 0) return 1d;
        if (rpm <= curve[0].EngineRpm) return curve[0].AbsoluteBar;
        for (int i = 1; i < curve.Length; i++)
        {
            if (rpm > curve[i].EngineRpm) continue;
            BoostCurvePoint a = curve[i - 1], b = curve[i];
            return a.AbsoluteBar + (b.AbsoluteBar - a.AbsoluteBar) * (rpm - a.EngineRpm) / (b.EngineRpm - a.EngineRpm);
        }
        return curve[^1].AbsoluteBar;
    }

    /// <summary>p_cible = 1 + (min(p_ref + dp * active, p_dispo) - 1) * boostLoad, with the curve as [rpm, bar] pairs.</summary>
    public static double TargetPressure(double pRef, double deltaP, bool active, double[][] curve, double rpm, double boostLoad) =>
        Target(pRef, deltaP, active, AvailablePressure([.. curve.Select(p => new BoostCurvePoint((float)p[0], (float)p[1]))], rpm), boostLoad);

    public static double Target(double pRef, double deltaP, bool active, double available, double boostLoad) =>
        1d + (Math.Min(pRef + (active ? deltaP : 0d), available) - 1d) * boostLoad;

    /// <summary>Fraction of the gap closed in one step of a first-order response of time constant <paramref name="tau"/>.</summary>
    public static double StepFraction(double dt, double tau) => 1d - Math.Exp(-dt / tau);
}
