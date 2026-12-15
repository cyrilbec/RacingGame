using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Track;
using static RacingGame.Physics.Headless.CalibrationBenchSetup;

namespace RacingGame.Physics.Headless;

internal readonly record struct UndersteerResult(float GradientDegPerG, float FitR2, float PeakLateralG, int Samples);

internal readonly record struct StepSteerResult(float SteeringWheelRad, float SteadyYawRateRadps, float SteadyLateralG, float YawGainPerS, float YawT90S, float LateralT90S, float YawOvershoot)
{
    public float LatLagS => LateralT90S - YawT90S;
}

/// <summary>Tenue de route sur route plate : gradient de sous-virage (ISO 4138, rayon et vitesse constants) et échelon de braquage (ISO 7401). Mesure seulement, 1000 Hz, virage à gauche.</summary>
internal static partial class HandlingBench
{
    private const float StartSpeed = 8f, SpeedRamp = .1f, SteerRampRadps = 5f * MathF.PI / 180f, SampleSeconds = .01f;

    /// <summary>Cercle de <paramref name="radiusMeters"/> suivi par le correcteur de <c>WetGripScenarios.LateralPeak</c>, vitesse croissante de 0,1 m/s² depuis 8 m/s.</summary>
    public static UndersteerResult UndersteerConstantRadius(VehicleSpecs specs, float radiusMeters, int compound, TrackWaterState? water, Action<VehicleSimulator, VehicleRenderSnapshot, float>? observe = null)
    {
        _ = compound; // les specs reçues portent déjà le composé (CalibrationBenchSetup.SpecsFor)
        VehicleSimulator sim = NewSim(specs, water);
        SpeedHold hold = new();
        PrepareStraight(sim, specs, StartSpeed, hold);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        Vector2 center = new(s.PositionMeters.X, s.PositionMeters.Y + radiusMeters);
        Sampler sampler = new(specs);
        for (int tick = 0; tick < 400 * Hz; tick++)
        {
            Vector2 radial = new(s.PositionMeters.X - center.X, s.PositionMeters.Y - center.Y);
            float miss = radial.Length() - radiusMeters;
            if (MathF.Abs(miss) > 3f) break;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float error = MathF.IEEERemainder(MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f + MathF.Atan(miss / 15f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            float wheel = (MathF.Atan(specs.WheelbaseMeters / radiusMeters) + error * .8f) * specs.SteeringRatio;
            (float throttle, float brake) = hold.Command(Speed(s), StartSpeed + SpeedRamp * tick * Dt);
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 3, SteeringWheelAngleRad = wheel, Throttle = throttle, Brake = brake });
            sim.Step(Dt);
            s = sim.ReadSnapshot();
            observe?.Invoke(sim, s, wheel);
            if (sampler.Add(sim, s, wheel, tick)) break;
        }
        return sampler.Result();
    }

    /// <summary>Vitesse tenue par un PI sur les gaz, volant croissant de 5 °/s en virage à gauche.</summary>
    public static UndersteerResult UndersteerConstantSpeed(VehicleSpecs specs, float speedMps, int compound, TrackWaterState? water)
    {
        _ = compound;
        VehicleSimulator sim = NewSim(specs, water);
        SpeedHold hold = new();
        PrepareStraight(sim, specs, speedMps, hold);
        Sampler sampler = new(specs);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        for (int tick = 0; tick < 120 * Hz; tick++)
        {
            float wheel = SteerRampRadps * tick * Dt;
            (float throttle, float brake) = hold.Command(Speed(s), speedMps);
            sim.SetDriverInputs(new DriverInputs { RequestedGear = GearFor(speedMps), SteeringWheelAngleRad = wheel, Throttle = throttle, Brake = brake });
            sim.Step(Dt);
            s = sim.ReadSnapshot();
            if (sampler.Add(sim, s, wheel, tick)) break;
        }
        return sampler.Result();
    }

    /// <summary>Échelon de braquage à vitesse v : gaz figés, volant 0 à δ_sw en 0,1 s puis tenu 4 s ; deux passes pour viser <paramref name="targetLateralG"/>, seule la seconde est rendue.</summary>
    public static StepSteerResult StepSteer(VehicleSpecs specs, float speedMps, float targetLateralG, int compound, TrackWaterState? water)
    {
        _ = compound;
        float wheel0 = specs.SteeringRatio * specs.WheelbaseMeters * targetLateralG * Gravity / (speedMps * speedMps);
        float first = StepPass(specs, speedMps, wheel0, water).SteadyLateralG;
        float wheel1 = first > .05f ? wheel0 * targetLateralG / first : wheel0;
        return StepPass(specs, speedMps, wheel1, water);
    }

