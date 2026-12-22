using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

public sealed partial class FfbPhysicsScenarios
{
    public readonly record struct RearSlipStage(float RearSlipRiseDeg, float TimeMs, float TorqueNm, float FrontSlipDeg,
        float FrontUtilization);

    /// <summary>
    /// Power-on oversteer from a steady circle with the steering held. Reports how the wheel torque
    /// moves while the rear axle starts to slide (rear slip angle rising 1, 2, 4 and 8° above steady).
    /// </summary>
    public RearSlipStage[] RearSlipOnset(float direction = 1f, float radius = 20f, float speed = 9f, int gear = 1)
    {
        string side = direction > 0f ? "gauche" : "droite";
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        specs.TractionControl = null;
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), $"derive_ar_{side}", trace, Dt, Hz);
        trial.Accelerate(speed, gear: gear);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, radius * direction);
        float heldSteering = 0f, heldThrottle = 0f;
        int settle = 5 * Hz, averaged = Hz;
        for (int tick = 0; tick < settle; tick++)
        {
            CircleStep(trial, center, radius, speed, direction, gear);
            if (tick < settle - averaged) continue;
            heldSteering += trial.Command.SteeringWheelAngleRad / averaged;
            heldThrottle += trial.Command.Throttle / averaged;
        }

        DriverInputs Hold(float throttle) => new() { RequestedGear = gear, SteeringWheelAngleRad = heldSteering, Throttle = throttle };
        float baseTorque = 0f, baseRear = 0f;
        int baseline = Hz / 4;
        for (int tick = 0; tick < baseline; tick++)
        {
            trial.Step(Hold(heldThrottle));
            baseTorque += trial.Torque / baseline;
            baseRear += RearSlipDeg(trial, direction) / baseline;
        }

        float[] thresholds = [1f, 2f, 4f, 8f];
        RearSlipStage[] stages = new RearSlipStage[thresholds.Length];
        int reached = 0;
        float peakTorque = MathF.Abs(baseTorque);
        for (int tick = 0; tick < 3 * Hz / 2 && reached < thresholds.Length; tick++)
        {
            trial.Step(Hold(1f));
            float rise = RearSlipDeg(trial, direction) - baseRear;
            peakTorque = MathF.Max(peakTorque, MathF.Abs(trial.Torque));
            while (reached < thresholds.Length && rise >= thresholds[reached])
            {
                WheelTelemetry fl = trial.Telemetry.FrontLeft, fr = trial.Telemetry.FrontRight;
                float frontSlip = -direction * (fl.SlipAngleRadians + fr.SlipAngleRadians) * .5f * 180f / MathF.PI;
                stages[reached++] = new(thresholds[reached - 1], (tick + 1) * 1000f / Hz, trial.Torque, frontSlip,
                    MathF.Max(fl.GripUtilization, fr.GripUtilization));
            }
        }

        Console.WriteLine($"  {side} : couple établi {baseTorque:F2} N·m, dérive AR établie {baseRear:F2}°, " +
            $"volant tenu {heldSteering:F3} rad, pic {peakTorque:F2} N·m");
        foreach (RearSlipStage stage in stages[..reached])
            Console.WriteLine($"    +{stage.RearSlipRiseDeg:F0}° AR à {stage.TimeMs:F0} ms : couple {stage.TorqueNm:F2} N·m " +
                $"(Δ {stage.TorqueNm - baseTorque:+0.00;-0.00} N·m), dérive AV {stage.FrontSlipDeg:F2}°, adhérence AV {stage.FrontUtilization:F2}");
        Require(reached == thresholds.Length, $"{side} : l’arrière ne décroche pas sous pleine charge ({reached} seuils atteints)");
        // Le couple reste du côté du contre-braquage (même signe que le rappel établi) et grandit dès +2° à l’arrière. Le critère porte sur ce que
        // reçoivent les mains (colonne × poids de la voiture) : l'ancien rapport de 1,4 dépendait du poids de la colonne. Mesures GT3 R à +2° et
        // +8° : 2,1 N·m à 495 ms et 4,1 N·m à 828 ms avant la campagne (15,65 → 26,49 → 36,96 × 0,19) ; 1,4 N·m à 262 ms et 4,6 N·m à 508 ms
        // depuis (× 0,49). L'arrière part plus vite parce que l'inertie du moteur est passée de 0,27 à 0,125 kg·m² (728 ms à +8° avec 0,27).
        float weight = specs.Cockpit?.SteeringWeight ?? new RacingGame.ForceFeedback.ForceFeedbackSettings().NominalGain;
        float earlyNm = (MathF.Abs(stages[1].TorqueNm) - MathF.Abs(baseTorque)) * weight, lateNm = (MathF.Abs(stages[3].TorqueNm) - MathF.Abs(baseTorque)) * weight;
        Require(stages.All(stage => stage.TorqueNm * baseTorque > 0f) && earlyNm > 1f && lateNm > 4f,
            $"{side} : le couple doit tirer vers le contre-braquage dès le début de dérive ({baseTorque:F2} → {stages[1].TorqueNm:F2} N·m ; aux mains +{earlyNm:F2} N·m à +2°, +{lateNm:F2} N·m à +8°, attendu 1 et 4)");
        // Quand la glisse s’installe (+8°), l’effort latéral avant × chasse mécanique doit soutenir le rappel :
        // un allègement marqué se confondrait avec le sous-virage.
        Require(MathF.Abs(stages[3].TorqueNm) >= .85f * peakTorque,
            $"{side} : le volant s’allège trop quand l’arrière glisse ({MathF.Abs(stages[3].TorqueNm):F2} N·m pour un pic de {peakTorque:F2} N·m)");
        return stages;
    }

    /// <summary>Début de survirage gauche et droite : réponse au volant et symétrie.</summary>
    public void RearSlipOnset()
    {
        RearSlipStage[] left = RearSlipOnset(1f);
        RearSlipStage[] right = RearSlipOnset(-1f);
        for (int i = 0; i < left.Length; i++)
            Require(MathF.Abs(left[i].TorqueNm + right[i].TorqueNm) < .05f * MathF.Abs(left[i].TorqueNm) + .1f,
                $"le miroir gauche–droite diverge à +{left[i].RearSlipRiseDeg:F0}° ({left[i].TorqueNm:F2}/{right[i].TorqueNm:F2} N·m)");
    }

    private static float RearSlipDeg(Trial trial, float direction) =>
        -direction * (trial.Telemetry.RearLeft.SlipAngleRadians + trial.Telemetry.RearRight.SlipAngleRadians) * .5f * 180f / MathF.PI;
}
