using System.Globalization;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Régime parasite de la brosse discrétisée au-delà du pic (plan 123, prompt 07, correctif). Avec un glissement longitudinal faible mais non nul
/// (1 % du glissement latéral), l'ancien point fixe à dix itérations de l'étape 5 divergeait dès que les éléments glissants dominaient la
/// carcasse : F_x et M_b alternaient à chaque pas (± 2 kN et plusieurs dizaines de N·m). L'équilibre de la carcasse se résout maintenant par
/// Newton. Roue avant de la Porsche 992 GT3 R (μ latéral 2,2, longitudinal 1,85, κ 0,8, v_ref 5 m/s), 1 kHz, 17 m/s.
/// </summary>
internal static class BrosseParasiteScenarios
{
    private const float WheelRadius = .3475f, Load = 4200.04154f, NominalRate = 275000f, TreadSpeed = 17f, Dt = .001f, LongitudinalRatio = .01f;
    private const int Stride = 2 * DiscreteBrushModel.MaxElements;
    /// <summary>Alternance tolérée : mesurée à 0,09 N et 1,3 N·m en rampe (franchissement discret de la limite par un élément, arrondi float), contre 4 500 N et 70 N·m avant correctif.</summary>
    private const double MaxForceAlternation = 1d, MaxMomentAlternation = 5d;

    private static readonly SurfacePhysicsProfile Profile = new(1.85f, 2.2f, .08f, 0f, 0f, 0f, 0f, 0f)
    {
        LateralSlidingGripFraction = .8f, SlidingVelocityScaleMps = 5f
    };

    private static readonly PhysicsModelAxleSpecs Axle = new()
    {
        BrushStiffnessLongitudinalNPerM2 = 6.3e6f, BrushStiffnessLateralNPerM2 = 9.3e6f,
        CarcassLongitudinalStiffnessNPerM = 480000f, CarcassLateralStiffnessNPerM = 515000f,
        CarcassTorsionalStiffnessNmPerRad = 600f, BrakeInboard = false
    };

    private sealed class Wheel
    {
        private readonly float[] _carcass = new float[8], _twist = new float[4], _brush = new float[4 * Stride];
        private readonly int[] _mask = new int[4];
        private readonly TireSurfaceContact[] _surfaces = [new() { Weight = 1f, Profile = Profile, GripScale = 1f, Paved = true }];
        private readonly DiscreteBrushModel _model;

        public Wheel() => _model = new DiscreteBrushModel(_carcass, _twist, _brush, _mask, 32);

        public TangentResult Step(float slipAngleDegrees)
        {
            float slipY = TreadSpeed * MathF.Tan(slipAngleDegrees * MathF.PI / 180f);
            TireTangentInput input = new(_surfaces, Load, TreadSpeed, -slipY, TreadSpeed, LongitudinalRatio * slipY, 0f, 1f, 0f, 0f, Dt,
                WheelRadius, NominalRate, false, 0f);
            return _model.Step(0, in input, Axle);
        }
    }

    /// <summary>Plus grand écart d'un échantillon à la moyenne de ses deux voisins : nul sur une rampe, égal à l'amplitude d'une alternance d'un pas à l'autre.</summary>
    private static double Alternation(ReadOnlySpan<double> series)
    {
        double worst = 0d;
        for (int i = 1; i < series.Length - 1; i++) worst = Math.Max(worst, Math.Abs(series[i] - .5d * (series[i - 1] + series[i + 1])));
        return worst;
    }

    private static string F(double value) => value.ToString("G4", CultureInfo.InvariantCulture);

    /// <summary>Rampe d'angle continue de 3 à 12° (0,0025° par pas, soit 2,5°/s) puis départs à froid à grand glissement : F_x et M_b sans alternance.</summary>
    public static void NoAlternation()
    {
        const int rampSteps = 3600, coldSteps = 600, tail = 100;
        Wheel ramp = new();
        double[] fx = new double[rampSteps], mz = new double[rampSteps];
        for (int i = 0; i < rampSteps; i++)
        {
            TangentResult r = ramp.Step(3f + .0025f * i);
            fx[i] = r.ForceX;
            mz[i] = r.AligningMoment - r.TwistMoment;
        }
        double rampForce = Alternation(fx), rampMoment = Alternation(mz);
        Require(rampForce <= MaxForceAlternation && rampMoment <= MaxMomentAlternation,
            $"rampe de 3 à 12° : alternance de F_x {F(rampForce)} N et de M_b {F(rampMoment)} N·m (limites {MaxForceAlternation} N et {MaxMomentAlternation} N·m)");
        string cold = "";
        foreach (float angle in new[] { 8f, 10f, 12f, 20f })
        {
            Wheel wheel = new();
            double[] coldFx = new double[tail], coldMz = new double[tail];
            double fy = 0d;
            for (int i = 0; i < coldSteps; i++)
            {
                TangentResult r = wheel.Step(angle);
                if (i < coldSteps - tail) continue;
                coldFx[i - (coldSteps - tail)] = r.ForceX;
                coldMz[i - (coldSteps - tail)] = r.AligningMoment - r.TwistMoment;
                fy = r.ForceY;
            }
            double coldForce = Alternation(coldFx), coldMoment = Alternation(coldMz);
            Require(coldForce <= MaxForceAlternation && coldMoment <= MaxMomentAlternation && fy > 0d,
                $"départ à froid à {angle}° : alternance de F_x {F(coldForce)} N et de M_b {F(coldMoment)} N·m (F_y {F(fy)} N)");
            cold += $" {angle}° : {F(coldForce)} N, {F(coldMoment)} N·m ;";
        }
        Console.WriteLine($"  rampe : alternance F_x {F(rampForce)} N, M_b {F(rampMoment)} N·m ; départs à froid :{cold.TrimEnd(';')}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
