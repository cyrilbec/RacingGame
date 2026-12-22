using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>
/// Mesures du rapport de ressenti (<c>--feel-report</c>, <see cref="FeelReport"/>) : rampe de limite, pente au centre et échelon de volant.
/// Chaque mesure est isolée (<see cref="Guard"/>) : un échec la marque « non mesurée » sans arrêter les autres. Aucune assertion,
/// aucun hasard, aucune horloge : deux relevés d'un même code donnent les mêmes valeurs. Réutilise la rampe de <c>FfbPhysicalScenarios</c>.
/// </summary>
public sealed partial class FfbPhysicsScenarios
{
    /// <summary>
    /// Toutes les mesures du rapport de ressenti sauf L9, L10, F1 (banc de limite), les rapports <c>REAR_PULL_R*</c> (qui en dépendent) et le coût du pas ;
    /// clés = identifiants de <see cref="FeelReport.Catalog"/>. <paramref name="wants"/> : seules les mesures dont un identifiant est demandé sont lancées.
    /// </summary>
    public IReadOnlyDictionary<string, FeelMeasure> MeasureFeel(Func<string, bool>? wants = null)
    {
        Dictionary<string, FeelMeasure> map = new(StringComparer.Ordinal);
        float saturationSpeed = float.NaN;
        bool rampDone = false;
        void Run(string[] ids, Action measure)
        {
            if (wants is not null && !ids.Any(wants)) return;
            Guard(map, ids, measure);
        }
        // La vitesse de saturation de la rampe sert à la chauffe : calculée une fois, à la demande.
        void EnsureRamp()
        {
            if (rampDone) return;
            rampDone = true;
            (_, _, saturationSpeed) = RampFeel();
        }

        Run(["R98", "LEAD"], () =>
        {
            rampDone = true;
            (float r98, float lead, float speed) = RampFeel();
            saturationSpeed = speed;
            map["R98"] = new FeelMeasure(r98);
            map["LEAD"] = new FeelMeasure(lead);
        });
        Run(["SLOPE"], () => map["SLOPE"] = new FeelMeasure(CentreSlope()));
        Run(["STEP_TQ", "STEP_YAW", "STEP_OVT", "STEP_OVY"], () =>
        {
            (float torque, float yaw, float torqueOver, float yawOver) = StepFeel();
            map["STEP_TQ"] = new FeelMeasure(torque);
            map["STEP_YAW"] = new FeelMeasure(yaw);
            map["STEP_OVT"] = new FeelMeasure(torqueOver);
            map["STEP_OVY"] = new FeelMeasure(yawOver);
        });
        Run(["BUMP_NM", "BUMP_DFZ", "BUMP_DAMP"], () =>
        {
            (float peak, float load, float damping, bool bounded) = ReliefFeel("feel_bosse", RoundedBump(.010f, .25f));
            map["BUMP_NM"] = new FeelMeasure(peak);
            map["BUMP_DFZ"] = new FeelMeasure(load);
            map["BUMP_DAMP"] = new FeelMeasure(damping, bounded ? "borné à la fenêtre de 4 s" : "");
        });
        Run(["KERB_NM", "KERB_NM_P", "KERB_DFZ", "KERB_DAMP"], () =>
        {
            (float peak, float load, float damping, bool bounded) = ReliefFeel("feel_vibreur", [(-.25f, 0f), (0f, 0f), (.045f, .07f), (.4f, .07f), (.85f, 0f)]);
            map["KERB_NM"] = new FeelMeasure(peak);
            map["KERB_NM_P"] = new FeelMeasure(peak * FeelReport.PlayerGain(vehicle));
            map["KERB_DFZ"] = new FeelMeasure(load);
            map["KERB_DAMP"] = new FeelMeasure(damping, bounded ? "borné à la fenêtre de 4 s" : "");
        });
        Run(["GRIP_COLD", "GRIP_HOT", "PRES_PLUS", "PRES_MINUS"], () =>
        {
            (float cold, float hot, float plus, float minus) = TireFeel();
            map["GRIP_COLD"] = new FeelMeasure(cold);
            map["GRIP_HOT"] = new FeelMeasure(hot);
            map["PRES_PLUS"] = new FeelMeasure(plus);
            map["PRES_MINUS"] = new FeelMeasure(minus);
        });
        Run(["WARM_T", "WARM_T60", "WARM_T120", "WARM_T240"], () =>
        {
            EnsureRamp();
            (float seconds, bool bounded, float[] temperatures) = Warmup(saturationSpeed);
            map["WARM_T"] = bounded ? new FeelMeasure(seconds, "fenêtre non atteinte avant 240 s (borne)", NotReached: true) : new FeelMeasure(seconds);
            map["WARM_T60"] = new FeelMeasure(temperatures[0]);
            map["WARM_T120"] = new FeelMeasure(temperatures[1]);
            map["WARM_T240"] = new FeelMeasure(temperatures[2]);
        });
        Run(["SLALOM_REAR", "SLALOM_CAUGHT"], () =>
        {
            (float rear, float caught, string note) = SlalomFeel();
            map["SLALOM_REAR"] = new FeelMeasure(rear);
            map["SLALOM_CAUGHT"] = new FeelMeasure(caught, note);
        });
        MeasureFeelWave2(map, Run);
        return map;
    }

