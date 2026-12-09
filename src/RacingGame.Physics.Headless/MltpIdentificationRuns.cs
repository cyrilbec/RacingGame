using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Essais d'identification de <c>ident.json</c> (contrat-export) sur piste plane, pneus portés à leur température de
/// fonctionnement par une montée en charge en cercle (équivalent des deux tours d'échauffement de l'ovale), puis : arrêt,
/// accélération pleine, freinage plein, plateaux aérodynamiques, et un skidpad par vitesse (rampe de braquage de 3 °/s au volant, pneus repartis des couvertures).
/// </summary>
internal static class MltpIdentificationRuns
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz;
    private const float G = 9.80665f;
    private const float RampRadPerSecond = 3f * MathF.PI / 180f;
    private const float WarmRadius = 40f, WarmSpeed = 24f, WarmMaxSeconds = 300f, WarmMinSeconds = 60f, SettledRiseC = .7f;
    private const float SampleEveryTicks = 40f, LongitudinalSampleEveryTicks = 20f;
    private static readonly float[] AeroSpeeds = [20f, 30f, 40f, 50f, 60f, 70f];
    private static readonly float[] SkidSpeeds = [15f, 20f, 25f, 35f, 45f, 50f, 55f, 65f];
    private static readonly float[] GgvSpeeds = [20f, 35f, 50f, 65f];

    public readonly record struct LateralSample(float SlipAngleRad, float LateralForceN, float NormalLoadN, float TireTempC = 0f, float GripFactor = 1f);
    public readonly record struct LongitudinalSample(float SlipRatio, float LongitudinalForceN, float NormalLoadN, float SpeedMps, float TireTempC = 0f, float GripFactor = 1f);
    public readonly record struct AeroPoint(float SpeedMps, float DownforceFrontN, float DownforceRearN, float DragN);
    public sealed record Warmup(float Seconds, float[] TireTempC, float[] OptimalMinC, bool ReachedOptimal, bool Settled, float[]? OptimalMaxC = null);
    public sealed record AxlePair<T>(List<T> Front, List<T> Rear);
    public sealed record SkidpadRun(float SpeedMps, float PeakLateralMps2, float RampSeconds, AxlePair<LateralSample> Axles, float PeakTireLateralMps2 = 0f);

    public static object Identify(in VehicleSpecs source)
    {
        VehicleSpecs specs = source;
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        StraightResult straight = Straight(specs);
        List<SkidpadRun> skidpad = SkidSpeeds.Select(v => Skidpad(specs, v)).ToList();
        // g-g-v mesuré dans les conditions de l'identification (pneus chauds) : ay = pic de la force latérale des pneus / masse
        // (un skidpad par vitesse, ceux déjà faits réutilisés) ; ax+ et ax- = accélération mesurée par tranche dans les mêmes
        // essais que la table de puissance.
        float[] ggvAy = GgvSpeeds.Select(v => (skidpad.FirstOrDefault(s => s.SpeedMps == v) ?? Skidpad(specs, v)).PeakTireLateralMps2).ToArray();
        CalibrationScenarios.Envelope envelope = CalibrationScenarios.MeasureEnvelope(source);
        return new
        {
            schemaVersion = 1,
            warmup = straight.Warmup,
            aero = straight.Aero.Select(a => new { speedMps = a.SpeedMps, downforceFrontN = a.DownforceFrontN, downforceRearN = a.DownforceRearN, dragN = a.DragN }),
            power = new
            {
                speedStepMps = Envelope2, maxDriveForceN = straight.DriveForceN, maxBrakeForceN = straight.BrakeForceN,
                accelerationMps2 = straight.AccelerationMps2, decelerationMps2 = straight.DecelerationMps2,
            },
            skidpad = skidpad.Select(s => new
            {
                speedMps = s.SpeedMps, peakLateralMps2 = s.PeakLateralMps2, rampSeconds = s.RampSeconds,
                front = s.Axles.Front, rear = s.Axles.Rear,
            }),
            longitudinal = new
            {
                traction = new { front = straight.Traction.Front, rear = straight.Traction.Rear },
                braking = new { front = straight.Braking.Front, rear = straight.Braking.Rear },
            },
            ggv = GgvSpeeds.Select(v => new
            {
                speedMps = v, ayMaxMps2 = envelope.LateralMps2(v), axMaxMps2 = envelope.Acceleration(v), axMinMps2 = -envelope.Deceleration(v),
            }),
            ggvWarm = GgvSpeeds.Select((v, i) => new
            {
                speedMps = v, ayMaxMps2 = ggvAy[i], axMaxMps2 = Bin(Smooth(straight.AccelerationMps2), v), axMinMps2 = -Bin(Smooth(straight.DecelerationMps2), v),
            }),
        };
    }

    private const float Envelope2 = 2f;

    /// <summary>Moyenne glissante centrée sur 5 tranches (10 m/s), tronquée aux bords : lisse les creux des changements de rapport,
    /// comme l'outil Python lisse les enveloppes de force (<c>identify.smooth</c>).</summary>
    private static float[] Smooth(float[] a)
    {
        float[] r = new float[a.Length];
        for (int i = 0; i < a.Length; i++)
        {
            int lo = Math.Max(0, i - 2), hi = Math.Min(a.Length - 1, i + 2);
            float sum = 0;
            for (int j = lo; j <= hi; j++) sum += a[j];
            r[i] = sum / (hi - lo + 1);
        }
        return r;
    }

    /// <summary>Table par tranche de 2 m/s (valeur <c>k</c> = vitesse 2k m/s, contrat) interpolée linéairement, comme l'enveloppe de l'outil Python.</summary>
    private static float Bin(float[] table, float v)
    {
        float x = Math.Clamp(v / Envelope2, 0f, table.Length - 1.001f);
        int i = (int)x;
        return float.Lerp(table[i], table[i + 1], x - i);
    }

    private sealed record StraightResult(Warmup Warmup, List<AeroPoint> Aero, float[] DriveForceN, float[] BrakeForceN, float[] AccelerationMps2, float[] DecelerationMps2,
        AxlePair<LongitudinalSample> Traction, AxlePair<LongitudinalSample> Braking);

    /// <summary>Cercle de <see cref="WarmRadius"/> m à <see cref="WarmSpeed"/> m/s jusqu'à ce que les quatre pneus passent leur température
    /// optimale minimale ou se stabilisent (gain de moins de <see cref="SettledRiseC"/> °C en moyenne par tour ; au moins
    /// <see cref="WarmMinSeconds"/> s, au plus <see cref="WarmMaxSeconds"/> s), puis arrêt de la montée en charge au passage au point de
    /// départ (cap +X, sur l'axe) : la voiture repart en ligne droite avec le pilote rectiligne. Un cercle à gauche puis un à droite
    /// (huit tangent) chauffent les deux côtés ; la gomme du solveur plafonne vers 40 °C à cette charge.</summary>
    internal static (VehicleSimulator Sim, CalibrationScenarios.StraightDriver Driver, Warmup Report) Warm(VehicleSpecs specs)
    {
        VehicleSimulator sim = CalibrationScenarios.Create(specs, tires: TireStartConditions.Optimal(in specs, 20f));
        CalibrationScenarios.StraightDriver straight = new(sim, specs);
        straight.ReachSpeed(WarmSpeed);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 origin = new(state.PositionMeters.X, state.PositionMeters.Y);
        float integral = 0, cooldown = 0, throttle = .5f, side = 1f;
        int gear = straight.Gear, tick = 0, lastPass = 0;
        bool hot = false, settled = false;
        float previousMean = 0f;
        float lap = MathF.Tau * WarmRadius / WarmSpeed;
        float[] optimal = [state.TireOptimalTemperatureC.X, state.TireOptimalTemperatureC.X, state.TireOptimalTemperatureC.Z, state.TireOptimalTemperatureC.Z];
        for (; tick < WarmMaxSeconds * Hz; tick++)
        {
            // Huit : un tour à gauche (centre à +Y), un tour à droite (centre à -Y), tous deux tangents au point de départ.
            Vector2 centre = origin + new Vector2(0f, side * WarmRadius);
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - WarmRadius;
            float v = state.LinearVelocityMps.Length();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float tangent = MathF.Atan2(radial.Y, radial.X) + side * MathF.PI * .5f;
            float desired = tangent + side * MathF.Atan(error / (6f + WarmRadius * .08f));
            float headingError = MathF.IEEERemainder(desired - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            float steer = side * MathF.Atan(specs.WheelbaseMeters / WarmRadius) + headingError * .8f + side * .004f * integral;
            cooldown = MathF.Max(0, cooldown - Dt);
            if (cooldown <= 0 && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) { gear++; cooldown = .4f; }
            throttle = Math.Clamp(throttle + (WarmSpeed - v) * .6f * Dt, 0f, 1f);
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(throttle + .3f * (WarmSpeed - v), 0f, 1f), Brake = Math.Clamp((v - WarmSpeed - 1f) * .15f, 0f, .4f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            // Passage au point de départ (angle -side·90° autour du centre) après un tour entier : on change de côté, ou on s'arrête.
            Vector2 after = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            if ((tick - lastPass) * Dt < lap * .8f || MathF.Abs(MathF.IEEERemainder(MathF.Atan2(after.Y, after.X) + side * MathF.PI * .5f, MathF.Tau)) >= .012f) continue;
            lastPass = tick;
            float[] temps = TireTemps(in state);
            hot = temps[0] >= optimal[0] && temps[1] >= optimal[1] && temps[2] >= optimal[2] && temps[3] >= optimal[3];
            float mean = temps.Average();
            settled = mean - previousMean < SettledRiseC;
            previousMean = mean;
            if (tick >= WarmMinSeconds * Hz && (hot || settled)) break;
            side = -side;
            integral = 0;
        }
        straight.Gear = gear;
        state = sim.ReadSnapshot();
        float[] optimalMax = [state.TireOptimalTemperatureC.Y, state.TireOptimalTemperatureC.Y, state.TireOptimalTemperatureC.W, state.TireOptimalTemperatureC.W];
        return (sim, straight, new Warmup(tick * Dt, TireTemps(in state), optimal, hot, settled, optimalMax));
    }

    private static float[] TireTemps(in VehicleRenderSnapshot s) => [s.TireTempFrontLeftC, s.TireTempFrontRightC, s.TireTempRearLeftC, s.TireTempRearRightC];

    private static StraightResult Straight(VehicleSpecs specs)
    {
        (VehicleSimulator sim, CalibrationScenarios.StraightDriver driver, Warmup warm) = Warm(specs);

        // Arrêt puis accélération pleine, toutes vitesses engagées : la force des quatre pneus par tranche de 2 m/s.
        for (int i = 0; i < 40 * Hz && sim.ReadSnapshot().LinearVelocityMps.Length() > .3f; i++) driver.Step(0f, 1f, neutral: true);
        driver.Gear = 1;
        const int bins = 50;
        float[] drive = new float[bins], brake = new float[bins];
        int[] driveCount = new int[bins], brakeCount = new int[bins];
        float[] accel = new float[bins], decel = new float[bins];
        AxlePair<LongitudinalSample> traction = new([], []), braking = new([], []);
        float previous = 0, stable = 0, t = 0;
        int tick = 0;
        while (t < 120f && stable < 2f)
        {
            driver.Step(1f, 0f);
            t += Dt;
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            float v = s.LinearVelocityMps.Length();
            PhysicsTelemetry w = sim.ReadTelemetry();
            int bin = Math.Min(bins - 1, (int)(v / Envelope2));
            drive[bin] += ForceX(in w);
            accel[bin] += (v - previous) / Dt;
            driveCount[bin]++;
            if (tick++ % LongitudinalSampleEveryTicks == 0 && v > 1f) Add(traction, in w, in s, in specs, v);
            stable = (v - previous) / Dt < .05f && v > 20f ? stable + Dt : 0;
            previous = v;
        }
        float vmax = previous;
        for (int i = 0; i < 2 * Hz; i++) driver.Step(0f, 0f, neutral: true);

        // Freinage plein depuis la vitesse maximale : l'ABS tient les roues au pic de glissement.
        previous = sim.ReadSnapshot().LinearVelocityMps.Length();
        tick = 0;
        for (int i = 0; i < 25 * Hz && previous > 2f; i++)
        {
            driver.Step(0f, 1f, neutral: true);
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            float v = s.LinearVelocityMps.Length();
            PhysicsTelemetry w = sim.ReadTelemetry();
            int bin = Math.Min(bins - 1, (int)(v / Envelope2));
            brake[bin] += -ForceX(in w);
            decel[bin] += (previous - v) / Dt;
            brakeCount[bin]++;
            if (tick++ % LongitudinalSampleEveryTicks == 0) Add(braking, in w, in s, in specs, v);
            previous = v;
        }

        // Plateaux aérodynamiques, en montant : arrêt, mise en vitesse, 3 s de stabilisation, 1 s de mesure.
        List<AeroPoint> aero = [];
        for (int i = 0; i < 40 * Hz && sim.ReadSnapshot().LinearVelocityMps.Length() > .3f; i++) driver.Step(0f, 1f, neutral: true);
        driver.Gear = 1;
        foreach (float speed in AeroSpeeds)
        {
            if (speed > vmax - 3f || !driver.ReachSpeed(speed, 60f)) continue;
            for (int i = 0; i < 3 * Hz; i++) driver.Hold(speed);
            float drag = 0, front = 0, rear = 0;
            for (int i = 0; i < Hz; i++)
            {
                driver.Hold(speed);
                AeroTelemetry a = sim.ReadTelemetry().Aero!.Value;
                drag += a.DragNewtons; front += a.FrontDownforceNewtons; rear += a.RearDownforceNewtons;
            }
            aero.Add(new AeroPoint(speed, front / Hz, rear / Hz, drag / Hz));
        }
        return new StraightResult(warm, aero, Mean(drive, driveCount), Mean(brake, brakeCount), Mean(accel, driveCount), Mean(decel, brakeCount), traction, braking);

        static float[] Mean(float[] sum, int[] count)
        {
            int last = Array.FindLastIndex(count, c => c > 0) + 1;
            float[] mean = new float[last];
            for (int i = 0; i < last; i++) mean[i] = count[i] > 0 ? sum[i] / count[i] : i > 0 ? mean[i - 1] : 0f;
            return mean;
        }
    }


    /// <summary>Facteur de grip du solveur pour une roue (température, pression, usure : mêmes lois que <c>VehicleSimulator.TireForces</c>) ;
    /// les efforts divisés par ce facteur sont ceux de la gomme de référence (à sa température optimale, à sa pression nominale).</summary>
    internal static float WheelGrip(in VehicleRenderSnapshot s, in VehicleSpecs specs, int wheel)
    {
        TireModelSettings t = specs.GetTireModel(wheel < 2);
        float temp = wheel switch { 0 => s.TireTempFrontLeftC, 1 => s.TireTempFrontRightC, 2 => s.TireTempRearLeftC, _ => s.TireTempRearRightC };
        float pressure = wheel switch { 0 => s.TirePressureBar.X, 1 => s.TirePressureBar.Y, 2 => s.TirePressureBar.Z, _ => s.TirePressureBar.W };
        float wear = wheel switch { 0 => s.TireWear01.X, 1 => s.TireWear01.Y, 2 => s.TireWear01.Z, _ => s.TireWear01.W };
        float thermal = temp < t.OptimalMinC ? float.Lerp(t.ColdGripFloor, 1f, Math.Clamp((temp - 20f) / MathF.Max(1f, t.OptimalMinC - 20f), 0f, 1f))
            : temp <= t.OptimalMaxC ? 1f : float.Lerp(1f, 1f - t.HotGripLoss, Math.Clamp((temp - t.OptimalMaxC) / 55f, 0f, 1f));
        float pressureGrip = Math.Clamp(1f - MathF.Abs(pressure - t.NominalPressureBar) * t.PressureSensitivity, .75f, 1f);
        return thermal * pressureGrip * Math.Clamp(1f - wear * t.WearGripLoss, 1f - t.WearGripLoss, 1f);
    }

    /// <summary>Facteur de grip d'un essieu : rapport de la somme des efforts à la somme des efforts ramenés à la gomme de référence.</summary>
    private static float AxleGrip(in VehicleRenderSnapshot s, in VehicleSpecs specs, int firstWheel, float forceLeft, float forceRight)
    {
        float gl = WheelGrip(in s, in specs, firstWheel), gr = WheelGrip(in s, in specs, firstWheel + 1);
        float sum = forceLeft + forceRight, reference = forceLeft / gl + forceRight / gr;
        return MathF.Abs(sum) > 1f && MathF.Abs(reference) > 1f && sum / reference > 0f ? sum / reference : .5f * (gl + gr);
    }

    private static float ForceX(in PhysicsTelemetry w) =>
        w.FrontLeft.LongitudinalForceNewtons + w.FrontRight.LongitudinalForceNewtons + w.RearLeft.LongitudinalForceNewtons + w.RearRight.LongitudinalForceNewtons;

    private static void Add(AxlePair<LongitudinalSample> axles, in PhysicsTelemetry w, in VehicleRenderSnapshot s, in VehicleSpecs specs, float speed)
    {
        axles.Front.Add(new((w.FrontLeft.LongitudinalSlipRatio + w.FrontRight.LongitudinalSlipRatio) * .5f,
            w.FrontLeft.LongitudinalForceNewtons + w.FrontRight.LongitudinalForceNewtons, w.FrontLeft.NormalLoadNewtons + w.FrontRight.NormalLoadNewtons, speed,
            (s.TireTempFrontLeftC + s.TireTempFrontRightC) * .5f, AxleGrip(in s, in specs, 0, w.FrontLeft.LongitudinalForceNewtons, w.FrontRight.LongitudinalForceNewtons)));
        axles.Rear.Add(new((w.RearLeft.LongitudinalSlipRatio + w.RearRight.LongitudinalSlipRatio) * .5f,
            w.RearLeft.LongitudinalForceNewtons + w.RearRight.LongitudinalForceNewtons, w.RearLeft.NormalLoadNewtons + w.RearRight.NormalLoadNewtons, speed,
            (s.TireTempRearLeftC + s.TireTempRearRightC) * .5f, AxleGrip(in s, in specs, 2, w.RearLeft.LongitudinalForceNewtons, w.RearRight.LongitudinalForceNewtons)));
    }

    /// <summary>Un skidpad à vitesse régulée : pneus repartis des couvertures (sans échauffement en huit : la gomme chauffe vite à la limite, et au-delà
    /// de 20 % de perte de grip le ramener à la gomme de référence n'est plus fiable, les charges restant celles de l'accélération réelle), volant tourné à
    /// <see cref="RampRadPerSecond"/> depuis zéro (rampe assez rapide pour que la gomme reste proche de 1, assez lente pour que les efforts
    /// des essieux restent quasi stationnaires), jusqu'à ce que l'accélération latérale ramenée à la gomme de référence, lissée, retombe de
    /// 7 % sous son pic, que la dérive moyenne d'un essieu passe 14 °, que la voiture perde 30 % de sa vitesse ou après 900 s. Mesurer ce
    /// pic sur la force brute arrêtait la rampe avant le pic de référence (la gomme chauffée perd du grip pendant la montée).
    /// Virage à gauche ; les grandeurs sont des valeurs absolues.</summary>
    internal static SkidpadRun Skidpad(VehicleSpecs specs, float speed)
    {
        VehicleSimulator sim = CalibrationScenarios.Create(specs, tires: TireStartConditions.Optimal(in specs, 20f));
        CalibrationScenarios.StraightDriver driver = new(sim, specs);
        driver.ReachSpeed(speed);
        for (int i = 0; i < 90 * Hz; i++)
        {
            driver.Hold(speed);
            if (i > 2 * Hz && MathF.Abs(sim.ReadSnapshot().LinearVelocityMps.Length() - speed) < .3f && i > 8 * Hz) break;
        }
        AxlePair<LateralSample> axles = new([], []);
        float steer = 0, throttle = .5f, peak = 0, smooth = 0, peakTire = 0, smoothTire = 0;
        List<float> tireTrace = [];
        int tick = 0;
        for (; tick < 900 * Hz; tick++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            float v = s.LinearVelocityMps.Length();
            throttle = Math.Clamp(throttle + (speed - v) * .6f * Dt, 0f, 1f);
            steer += RampRadPerSecond * Dt;
            driver.SteeringWheelOverrideRad = steer;
            driver.Step(Math.Clamp(throttle + .3f * (speed - v), 0f, 1f), Math.Clamp((v - speed - 1f) * .15f, 0f, .5f));
            s = sim.ReadSnapshot();
            PhysicsTelemetry w = sim.ReadTelemetry();
            float ay = MathF.Abs(s.LinearVelocityMps.Length() * s.AngularVelocityRadPerSec.Z);
            smooth += (ay - smooth) * (Dt / .5f);
            peak = MathF.Max(peak, smooth);
            // Pic de force latérale ramené à la gomme de référence (grip thermique, pression et usure à 1) : la rampe échauffe les pneus.
            float tireAy = MathF.Abs(w.FrontLeft.LateralForceNewtons / WheelGrip(in s, in specs, 0) + w.FrontRight.LateralForceNewtons / WheelGrip(in s, in specs, 1) +
                w.RearLeft.LateralForceNewtons / WheelGrip(in s, in specs, 2) + w.RearRight.LateralForceNewtons / WheelGrip(in s, in specs, 3)) / specs.MassKg;
            smoothTire += (tireAy - smoothTire) * (Dt / .5f);
            tireTrace.Add(tireAy);
            peakTire = MathF.Max(peakTire, smoothTire);
            float frontSlip = MathF.Abs(w.FrontLeft.SlipAngleRadians + w.FrontRight.SlipAngleRadians) * .5f;
            float rearSlip = MathF.Abs(w.RearLeft.SlipAngleRadians + w.RearRight.SlipAngleRadians) * .5f;
            if (tick % SampleEveryTicks == 0)
            {
                axles.Front.Add(new(frontSlip, MathF.Abs(w.FrontLeft.LateralForceNewtons + w.FrontRight.LateralForceNewtons), w.FrontLeft.NormalLoadNewtons + w.FrontRight.NormalLoadNewtons,
                    (s.TireTempFrontLeftC + s.TireTempFrontRightC) * .5f, AxleGrip(in s, in specs, 0, w.FrontLeft.LateralForceNewtons, w.FrontRight.LateralForceNewtons)));
                axles.Rear.Add(new(rearSlip, MathF.Abs(w.RearLeft.LateralForceNewtons + w.RearRight.LateralForceNewtons), w.RearLeft.NormalLoadNewtons + w.RearRight.NormalLoadNewtons,
                    (s.TireTempRearLeftC + s.TireTempRearRightC) * .5f, AxleGrip(in s, in specs, 2, w.RearLeft.LateralForceNewtons, w.RearRight.LateralForceNewtons)));
            }
            bool past = tick > 10 * Hz && smoothTire < peakTire * .93f;
            if (past || frontSlip > 14f * MathF.PI / 180f || rearSlip > 14f * MathF.PI / 180f || v < speed * .7f) break;
        }
        // Pic publié : moyenne centrée sur 0,5 s (comme `skidpad_peaks` de l'outil Python) ; le filtre du critère d'arrêt retarde
        // d'une demi-seconde et sous-estimerait le pic des rampes courtes (haute vitesse).
        int half = Hz / 4;
        double sum = 0;
        for (int i = 0; i < Math.Min(tireTrace.Count, half); i++) sum += tireTrace[i];
        float centred = 0;
        for (int i = 0; i < tireTrace.Count; i++)
        {
            int lo = Math.Max(0, i - half), hi = Math.Min(tireTrace.Count - 1, i + half);
            if (i + half < tireTrace.Count) sum += tireTrace[i + half];
            if (i - half - 1 >= 0) sum -= tireTrace[i - half - 1];
            centred = MathF.Max(centred, (float)(sum / (hi - lo + 1)));
        }
        return new SkidpadRun(speed, peak, tick * Dt, axles, centred);
    }
}