    private static StepSteerResult StepPass(VehicleSpecs specs, float speedMps, float wheelRad, TrackWaterState? water)
    {
        const float ramp = .1f, hold = 4f;
        VehicleSimulator sim = NewSim(specs, water);
        SpeedHold pi = new();
        PrepareStraight(sim, specs, speedMps, pi);
        float throttle = pi.LastThrottle;
        int steps = (int)(hold * Hz);
        float[] yaw = new float[steps + 1], lateral = new float[steps + 1];
        int gear = GearFor(speedMps);
        for (int i = 0; i <= steps; i++)
        {
            float t = i * Dt;
            sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = wheelRad * MathF.Min(1f, t / ramp), Throttle = throttle });
            sim.Step(Dt);
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            yaw[i] = s.AngularVelocityRadPerSec.Z;
            lateral[i] = LateralG(sim, s, specs);
        }
        // Moyenne glissante de 20 ms sur a_y (vibrations de suspension) ; r est lisse.
        float[] smooth = new float[lateral.Length];
        for (int i = 0; i < lateral.Length; i++)
        {
            int from = Math.Max(0, i - 19);
            float sum = 0f;
            for (int k = from; k <= i; k++) sum += lateral[k];
            smooth[i] = sum / (i - from + 1);
        }
        int t0 = (int)(ramp * .5f * Hz);
        float rSs = Mean(yaw, t0 + (int)(2.5f * Hz), t0 + (int)(3.5f * Hz)), aSs = Mean(smooth, t0 + (int)(2.5f * Hz), t0 + (int)(3.5f * Hz));
        float yawT90 = FirstAbove(yaw, t0, .9f * rSs), latT90 = FirstAbove(smooth, t0, .9f * aSs);
        float peak = rSs;
        for (int i = t0; i <= t0 + (int)(3.5f * Hz); i++) peak = MathF.Max(peak, yaw[i]);
        return new StepSteerResult(wheelRad, rSs, aSs, rSs / wheelRad, yawT90, latT90, (peak - rSs) / rSs);
    }

    /// <summary>Pente des moindres carrés de y (°) sur x (g) pour x dans [0,15 ; 0,60]·pic, et son R².</summary>
    internal static UndersteerResult Fit(IReadOnlyList<(float X, float Y)> samples, float peakG)
    {
        double lo = .15 * peakG - 1e-6, hi = .60 * peakG + 1e-6, n = 0, sx = 0, sy = 0, sxx = 0, sxy = 0, syy = 0;
        foreach ((float x, float y) in samples)
        {
            if (x < lo || x > hi) continue;
            n++; sx += x; sy += y; sxx += (double)x * x; sxy += (double)x * y; syy += (double)y * y;
        }
        if (n < 2) return new UndersteerResult(float.NaN, float.NaN, peakG, (int)n);
        double covariance = sxy - sx * sy / n, varianceX = sxx - sx * sx / n, varianceY = syy - sy * sy / n;
        if (varianceX <= 0) return new UndersteerResult(float.NaN, float.NaN, peakG, (int)n);
        double slope = covariance / varianceX, r2 = varianceY <= 0 ? 1 : covariance * covariance / (varianceX * varianceY);
        return new UndersteerResult((float)slope, (float)r2, peakG, (int)n);
    }

    internal static float Speed(VehicleRenderSnapshot s) => new Vector2(s.LinearVelocityMps.X, s.LinearVelocityMps.Y).Length();

    internal static int GearFor(float speed) => speed < 30f ? 3 : speed < 40f ? 4 : 5;

    private static float LateralG(VehicleSimulator sim, VehicleRenderSnapshot s, VehicleSpecs specs)
    {
        Vector3 velocity = new(s.LinearVelocityMps.X, s.LinearVelocityMps.Y, 0f);
        if (velocity.Length() < 1f) return 0f;
        Vector3 left = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, velocity));
        return Vector3.Dot(sim.ReadTelemetry().TotalForceNewtons, left) / (specs.MassKg * Gravity);
    }

    private static float Mean(float[] values, int from, int to)
    {
        double sum = 0;
        for (int i = from; i <= to; i++) sum += values[i];
        return (float)(sum / (to - from + 1));
    }

    private static float FirstAbove(float[] values, int t0, float level)
    {
        for (int i = t0; i < values.Length; i++)
            if (values[i] >= level) return (i - t0) * Dt;
        return float.NaN;
    }

    /// <summary>Mise en vitesse en ligne droite (cap tenu), puis 3 s à la vitesse d'essai : pneus déjà chauds avant la mesure.</summary>
    internal static void PrepareStraight(VehicleSimulator sim, VehicleSpecs specs, float speed, SpeedHold hold)
    {
        int ticks = 60 * Hz, settle = -1;
        for (int i = 0; i < ticks; i++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            float v = Speed(s);
            if (settle < 0 && v >= speed - .3f) settle = i;
            if (settle >= 0 && i - settle >= 3 * Hz) return;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float steer = .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -s.PositionMeters.Y;
            (float throttle, float brake) = hold.Command(v, speed, settle < 0);
            // Voiture du mode nouveau sans antipatinage (Cup, plan 109) : à gaz pleins au départ la roue patine à 0,4 à 0,5 et l'arrière, qui ne garde plus d'effort latéral
            // (brosse, effort dirigé par le glissement total), part en tête-à-queue avant d'atteindre l'allure d'essai. Le pilote de test retire les gaz au-delà de 0,20 de patinage.
            // Idem au démarrage d'une voiture à pertes moteur (plan 112) : sur sol mouillé l'antipatinage coupe presque tout le couple restant, l'embrayage
            // assisté reste collé quand la roue reprend et le moteur cale.
            if (specs.PhysicsModel is not null && (specs.TractionControl is null || specs.EngineFriction is not null && v < 9f))
            {
                PhysicsTelemetry t = sim.ReadTelemetry();
                float slip = (t.RearLeft.LongitudinalSlipRatio + t.RearRight.LongitudinalSlipRatio) * .5f;
                throttle *= Math.Clamp(1f - (slip - .20f) / .08f, 0f, 1f);
            }
            // Pertes moteur (plan 112) : départ en première, la deuxième cale le moteur sur eau profonde (gaz coupés par le patinage, régime sous le ralenti, embrayage recollé).
            sim.SetDriverInputs(new DriverInputs { RequestedGear = v < 9f ? (specs.EngineFriction is not null ? 1 : 2) : GearFor(speed), SteeringWheelAngleRad = steer * specs.SteeringRatio, Throttle = throttle, Brake = brake });
            sim.Step(Dt);
        }
        throw new InvalidOperationException($"vitesse d'essai {speed:F1} m/s non atteinte en 60 s");
    }

    /// <summary>PI sur les gaz (frein au-delà de 2 m/s d'excès). Pas d'antipatinage : stable sans aide.</summary>
    internal sealed class SpeedHold
    {
        private float _integral;
        public float LastThrottle { get; private set; }

        public (float Throttle, float Brake) Command(float speed, float target, bool launching = false)
        {
            float e = target - speed;
            if (!launching || e < 3f) _integral = Math.Clamp(_integral + .15f * e * Dt, 0f, 1f);
            else _integral = Math.Max(_integral, .3f);
            float throttle = Math.Clamp(.4f * e + _integral, 0f, 1f);
            LastThrottle = throttle;
            return (throttle, Math.Clamp(-(e + 2f) * .1f, 0f, .6f));
        }
    }

    /// <summary>Échantillon tous les 10 ms ; arrêt quand a_y (lissé 0,1 s) baisse de 5 % sous son maximum.</summary>
    private sealed class Sampler(VehicleSpecs specs)
    {
        private readonly List<(float X, float Y)> _samples = [];
        private float _smooth, _peak;

        public bool Add(VehicleSimulator sim, VehicleRenderSnapshot s, float wheelRad, int tick)
        {
            float ay = LateralG(sim, s, specs), v = Speed(s);
            _smooth += (ay - _smooth) * (Dt / .1f);
            _peak = MathF.Max(_peak, _smooth);
            if (tick % (int)(SampleSeconds * Hz) == 0 && v > 1f)
            {
                float delta = wheelRad / specs.SteeringRatio, r = s.AngularVelocityRadPerSec.Z;
                _samples.Add((ay, (delta - specs.WheelbaseMeters * r / v) * 180f / MathF.PI));
            }
            return _peak >= .3f && _smooth < .95f * _peak;
        }

        public UndersteerResult Result() => Fit(_samples, _peak);
    }
}