    private static void Guard(Dictionary<string, FeelMeasure> map, string[] ids, Action measure)
    {
        try { measure(); }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or InvalidDataException or ArithmeticException)
        {
            foreach (string id in ids) map[id] = new FeelMeasure(float.NaN, "non mesuré : " + ex.Message);
        }
    }

    /// <summary>Essai de ressenti sur route plate sèche, sans rugosité synthétique, au pas et à la fréquence du rapport.</summary>
    private Trial FeelTrial(string name, TireStartConditions? tires = null)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        return new Trial(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), name, null, Dt, Hz, tires: tires);
    }

    /// <summary>Le plus bas rapport qui garde le moteur sous 65 % de sa zone rouge à cette vitesse : même choix pour les quatre voitures.</summary>
    private int GearFor(float speedMps)
    {
        float[]? ratios = vehicle.ForwardGearRatios;
        if (ratios is not { Length: > 0 }) return 1;
        float wheelRadius = vehicle.WheelRadius(false);
        for (int i = 0; i < ratios.Length; i++)
        {
            float rpm = speedMps / wheelRadius * ratios[i] * vehicle.FinalDriveRatio * 60f / MathF.Tau;
            if (rpm <= .65f * vehicle.EngineRedlineRpm) return i + 1;
        }
        return ratios.Length;
    }

    /// <summary>
    /// Rampe de vitesse à rayon constant (24 m, rapport 1) jusqu'à la saturation de l'essieu avant : R98 (couple de colonne à 98 % du pic d'effort
    /// latéral / maximum, en %), avance du pic de couple sur le pic d'effort latéral (angle de volant, °) et vitesse de saturation (m/s).
    /// La voiture est celle du manifeste, avec sa mécanique de direction.
    /// </summary>
    private (float R98, float LeadDegrees, float SaturationSpeed) RampFeel()
    {
        List<RampSample> ramp = RampToLimit(vehicle, 24f, 11.5f, "feel_rampe", launchTimeoutSeconds: 20f);
        int first = ramp.FindIndex(x => x.Utilization >= .985f);
        if (ramp.Count <= Hz || first < 0) throw new InvalidOperationException("l'essieu avant ne sature pas sur la rampe");
        float fy = ramp.Max(x => x.FrontForce), columnMax = ramp.Max(x => x.Align);
        int peak = Math.Max(0, ramp.FindIndex(x => x.FrontForce >= .98f * fy)), forceIndex = 0, torqueIndex = 0;
        for (int i = 0; i < ramp.Count; i++)
        {
            if (ramp[i].FrontForce > ramp[forceIndex].FrontForce) forceIndex = i;
            if (ramp[i].Align > ramp[torqueIndex].Align) torqueIndex = i;
        }
        float lead = (ramp[forceIndex].WheelAngleRad - ramp[torqueIndex].WheelAngleRad) * 180f / MathF.PI;
        return (ramp[peak].Align / columnMax * 100f, lead, ramp[first].Speed);
    }

    /// <summary>
    /// Pente du couple de colonne autour du centre (N·m par degré de volant, valeur absolue) : volant sinusoïdal de ±0,1 rad à 0,25 Hz à 20 m/s,
    /// trois périodes dont la première est écartée, régression du couple sur l'angle. Elle inclut le frottement et l'hystérésis de la direction.
    /// </summary>
    private float CentreSlope()
    {
        const float speed = 20f, amplitude = .1f, frequency = .25f;
        int gear = GearFor(speed), period = (int)(Hz / frequency);
        Trial trial = FeelTrial("feel_centre");
        trial.Accelerate(speed, 30f, gear);
        double sumAngle = 0, sumTorque = 0, sumAngleSquare = 0, sumProduct = 0;
        int count = 0;
        for (int tick = 0; tick < 3 * period; tick++)
        {
            float angle = amplitude * MathF.Sin(MathF.Tau * frequency * tick * Dt);
            trial.Step(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = angle, Throttle = Math.Clamp(.3f + .3f * (speed - trial.Speed), 0f, 1f) });
            if (tick < period) continue;
            double torque = trial.Torque;
            sumAngle += angle; sumTorque += torque; sumAngleSquare += (double)angle * angle; sumProduct += angle * torque; count++;
        }
        double denominator = count * sumAngleSquare - sumAngle * sumAngle;
        if (!(denominator > 1e-9)) throw new InvalidOperationException("pente au centre : angle de volant sans variation");
        double perRadian = (count * sumProduct - sumAngle * sumTorque) / denominator;
        return (float)(Math.Abs(perRadian) * Math.PI / 180.0);
    }

    /// <summary>
    /// Échelon de 0,25 rad de volant à 30 m/s, 1 s après un roulage droit : temps à 90 % de la valeur établie (moyenne des 0,5 dernières secondes
    /// sur 3 s) du couple de colonne et du lacet, et dépassement de chacun (%).
    /// </summary>
    private (float TorqueMs, float YawMs, float TorqueOvershoot, float YawOvershoot) StepFeel()
    {
        const float speed = 30f, step = .25f;
        int gear = GearFor(speed);
        Trial trial = FeelTrial("feel_echelon");
        trial.Launch(speed, 40f, gear);
        DriverInputs Hold(float angle) => new() { RequestedGear = gear, SteeringWheelAngleRad = angle, Throttle = Math.Clamp(.3f + .3f * (speed - trial.Speed), 0f, 1f) };
        for (int tick = 0; tick < Hz; tick++) trial.Step(Hold(0f));
        float torque0 = trial.Torque, yaw0 = trial.Frame.State.AngularVelocityRadPerSec.Z;
        float[] torque = new float[3 * Hz], yaw = new float[3 * Hz];
        for (int tick = 0; tick < torque.Length; tick++)
        {
            trial.Step(Hold(step));
            torque[tick] = trial.Torque - torque0;
            yaw[tick] = trial.Frame.State.AngularVelocityRadPerSec.Z - yaw0;
        }
        (float torqueMs, float torqueOver) = StepResponse(torque, "couple");
        (float yawMs, float yawOver) = StepResponse(yaw, "lacet");
        return (torqueMs, yawMs, torqueOver, yawOver);
    }

    private (float T90Ms, float OvershootPercent) StepResponse(float[] response, string name)
    {
        int tail = Hz / 2;
        float final = 0f;
        for (int i = response.Length - tail; i < response.Length; i++) final += response[i] / tail;
        if (!(MathF.Abs(final) > 1e-4f)) throw new InvalidOperationException($"échelon : {name} établi nul");
        float sign = MathF.Sign(final), peak = 0f;
        int reached = -1;
        for (int i = 0; i < response.Length; i++)
        {
            float normalized = response[i] * sign / MathF.Abs(final);
            peak = MathF.Max(peak, normalized);
            if (reached < 0 && normalized >= .9f) reached = i;
        }
        if (reached < 0) throw new InvalidOperationException($"échelon : le {name} n'atteint pas 90 % de sa valeur établie");
        return ((reached + 1) * 1000f / Hz, MathF.Max(0f, peak - 1f) * 100f);
    }
}
