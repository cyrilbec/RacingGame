using RacingGame.Physics;
using System.Globalization;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.ForceFeedback.Tests;

/// <summary>
/// Boucle fermée volant lâché, voiture arrêtée puis à 100 km/h en ligne droite (sol plat). La base tourne sous le couple demandé par la chaîne
/// de sortie réelle (<see cref="ForceFeedbackProcessor"/>, poids 0,19, base 12 N·m, filtre du joueur au choix) : inertie 0,035 kg·m² (rotor et
/// jante, comme <c>ReleasedWheelStability</c>), angle lu à un pas de codeur de 16 bits sur 900°, chaîne de sortie à 500 Hz (réglage du joueur) et
/// couple appliqué un échantillon après son calcul (retard d'envoi). Le volant, poussé de 0,03 rad au départ, doit se poser : le frottement à
/// vitesse dérivée d'un angle quantifié le faisait chasser autour de l'arrêt (stick-slip, 5,6 mrad crête à crête, 0,06 N·m efficaces).
/// </summary>
internal static class FfbStickSlipScenarios
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>Inertie de la base et de la jante, volant lâché (la même que <c>ReleasedWheelStability</c>), en kg·m².</summary>
    public const float WheelInertiaKgM2 = .035f;
    /// <summary>Cadence de la chaîne de sortie, en Hz (réglage « forceFeedbackHz » du joueur ; elle divise la cadence du solveur).</summary>
    public const int OutputHz = 500;
    /// <summary>Vibration admise au repos : 0,25 % de la pleine échelle de la base (12 N·m), en N·m efficaces autour de la moyenne.</summary>
    public const float MaxTorqueRmsNm = .03f;
    /// <summary>Mouvement admis du volant au repos : huit pas du codeur (2,4e-4 rad), en rad crête à crête.</summary>
    public const float MaxAnglePeakToPeakRad = .002f;

    public readonly record struct Result(float TorqueRmsNm, float TorquePeakNm, float AnglePeakToPeakRad, float AngleRateRmsRadPerSecond);

    /// <summary>Volant lâché, poussé de <paramref name="kickRad"/> au départ, à <paramref name="speedMps"/> (0 = arrêtée, freinée) ; mesure sur les 4 dernières secondes d'un essai de 10 s.</summary>
    public static Result ReleasedWheel(VehicleSpecs specs, float filterHertz, float speedMps, float kickRad = .03f)
    {
        const float totalSeconds = 10f, measureSeconds = 4f;
        VehicleSimulator sim = CalibrationBenchSetup.NewSim(specs, null);
        HandlingBench.SpeedHold hold = new();
        if (speedMps > 0f) HandlingBench.PrepareStraight(sim, specs, speedMps, hold);
        FfbMeter meter = new(specs, CalibrationBenchSetup.Hz, null, new ForceFeedbackSettings(GainRampSeconds: 0f, FilterHertz: filterHertz));
        int hz = CalibrationBenchSetup.Hz, every = hz / OutputHz;
        float dt = 1f / hz, step = LimitBenchMeasures.EncoderStepRadians;
        float angle = kickRad, omega = 0f, applied = 0f, pending = 0f;
        List<float> torque = [], angles = [], rates = [];
        for (int tick = 0; tick < (int)(totalSeconds * hz); tick++)
        {
            (float throttle, float brake) = speedMps > 0f ? hold.Command(HandlingBench.Speed(sim.ReadSnapshot()), speedMps) : (0f, 1f);
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = speedMps > 0f ? HandlingBench.GearFor(speedMps) : 0, SteeringWheelAngleRad = angle, Throttle = throttle, Brake = brake
            });
            sim.Step(dt);
            if (tick % every == 0)
            {
                applied = pending; // un échantillon de retard entre le calcul et l'application au rotor
                (float total, _) = meter.Update(sim.ReadSnapshot().ForceFeedback, MathF.Round(angle / step) * step, every);
                pending = Math.Clamp(total, -12f, 12f);
            }
            omega += applied / WheelInertiaKgM2 * dt;
            angle += omega * dt;
            if (tick < (int)((totalSeconds - measureSeconds) * hz)) continue;
            torque.Add(applied); angles.Add(angle); rates.Add(omega);
        }
        float mean = torque.Average();
        return new(MathF.Sqrt(torque.Sum(x => (x - mean) * (x - mean)) / torque.Count), torque.Max(x => MathF.Abs(x - mean)),
            angles.Max() - angles.Min(), MathF.Sqrt(rates.Sum(x => x * x) / rates.Count));
    }

    /// <summary>Volant lâché à l'arrêt et à 100 km/h (ou aux vitesses données), filtre du joueur à 0, 10 et 25 Hz : le volant se pose, sans vibration entretenue à la base.</summary>
    public static void Verify(VehicleConfiguration configuration, params float[] speedsKmh)
    {
        VehicleSpecs specs = CalibrationBenchSetup.SpecsFor(configuration, 0);
        List<string> failures = [];
        foreach (float speed in (speedsKmh.Length > 0 ? speedsKmh : [0f, 100f]).Select(kmh => kmh / 3.6f))
            foreach (float filter in new[] { 0f, 10f, 25f })
            {
                Result r = ReleasedWheel(specs, filter, speed);
                Console.WriteLine(string.Create(C, $"  {speed * 3.6f:F0} km/h, filtre {filter:F0} Hz : couple à la base {r.TorqueRmsNm:F3} N·m efficaces (pic {r.TorquePeakNm:F2}), volant {r.AnglePeakToPeakRad * 1000f:F1} mrad crête à crête, {r.AngleRateRmsRadPerSecond:F3} rad/s"));
                if (r.TorqueRmsNm > MaxTorqueRmsNm || r.AnglePeakToPeakRad > MaxAnglePeakToPeakRad)
                    failures.Add(string.Create(C, $"{speed * 3.6f:F0} km/h filtre {filter:F0} Hz : {r.TorqueRmsNm:F3} N·m efficaces, {r.AnglePeakToPeakRad * 1000f:F1} mrad"));
            }
        if (failures.Count > 0)
            throw new InvalidOperationException($"volant lâché : vibration entretenue (limites {MaxTorqueRmsNm:F2} N·m efficaces, {MaxAnglePeakToPeakRad * 1000f:F0} mrad) : {string.Join(" ; ", failures)}");
    }
}
