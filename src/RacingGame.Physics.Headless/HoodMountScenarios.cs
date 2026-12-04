using System.Numerics;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Hood camera support (plan 42, prompt 03): response, signs, lever arm, per-frame average and robustness of
/// <see cref="HoodMountDynamics"/> and <see cref="HoodMountSampler"/>, and bit equality of the physics with the support configured.
/// Written before the code: every failing check is collected and reported together.
/// </summary>
internal static class HoodMountScenarios
{
    private const double G = 9.80665;
    private const double Dt = .001;

    private delegate (double X, double Y, double Z) Signal(double t);

    private static readonly List<string> Failures = [];

    private static void Check(bool condition, string message)
    {
        if (!condition) Failures.Add(message);
    }

    private static void Near(double actual, double expected, double relativeTolerance, string name) =>
        Check(double.IsFinite(actual) && Math.Abs(actual - expected) <= Math.Abs(expected) * relativeTolerance,
            $"{name} : {actual:E4} au lieu de {expected:E4} (tolérance {relativeTolerance:P0})");

    private static Vector3 V((double X, double Y, double Z) v) => new((float)v.X, (float)v.Y, (float)v.Z);

    /// <summary>Steps the support with identity orientation; <paramref name="velocity"/> and <paramref name="omega"/> are functions of time.</summary>
    private static HoodMountPresentation Drive(HoodMountDynamics dynamics, double dt, int steps, Signal velocity, Signal omega, Vector3 arm,
        Action<int, HoodMountPresentation>? each = null)
    {
        for (int i = 1; i <= steps; i++)
        {
            double t = i * dt;
            dynamics.Step((float)dt, arm, Quaternion.Identity, V(velocity(t)), V(omega(t)));
            each?.Invoke(i, dynamics.Presentation());
        }
        return dynamics.Presentation();
    }

    private static readonly Signal Still = _ => (0, 0, 0);

    /// <summary>Constant body acceleration: velocity ramps linearly.</summary>
    private static Signal Accel(double x, double y, double z) => t => (x * t, y * t, z * t);

    private static Signal Sine(double amplitude, double hz) =>
        t => (amplitude / (2 * Math.PI * hz) * (1 - Math.Cos(2 * Math.PI * hz * t)), 0, 0);

    private static double Amplitude(HoodMountDynamics dynamics, double dt, int steps, int lastSteps, Signal velocity)
    {
        double peak = 0;
        Drive(dynamics, dt, steps, velocity, Still, Vector3.Zero, (i, p) =>
        {
            if (i > steps - lastSteps) peak = Math.Max(peak, Math.Abs(p.PitchRad));
        });
        return peak;
    }

    public static void Verify()
    {
        Failures.Clear();
        BitEquality();
        ReferenceCases();
        Stops();
        NonFiniteAndReset();
        Sums();
        Sampler();
        FrameAverage();
        if (Failures.Count > 0)
            throw new InvalidOperationException($"{Failures.Count} contrôle(s) en échec :\n  - " + string.Join("\n  - ", Failures));
    }

    private static void ReferenceCases()
    {
        HoodMountSettings defaults = new();
        HoodMountDynamics Fresh() { HoodMountDynamics d = new(defaults); d.Reset(); return d; }

        Near(Drive(Fresh(), Dt, 2000, Accel(-G, 0, 0), Still, Vector3.Zero).PitchRad, 6.389e-3, .01, "freinage constant : tangage");
        Near(Drive(Fresh(), Dt, 2000, Accel(0, G, 0), Still, Vector3.Zero).RollRad, 4.277e-3, .01, "accélération latérale : roulis");
        Near(Drive(Fresh(), Dt, 2000, Accel(0, 0, 2), Still, Vector3.Zero).HeaveMeters, -5.629e-5, .01, "accélération verticale : pompage");
        Near(Drive(Fresh(), Dt, 2000, Still, t => (0, 10 * t, 0), Vector3.Zero).PitchRad, -7.818e-4, .01, "accélération angulaire de tangage : tangage");
        Near(Amplitude(Fresh(), Dt, 3000, 500, Sine(5, 5)), 3.526e-3, .01, "sinusoïde 5 Hz : amplitude de tangage");
        Near(Amplitude(Fresh(), Dt, 3000, 500, Sine(5, 18)), 2.036e-2, .03, "sinusoïde 18 Hz (résonance) : amplitude de tangage");
        Near(Drive(Fresh(), Dt, 2000, Still, _ => (0, 0, 1), new Vector3(1.5f, 0f, .3f)).PitchRad, 9.772e-4, .01, "bras de levier avec lacet constant : tangage");
    }

