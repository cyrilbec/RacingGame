using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>Mesures du rapport de ressenti sur la route et le pneu : bosse et vibreur, sensibilité du pneu, chauffe et slalom (<see cref="FeelReport"/>).</summary>
public sealed partial class FfbPhysicsScenarios
{
    /// <summary>Bosse arrondie (demi-cosinus relevé) de <paramref name="height"/> mètres sur <paramref name="length"/> mètres, 9 points.</summary>
    private static (float X, float Height)[] RoundedBump(float height, float length)
    {
        (float X, float Height)[] points = new (float, float)[9];
        for (int i = 0; i < points.Length; i++)
        {
            float x = -length * .5f + length * i / (points.Length - 1);
            points[i] = (x, height * .5f * (1f + MathF.Cos(MathF.PI * x / (length * .5f))));
        }
        return points;
    }

    /// <summary>
    /// Passage d'un relief sous la roue avant gauche à 20 m/s, embrayage débrayé, comparé au même passage sur un plan coplanaire : pic de la
    /// variation du couple de colonne (N·m), plus grande variation de charge d'une roue avant (N), et délai entre le pic d'excursion de la caisse
    /// (cote, tangage et roulis à 0,7 m du centre de gravité) et sa dernière sortie au-dessus de 20 % de ce pic (s), borné à la fenêtre de 4 s.
    /// </summary>
    private (float PeakNm, float LoadDeltaN, float DampingSeconds, bool Bounded) ReliefFeel(string name, (float X, float Height)[] profile)
    {
        const float speed = 20f, seconds = 4f, extent = 150f;
        int gear = GearFor(speed);
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        ITrackQuery flat = new FlatTrack(SurfaceType.TarmacDry);
        VehicleSpawn spawn = StaticSpawn(in specs);
        Trial baseline = new(specs, flat, spawn, "", null, Dt, Hz), actual = new(specs, flat, spawn, name, null, Dt, Hz);
        baseline.Accelerate(speed, 30f, gear);
        actual.Accelerate(speed, 30f, gear);
        float featureX = baseline.Frame.State.PositionMeters.X + specs.FrontAxleOffsetMeters + 2f;
        baseline.SetTrack(TriangulatedStrip(featureX, [(-.3f, 0f), (0f, 0f), (.3f, 0f), (.6f, 0f)], true, false, extent));
        actual.SetTrack(TriangulatedStrip(featureX, profile, true, false, extent));
        DriverInputs command = new() { RequestedGear = gear, Clutch = 1f };
        float[] body = new float[(int)(seconds * Hz)];
        float peakTorque = 0f, peakLoad = 0f, peakBody = 0f;
        int peakAt = 0;
        for (int i = 0; i < body.Length; i++)
        {
            baseline.Step(in command);
            actual.Step(in command);
            peakTorque = MathF.Max(peakTorque, MathF.Abs(actual.Torque - baseline.Torque));
            peakLoad = MathF.Max(peakLoad, MathF.Max(
                MathF.Abs(actual.Telemetry.FrontLeft.NormalLoadNewtons - baseline.Telemetry.FrontLeft.NormalLoadNewtons),
                MathF.Abs(actual.Telemetry.FrontRight.NormalLoadNewtons - baseline.Telemetry.FrontRight.NormalLoadNewtons)));
            body[i] = BodyDeviation(actual.Frame.State, baseline.Frame.State);
            if (body[i] <= peakBody) continue;
            peakBody = body[i];
            peakAt = i;
        }
        if (!(peakBody > 1e-6f)) throw new InvalidOperationException($"{name} : la caisse ne bouge pas");
        int last = peakAt;
        for (int i = peakAt; i < body.Length; i++) if (body[i] >= .2f * peakBody) last = i;
        return (peakTorque, peakLoad, (last - peakAt) * Dt, last >= body.Length - Hz / 10);
    }

    /// <summary>Écart de la caisse entre deux passages : cote et inclinaison de l'axe vertical (tangage, roulis) à 0,7 m du centre de gravité.</summary>
    private static float BodyDeviation(in VehicleState actual, in VehicleState reference)
    {
        Vector3 upActual = Vector3.Transform(Vector3.UnitZ, actual.Orientation), upReference = Vector3.Transform(Vector3.UnitZ, reference.Orientation);
        float dz = actual.PositionMeters.Z - reference.PositionMeters.Z, dx = (upActual.X - upReference.X) * .7f, dy = (upActual.Y - upReference.Y) * .7f;
        return MathF.Sqrt(dz * dz + dx * dx + dy * dy);
    }

    /// <summary>
    /// Sensibilité du pneu avant, sans simulation : rapports du multiplicateur de température du solveur à 20 °C et à milieu de fenêtre + 30 °C sur
    /// celui du milieu de la fenêtre, et variation (%) de l'adhérence latérale du modèle à brosses à la pression nominale +0,2 et -0,2 bar.
    /// </summary>
    private (float Cold, float Hot, float PlusPercent, float MinusPercent) TireFeel()
    {
        TireModelSettings front = vehicle.GetTireModel(true);
        PhysicsModelAxleSpecs axle = vehicle.PhysicsModel?.Front ?? throw new InvalidOperationException("pas de bloc physicsModel : pression sans effet mesurable");
        float middle = (front.OptimalMinC + front.OptimalMaxC) / 2f, reference = VehicleSimulator.TemperatureGripFactor(middle, front);
        double ratio = .2 / front.NominalPressureBar;
        float Lateral(double pressureRatio) => (float)((TirePressureLaw.GripFactor(pressureRatio, axle.PressureGripLateralLinear, axle.PressureGripLateralQuadratic) - 1d) * 100d);
        return (VehicleSimulator.TemperatureGripFactor(20f, front) / reference, VehicleSimulator.TemperatureGripFactor(middle + 30f, front) / reference,
            Lateral(ratio), Lateral(-ratio));
    }