    private static void Stops()
    {
        HoodMountSettings defaults = new();
        float stop = defaults.MaxAngleDegrees * MathF.PI / 180f;
        HoodMountDynamics d = new(defaults);
        d.Reset();
        HoodMountPresentation previous = default, p = default;
        bool still = true;
        Drive(d, Dt, 500, Accel(-500, 500, -2000), Still, Vector3.Zero, (i, q) =>
        {
            if (i >= 400) still &= q.PitchRad == previous.PitchRad && q.RollRad == previous.RollRad && q.HeaveMeters == previous.HeaveMeters;
            previous = q; p = q;
        });
        Check(MathF.Abs(p.PitchRad - stop) < 1e-6f && MathF.Abs(p.RollRad - stop) < 1e-6f && MathF.Abs(p.HeaveMeters - defaults.MaxHeaveMeters) < 1e-6f,
            $"butées positives : tangage {p.PitchRad:E4}, roulis {p.RollRad:E4}, pompage {p.HeaveMeters:E4}");
        Check(still, "butées : vitesse nulle, état constant sous une entrée soutenue");
        d.Reset();
        HoodMountPresentation n = Drive(d, Dt, 500, Accel(500, -500, 2000), Still, Vector3.Zero);
        Check(MathF.Abs(n.PitchRad + stop) < 1e-6f && MathF.Abs(n.RollRad + stop) < 1e-6f && MathF.Abs(n.HeaveMeters + defaults.MaxHeaveMeters) < 1e-6f,
            $"butées négatives : tangage {n.PitchRad:E4}, roulis {n.RollRad:E4}, pompage {n.HeaveMeters:E4}");
    }

    private static void NonFiniteAndReset()
    {
        HoodMountDynamics d = new(new HoodMountSettings());
        d.Reset();
        Drive(d, Dt, 200, Accel(-G, G, 2), Still, Vector3.Zero);
        Check(d.Presentation().Steps == 200 && d.Presentation().PitchSum != 0d, "avant l'entrée non finie : 200 pas, somme de tangage non nulle");
        d.Step((float)Dt, Vector3.Zero, Quaternion.Identity, new Vector3(float.NaN, 0f, 0f), Vector3.Zero);
        Check(d.Presentation() == default, "vitesse non finie : état, sommes et pas remis à 0");
        Drive(d, Dt, 50, Accel(-G, 0, 0), Still, Vector3.Zero);
        d.Step((float)Dt, Vector3.Zero, Quaternion.Identity, Vector3.Zero, new Vector3(0f, float.PositiveInfinity, 0f));
        Check(d.Presentation() == default, "vitesse angulaire non finie : état nul");
        d.Step((float)Dt, new Vector3(float.NaN, 0f, 0f), Quaternion.Identity, Vector3.Zero, Vector3.Zero);
        Check(d.Presentation() == default, "bras non fini : état nul");

        Drive(d, Dt, 300, Accel(-G, G, 2), Still, Vector3.Zero);
        d.Reset();
        Check(d.Presentation() == default, "Reset : état, sommes et pas à 0");
        // After a Reset the first step has no previous velocity: a_cg = 0 whatever the velocity is.
        d.Step((float)Dt, Vector3.Zero, Quaternion.Identity, new Vector3(30f, 0f, 0f), Vector3.Zero);
        Check(d.Presentation() is { Steps: 1, PitchRad: 0f }, "premier pas après Reset : accélération nulle malgré une vitesse de 30 m/s");
    }

    private static void Sums()
    {
        HoodMountDynamics d = new(new HoodMountSettings());
        d.Reset();
        // Everything at its stop: the three states are constant, so the sums grow linearly.
        HoodMountPresentation at = Drive(d, Dt, 500, Accel(-500, 500, -2000), Still, Vector3.Zero);
        const int n = 1000;
        for (int i = 1; i <= n; i++)
        {
            double t = (500 + i) * Dt;
            d.Step((float)Dt, Vector3.Zero, Quaternion.Identity, V((-500 * t, 500 * t, -2000 * t)), Vector3.Zero);
        }
        HoodMountPresentation end = d.Presentation();
        Check(end.Steps - at.Steps == n && end.Steps == 500 + n, $"somme : pas comptés {end.Steps - at.Steps} au lieu de {n}");
        // Les sommes cumulent l'état double ; PitchRad, RollRad et HeaveMeters en sont l'arrondi float (demi-ulp relatif 2^-24) :
        // N fois cet arrondi s'ajoute à la tolérance de 1e-9 (butée angulaire = degrés × π / 180, non représentable en float).
        static double Tolerance(int count, float value) => 1e-9 + count * Math.Abs((double)value) * Math.Pow(2, -24);
        Check(Math.Abs(end.PitchSum - at.PitchSum - n * (double)end.PitchRad) < Tolerance(n, end.PitchRad), "somme : PitchSum = N · tangage (arrondi float compris)");
        Check(Math.Abs(end.RollSum - at.RollSum - n * (double)end.RollRad) < Tolerance(n, end.RollRad), "somme : RollSum = N · roulis (arrondi float compris)");
        Check(Math.Abs(end.HeaveSum - at.HeaveSum - n * (double)end.HeaveMeters) < Tolerance(n, end.HeaveMeters), "somme : HeaveSum = N · pompage (arrondi float compris)");
    }