    /// <summary>
    /// Chauffe : cercle de 24 m à 80 % de la vitesse de saturation de la rampe, air à 20 °C et pneus à l'air (sans couverture) ; temps pour que la
    /// moyenne des deux pneus avant atteigne le bas de leur fenêtre, et cette température moyenne à 60, 120 et 240 s. Le temps est borné à 240 s
    /// (relevé toutes les 0,25 s) : borné, la fenêtre n'est pas atteinte et le rapport l'écrit « non atteint », jamais « OK ».
    /// </summary>
    private (float Seconds, bool Bounded, float[] TemperaturesC) Warmup(float saturationSpeed)
    {
        if (!float.IsFinite(saturationSpeed)) throw new InvalidOperationException("vitesse de saturation absente (rampe non mesurée)");
        TireModelSettings front = vehicle.GetTireModel(true);
        float speed = MathF.Max(8f, .8f * saturationSpeed);
        Trial trial = FeelTrial("feel_chauffe", new TireStartConditions(20f));
        trial.Launch(speed, 30f, 1);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, 24f);
        float seconds = float.NaN;
        float[] marks = new float[3];
        for (int tick = 0; tick < 240 * Hz; tick++)
        {
            CircleStep(trial, center, 24f, speed, 1f);
            int minute = (tick + 1) % (60 * Hz) == 0 ? (tick + 1) / (60 * Hz) : 0;
            bool mark = minute is 1 or 2 or 4;
            if (tick % (Hz / 4) != 0 && !mark) continue;
            VehicleRenderSnapshot snapshot = trial.Snapshot();
            float mean = (snapshot.TireTempFrontLeftC + snapshot.TireTempFrontRightC) * .5f;
            if (float.IsNaN(seconds) && mean >= front.OptimalMinC) seconds = (tick + 1) * Dt;
            if (mark) marks[minute == 1 ? 0 : minute == 2 ? 1 : 2] = mean;
        }
        return float.IsNaN(seconds) ? (240f, true, marks) : (seconds, false, marks);
    }

    /// <summary>
    /// Slalom à 25 m/s : trois périodes de 80 m, amplitude 2,5 m sous une enveloppe sinusoïdale, 40 m de roulage droit avant et après, suivi de
    /// trajectoire par poursuite pure. Dérive arrière maximale (°) et voiture rattrapée (1) ou non (0) : cap jamais à plus de 60° de l'axe,
    /// écart latéral final sous 2,5 m et dérive arrière finale sous 3°.
    /// </summary>
    private (float RearSlipDegrees, float Caught, string Note) SlalomFeel()
    {
        const float speed = 25f, amplitude = 2.5f, wavelength = 80f, runIn = 40f, length = 3f * wavelength, runOut = 40f;
        int gear = GearFor(speed);
        Trial trial = FeelTrial("feel_slalom");
        trial.Accelerate(speed, 40f, gear);
        Vector2 origin = XY(trial.Frame.State.PositionMeters);
        float wheelbase = vehicle.WheelbaseMeters, ratio = vehicle.SteeringRatio, lookahead = 12f + .3f * speed;
        static float PathY(float s)
        {
            float u = s - runIn;
            return u <= 0f || u >= length ? 0f : amplitude * MathF.Sin(MathF.PI * u / length) * MathF.Sin(MathF.Tau * u / wavelength);
        }
        float maxRear = 0f, maxHeading = 0f, finalError = float.PositiveInfinity, finalRear = float.PositiveInfinity;
        for (int tick = 0; tick < 25 * Hz; tick++)
        {
            Vector2 position = XY(trial.Frame.State.PositionMeters) - origin;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, trial.Frame.State.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float alpha = MathF.IEEERemainder(MathF.Atan2(PathY(position.X + lookahead) - position.Y, lookahead) - yaw, MathF.Tau);
            float steer = MathF.Atan(2f * wheelbase * MathF.Sin(alpha) / lookahead);
            trial.Step(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = steer * ratio, Throttle = Math.Clamp(.3f + .3f * (speed - trial.Speed), 0f, 1f) });
            float rear = MathF.Max(MathF.Abs(trial.Telemetry.RearLeft.SlipAngleRadians), MathF.Abs(trial.Telemetry.RearRight.SlipAngleRadians)) * 180f / MathF.PI;
            if (position.X > runIn - 10f)
            {
                maxRear = MathF.Max(maxRear, rear);
                maxHeading = MathF.Max(maxHeading, MathF.Abs(yaw) * 180f / MathF.PI);
            }
            if (position.X < runIn + length + runOut) continue;
            finalError = MathF.Abs(position.Y);
            finalRear = rear;
            break;
        }
        bool caught = maxHeading < 60f && finalError < 2.5f && finalRear < 3f;
        return (maxRear, caught ? 1f : 0f, string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"cap max {maxHeading:F0}°, écart final {finalError:F1} m, dérive arrière finale {finalRear:F1}°"));
    }
}