    private static void Sampler()
    {
        HoodMountSampler sampler = new();
        Check(sampler.Sample(null, 1) == Vector3.Zero, "échantillonneur : présentation nulle = zéro");

        static HoodMountPresentation P(float pitch, float roll, float heave, double ps, double rs, double hs, long steps) =>
            new(pitch, roll, heave, ps, rs, hs, steps);
        static bool Same(Vector3 a, Vector3 b) => (a - b).Length() < 1e-6f;

        sampler = new HoodMountSampler();
        Check(Same(sampler.Sample(P(.01f, .02f, .03f, 1d, 2d, 3d, 10), 1), new Vector3(.01f, .02f, .03f)), "échantillonneur : premier appel instantané");
        Check(Same(sampler.Sample(P(.5f, .5f, .5f, 1.4d, 2.8d, 4.2d, 14), 1), new Vector3(.1f, .2f, .3f)),
            "échantillonneur : moyenne exacte de (Sum - Sum_prec) / (Steps - Steps_prec)");
        Check(Same(sampler.Sample(P(.04f, .05f, .06f, 9d, 9d, 9d, 14), 1), new Vector3(.04f, .05f, .06f)), "échantillonneur : Steps identique = instantané");
        Check(Same(sampler.Sample(P(.5f, .5f, .5f, 9.2d, 9.8d, 10.4d, 20), 1), new Vector3(.2f / 6f, .8f / 6f, 1.4f / 6f)),
            "échantillonneur : moyenne depuis l'appel instantané précédent");
        Check(Same(sampler.Sample(P(.07f, .08f, .09f, 100d, 100d, 100d, 30), 2), new Vector3(.07f, .08f, .09f)), "échantillonneur : changement de tentative = instantané");
        Check(Same(sampler.Sample(P(.5f, .5f, .5f, 100.4d, 100.8d, 101.2d, 34), 2), new Vector3(.1f, .2f, .3f)), "échantillonneur : moyenne dans la nouvelle tentative");
        Check(Same(sampler.Sample(P(.01f, .01f, .01f, 1d, 1d, 1d, 5), 2), new Vector3(.01f, .01f, .01f)), "échantillonneur : Steps décroissant = instantané");
    }

    /// <summary>Average over 1/60 s of a 300 Hz excitation (five periods): below 1 % of the amplitude, through the dynamics and the sampler.</summary>
    private static void FrameAverage()
    {
        foreach ((double dt, int window) in new[] { (1d / 6000d, 100), (Dt, 50) })
        {
            HoodMountDynamics d = new(new HoodMountSettings());
            d.Reset();
            Signal v = Sine(5, 300);
            int settle = (int)(1.5 / dt);
            Drive(d, dt, settle, v, Still, Vector3.Zero);
            HoodMountSampler sampler = new();
            sampler.Sample(d.Presentation(), 1);
            double peak = 0;
            for (int i = settle + 1; i <= settle + window; i++)
            {
                d.Step((float)dt, Vector3.Zero, Quaternion.Identity, V(v(i * dt)), Vector3.Zero);
                peak = Math.Max(peak, Math.Abs(d.Presentation().PitchRad));
            }
            float mean = sampler.Sample(d.Presentation(), 1).X;
            Check(peak > 0d && Math.Abs(mean) < .01 * peak, $"moyenne d'image à 300 Hz (dt {dt * 1000:F3} ms, {window} pas) : |moyenne| {Math.Abs(mean):E3} pour une amplitude {peak:E3}");
        }
    }

    // ----- Bit equality -----

    /// <summary>Deterministic moving vehicle: sinusoidal velocity and yaw so that every input of the support is exercised.</summary>
    private sealed class MovingSolver : IVehicleSimulation
    {
        private long _n;
        public VehicleFrame Reset(in VehicleSpawn spawn) { _n = 0; return Frame(); }
        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command) { _n++; return Frame(); }

        private VehicleFrame Frame()
        {
            float t = _n * .001f;
            Quaternion q = Quaternion.CreateFromYawPitchRoll(.3f * MathF.Sin(2f * t), .02f * MathF.Sin(7f * t), .03f * MathF.Sin(5f * t));
            return new VehicleFrame(new VehicleState(new Vector3(20f * t, MathF.Sin(t), 0f), q,
                new Vector3(20f + 4f * MathF.Sin(9f * t), 2f * MathF.Cos(3f * t), .1f * MathF.Sin(40f * t)),
                new Vector3(.03f * MathF.Cos(5f * t), .14f * MathF.Cos(7f * t), .6f * MathF.Cos(2f * t)), 6000f, 3));
        }
    }

    private sealed class IdleSource : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new();
    }

    private static List<VehicleState> Run(bool withMount)
    {
        PhysicsSession session = new(new MovingSolver(), new IdleSource());
        if (withMount) session.ConfigureHoodMount(new HoodMountSettings(), new Vector3(1.5f, 0f, .3f));
        session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
        List<VehicleState> states = new(2000);
        for (int i = 0; i < 2000; i++) states.Add(session.Advance().Vehicle.State);
        return states;
    }

    private static void BitEquality()
    {
        List<VehicleState> plain = Run(false), mounted = Run(true);
        int different = 0;
        for (int i = 0; i < plain.Count; i++)
            if (!plain[i].Equals(mounted[i])) different++;
        Check(different == 0, $"égalité au bit : {different} pas sur 2 000 diffèrent avec ConfigureHoodMount");
    }
}
