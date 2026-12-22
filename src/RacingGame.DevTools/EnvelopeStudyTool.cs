using System.Globalization;
using System.Numerics;
using System.Text;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--envelope-study mode --vehicle id [--stage id]</c> : étude de l'enveloppe mesurée d'une voiture (docs/mesures/indycar-enveloppe.md).
/// Outil de diagnostic : aucune valeur par défaut du jeu ni du manifeste n'est modifiée ; les variantes se font sur une copie des specs.
/// Modes : <c>probe</c> (réglages de la sonde et enveloppe à froid / à chaud), <c>hold</c> (régime établi : vitesse maximale tenue par rayon),
/// <c>ramp</c> (rampe de braquage en boucle ouverte), <c>qss</c> (tour quasi-statique, marge aux murs), <c>sens</c> (sensibilité du tour QSS).
/// </summary>
internal static class EnvelopeStudyTool
{
    public const string Flag = "--envelope-study";
    private const string Usage = "--envelope-study probe|hold|ramp|qss|sens [--vehicle id] [--stage id] [--vehicles dossier] [--stages dossier] [--tires cold|hot] "
        + "[--margin m] [--clearance m] [--fuel kg] [--pedals full|mod] [--out dossier]";
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;
    private const int Hz = 400;
    private const float Dt = 1f / Hz, G = 9.80665f;
    /// <summary>Option --pedals mod : gaz et frein dosés pendant la mesure de l'enveloppe.</summary>
    private static bool _modulate;
    /// <summary>Option --compound : monte (primaire <c>slick</c> par défaut, <c>alternate</c>, <c>wet</c>).</summary>
    private static string? _compound;

    public static int Run(string[] args)
    {
        string mode = "";
        string vehicle = "indycar_2026_road", stage = "long_beach", vehicles = Path.Combine("content", "vehicles"), stages = Path.Combine("content", "stages");
        string tiresOption = "hot", outDirectory = Path.Combine("artifacts", "indycar-enveloppe");
        float margin = 0f, clearance = .4f;
        float? fuel = null;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a == Flag && i + 1 < args.Length) { mode = args[++i]; continue; }
            if (i + 1 >= args.Length) { Console.Error.WriteLine(Usage); return 2; }
            string v = args[++i];
            switch (a)
            {
                case "--vehicle": vehicle = v; break;
                case "--stage": stage = v; break;
                case "--vehicles": vehicles = v; break;
                case "--stages": stages = v; break;
                case "--tires": tiresOption = v; break;
                case "--out": outDirectory = v; break;
                case "--margin": margin = float.Parse(v, C); break;
                case "--clearance": clearance = float.Parse(v, C); break;
                case "--fuel": fuel = float.Parse(v, C); break;
                case "--pedals": _modulate = v == "mod"; break;
                case "--compound": _compound = v; break;
                default: Console.Error.WriteLine(Usage); return 2;
            }
        }
        Directory.CreateDirectory(outDirectory);
        VehicleConfiguration config = VehicleConfigLoader.LoadPackage(Path.Combine(vehicles, vehicle, "vehicle.json")).Physics;
        VehicleSpecs specs = config.ToVehicleSpecs(fuel, null, _compound);
        TireStartConditions? Tires(in VehicleSpecs s) => tiresOption == "cold" ? null : TireStartConditions.Optimal(in s, 20f);
        switch (mode)
        {
            case "probe": Probe(specs); return 0;
            case "hold": Hold(specs, Tires(in specs)); return 0;
            case "ramp": Ramp(specs, Tires(in specs)); return 0;
            case "audit": Audit(specs, Tires(in specs)); return 0;
            case "brake": Brake(specs, Tires(in specs)); return 0;
            case "qss":
                Qss(specs, Tires(in specs), HarnessLoader.LoadStage(stages, stage), margin, clearance, Path.Combine(outDirectory, $"{vehicle}_{stage}_{tiresOption}{(_compound is null ? "" : "_" + _compound)}{(_modulate ? "_mod" : "")}_m{margin:F2}_c{clearance:F2}_profile.csv"));
                return 0;
            case "sens": Sensitivity(config, fuel, HarnessLoader.LoadStage(stages, stage), tiresOption, margin, clearance); return 0;
            default: Console.Error.WriteLine(Usage); return 2;
        }
    }

    private static string Line(string label, string text) => $"{label,-5}{text}";

    private static string Table(CalibrationEnvelope.Envelope e)
    {
        StringBuilder t = new();
        for (int kph = 40; kph <= 300; kph += 20)
            t.Append(string.Create(C, $" {kph}:{e.Acceleration(kph / 3.6f) / G:F2}/{e.Deceleration(kph / 3.6f) / G:F2}"));
        return t.ToString();
    }

    private static string Summary(CalibrationEnvelope.Envelope e) => string.Create(C,
        $"latéral {e.LateralBaseG:F3} g + {e.LateralPerSpeedSqG * 1e4:F3}e-4 g/(m/s)² (à 100 km/h {(e.LateralMps2(100 / 3.6f) / G):F2} g, 200 km/h {(e.LateralMps2(200 / 3.6f) / G):F2} g, 280 km/h {(e.LateralMps2(280 / 3.6f) / G):F2} g), vmax {e.MaxSpeedMps * 3.6f:F1} km/h");

    // ---- probe ---------------------------------------------------------------------------------------------------------------------------------------

    private static void Probe(VehicleSpecs specs)
    {
        Console.WriteLine(string.Create(C, $"SPEC masse {specs.MassKg:F1} kg (pilote {specs.DriverMassKg:F0}, carburant {specs.FuelLoadKg:F1}), empattement {specs.WheelbaseMeters:F3}, voies {specs.FrontTrackMeters:F3}/{specs.RearTrackMeters:F3}, composé {specs.TireCompoundName}"));
        foreach (bool front in new[] { true, false })
        {
            TireModelSettings t = specs.GetTireModel(front);
            SurfacePhysicsProfile p = specs.GetSurfaceProfile(SurfaceType.TarmacDry, front);
            Console.WriteLine(string.Create(C, $"SPEC {(front ? "AV" : "AR")} pneu : pression nominale {t.NominalPressureBar:F2} bar, fenêtre {t.OptimalMinC:F0}-{t.OptimalMaxC:F0} °C, plancher à froid {t.ColdGripFloor:F2}, perte à chaud {t.HotGripLoss:F2}, charge nominale {t.NominalLoadNewtons:F0} N, "
                + $"thermique à nœuds {(t.Thermal.HasValue ? "oui" : "non")} ; profil sec : grip lat {p.LateralGrip:F3}, long {p.LongitudinalGrip:F3}, sensibilité à la charge {p.LoadSensitivity:F2}, glissement au pic {p.PeakSlipAngleRadians * 57.2958f:F1}°"));
        }
        TireStartConditions hot = TireStartConditions.Optimal(in specs, 20f);
        Console.WriteLine(string.Create(C, $"SPEC couverture à chaud (Optimal) : AV {hot.BlanketFrontC:F0} °C, AR {hot.BlanketRearC:F0} °C ; air 20 °C ; sans couverture : pneus à 20 °C au départ"));
        CalibrationEnvelope.Envelope cold = CalibrationEnvelope.MeasureEnvelope(specs, modulatePedals: _modulate);
        Console.WriteLine("ENV  froid (MeasureEnvelope par défaut) : " + Summary(cold));
        Console.WriteLine("ENV  km/h:acc/frein (g)" + Table(cold));
        CalibrationEnvelope.Envelope warm = CalibrationEnvelope.MeasureEnvelope(specs, tires: hot, modulatePedals: _modulate);
        Console.WriteLine("ENV  chaud (couverture au milieu de la fenêtre) : " + Summary(warm));
        Console.WriteLine("ENV  km/h:acc/frein (g)" + Table(warm));
        foreach (float radius in new[] { 25f, 40f, 60f, 80f, 120f, 160f, 250f, 400f })
        {
            float start = MathF.Sqrt(.9f * G * radius);
            (float gc, float vc) = CalibrationEnvelope.Circle(specs, radius, start);
            (float gh, float vh) = CalibrationEnvelope.Circle(specs, radius, start, tires: hot);
            Console.WriteLine(string.Create(C, $"CIRC R {radius,4:F0} m : froid {gc:F2} g à {vc * 3.6f:F0} km/h ; chaud {gh:F2} g à {vh * 3.6f:F0} km/h (départ {start * 3.6f:F0} km/h, rampe 0,25 m/s²)"));
        }
    }

    // ---- hold ----------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Virage établi : monte à la vitesse cible en 6 s puis la tient <paramref name="seconds"/> s sur le rayon ; tenu si l'écart au rayon reste sous 4 m.</summary>
    private static (bool Held, float G, float FrontDeg, float RearDeg, float FrontC, float RearC, float EndSpeed) HoldCorner(VehicleSpecs specs, TireStartConditions? tires, float radius, float speed, float seconds = 10f)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        VehicleSimulator sim = CalibrationEnvelope.Create(specs, tires: tires);
        CalibrationEnvelope.StraightDriver straight = new(sim, specs);
        straight.ReachSpeed(speed * .85f);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float integral = 0, cooldown = 0, throttle = .4f, sumG = 0, sumFront = 0, sumRear = 0, maxFront = 0, maxRear = 0, v = 0;
        int gear = straight.Gear, count = 0;
        int total = (int)((6f + seconds) * Hz), measureFrom = (int)((6f + seconds - 2f) * Hz);
        for (int tick = 0; tick < total; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - radius;
            if (MathF.Abs(error) > 4f) return (false, 0, 0, 0, maxFront, maxRear, v);
            v = state.LinearVelocityMps.Length();
            float target = speed * Math.Min(1f, .85f + tick / (6f * Hz) * .15f);
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float desired = tangent + MathF.Atan(error / (6f + radius * .08f));
            float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            float steer = MathF.Atan(specs.WheelbaseMeters / radius) + headingError * .8f + .004f * integral;
            cooldown = MathF.Max(0, cooldown - Dt);
            if (cooldown <= 0 && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) { gear++; cooldown = .4f; }
            throttle = Math.Clamp(throttle + (target - v) * .6f * Dt, 0f, 1f);
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(throttle + .3f * (target - v), 0f, 1f),
                Brake = Math.Clamp((v - target - 1f) * .15f, 0f, .4f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            maxFront = MathF.Max(maxFront, MathF.Max(state.TireTempFrontLeftC, state.TireTempFrontRightC));
            maxRear = MathF.Max(maxRear, MathF.Max(state.TireTempRearLeftC, state.TireTempRearRightC));
            if (tick >= measureFrom)
            {
                PhysicsTelemetry t = sim.ReadTelemetry();
                sumFront += MathF.Abs(t.FrontLeft.SlipAngleRadians + t.FrontRight.SlipAngleRadians) * 28.65f;
                sumRear += MathF.Abs(t.RearLeft.SlipAngleRadians + t.RearRight.SlipAngleRadians) * 28.65f;
                sumG += v * v / radial.Length() / G;
                count++;
            }
        }
        bool held = v >= .97f * speed;
        return (held, sumG / count, sumFront / count, sumRear / count, maxFront, maxRear, v);
    }

    private static void Hold(VehicleSpecs specs, TireStartConditions? tires)
    {
        Console.WriteLine($"HOLD pneus {(tires is null ? "froids (20 °C)" : "chauds (couverture optimale)")} : vitesse maximale tenue 10 s sur le rayon, par bissection (pas 1 km/h)");
        foreach (float radius in new[] { 25f, 40f, 60f, 90f, 130f, 200f, 300f })
        {
            float lo = 12f, hi = 95f;
            (bool, float, float, float, float, float, float) best = default;
            while ((hi - lo) * 3.6f > 1.5f)
            {
                float mid = (lo + hi) / 2;
                var r = HoldCorner(specs, tires, radius, mid);
                if (r.Held) { lo = mid; best = r; } else hi = mid;
            }
            var (held, g, front, rear, tf, tr, end) = best;
            Console.WriteLine(string.Create(C, $"HOLD R {radius,4:F0} m : {lo * 3.6f:F1} km/h tenus, {g:F2} g établis (dérive AV {front:F1}° AR {rear:F1}°, bande max AV {tf:F0} °C AR {tr:F0} °C) ; perdu à {hi * 3.6f:F1} km/h"));
            _ = held; _ = end;
        }
    }

    // ---- audit ---------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Bilan d'un virage établi près de la limite : charges, appui, efforts latéraux et coefficient d'adhérence effectif par roue.</summary>
    private static void Audit(VehicleSpecs specs, TireStartConditions? tires)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        foreach ((float radius, float kph) in new[] { (40f, 90f), (90f, 147f), (130f, 188f), (200f, 265f) })
        {
            float speed = kph / 3.6f;
            VehicleSimulator sim = CalibrationEnvelope.Create(specs, tires: tires);
            CalibrationEnvelope.StraightDriver straight = new(sim, specs);
            straight.ReachSpeed(speed * .85f);
            VehicleRenderSnapshot state = sim.ReadSnapshot();
            Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
            float integral = 0, cooldown = 0, throttle = .4f;
            int gear = straight.Gear, count = 0;
            double[] fz = new double[4], fy = new double[4], slip = new double[4], util = new double[4], temp = new double[4];
            double down = 0, drag = 0, hf = 0, hr = 0, stall = 0, gSum = 0, front = 0;
            for (int tick = 0; tick < 12 * Hz; tick++)
            {
                Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
                float error = radial.Length() - radius;
                if (MathF.Abs(error) > 4f) break;
                float v = state.LinearVelocityMps.Length();
                float target = speed * Math.Min(1f, .85f + tick / (4f * Hz) * .15f);
                Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
                float yaw = MathF.Atan2(heading.Y, heading.X);
                float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
                float desired = tangent + MathF.Atan(error / (6f + radius * .08f));
                float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
                integral = Math.Clamp(integral + error * Dt, -20f, 20f);
                float steer = MathF.Atan(specs.WheelbaseMeters / radius) + headingError * .8f + .004f * integral;
                cooldown = MathF.Max(0, cooldown - Dt);
                if (cooldown <= 0 && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) { gear++; cooldown = .4f; }
                throttle = Math.Clamp(throttle + (target - v) * .6f * Dt, 0f, 1f);
                sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio, Throttle = Math.Clamp(throttle + .3f * (target - v), 0f, 1f) });
                sim.Step(Dt);
                state = sim.ReadSnapshot();
                if (tick >= 9 * Hz)
                {
                    PhysicsTelemetry t = sim.ReadTelemetry();
                    WheelTelemetry[] w = [t.FrontLeft, t.FrontRight, t.RearLeft, t.RearRight];
                    float[] temps = [state.TireTempFrontLeftC, state.TireTempFrontRightC, state.TireTempRearLeftC, state.TireTempRearRightC];
                    for (int i = 0; i < 4; i++)
                    {
                        fz[i] += w[i].NormalLoadNewtons; fy[i] += MathF.Abs(w[i].LateralForceNewtons);
                        slip[i] += MathF.Abs(w[i].SlipAngleRadians) * 57.2958f; util[i] += w[i].GripUtilization; temp[i] += temps[i];
                    }
                    if (t.Aero is { } a)
                    {
                        down += a.FrontDownforceNewtons + a.RearDownforceNewtons; drag += a.DragNewtons;
                        hf += a.FrontRideHeightMeters * 1000; hr += a.RearRideHeightMeters * 1000; stall += a.Stall01;
                        front += a.FrontDownforceNewtons / MathF.Max(1f, a.FrontDownforceNewtons + a.RearDownforceNewtons);
                    }
                    gSum += v * v / radial.Length() / G;
                    count++;
                }
            }
            if (count == 0) { Console.WriteLine($"AUDIT R {radius} {kph} km/h : voiture sortie du rayon"); continue; }
            double weight = specs.MassKg * G, totalFz = fz.Sum() / count;
            string[] names = ["AVG", "AVD", "ARG", "ARD"];
            Console.WriteLine(string.Create(C, $"AUDIT R {radius:F0} m {kph:F0} km/h : {gSum / count:F2} g ; poids {weight:F0} N, appui {down / count:F0} N (avant {front / count * 100:F0} %), traînée {drag / count:F0} N, hauteurs AV/AR {hf / count:F0}/{hr / count:F0} mm, décrochage {stall / count:F2} ; charge totale {totalFz:F0} N (= {totalFz / weight:F2} poids)"));
            double fyTotal = fy.Sum() / count;
            Console.WriteLine(string.Create(C, $"AUDIT   somme |Fy| des roues {fyTotal:F0} N = {fyTotal / totalFz:F2} de la charge totale ; m·a latéral {specs.MassKg * gSum / count * G:F0} N"));
            for (int i = 0; i < 4; i++)
                Console.WriteLine(string.Create(C, $"AUDIT   {names[i]} : Fz {fz[i] / count:F0} N, Fy {fy[i] / count:F0} N, Fy/Fz {fy[i] / fz[i]:F2}, dérive {slip[i] / count:F1}°, utilisation {util[i] / count:F2}, bande {temp[i] / count:F0} °C"));
        }
    }

    // ---- brake ---------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Freinage depuis 250 km/h, pédale constante, pour des répartitions avant décalées : décélération moyenne (g) par bande de vitesse et axe qui bloque le plus.</summary>
    private static void Brake(VehicleSpecs specs, TireStartConditions? tires)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        int[] centres = [220, 180, 140, 100, 70];
        Console.WriteLine($"BRAKE pneus {(tires is null ? "froids" : "chauds")}, départ 250 km/h, moyenne de la décélération (g) par bande ±10 km/h (frein réellement de la voiture, sans traînée retranchée)");
        foreach (float bias in (Environment.GetEnvironmentVariable("BRAKE_LOW") == "1" ? new[] { 0f } : new[] { -5f, -3f, 0f, 3f, 5f }))
            foreach (float pedal in (Environment.GetEnvironmentVariable("BRAKE_LOW") == "1" ? new[] { .2f, .3f, .4f, .5f } : new[] { .6f, .75f, .9f, 1f }))
            {
                VehicleSimulator sim = CalibrationEnvelope.Create(specs, tires: tires);
                CalibrationEnvelope.StraightDriver driver = new(sim, specs) { Cockpit = new CockpitSelection { BrakeBiasOffsetPercent = bias } };
                driver.ReachSpeed(250f / 3.6f, 120f);
                float previous = sim.ReadSnapshot().LinearVelocityMps.Length();
                double[] sum = new double[centres.Length], front = new double[centres.Length], rear = new double[centres.Length];
                int[] n = new int[centres.Length];
                for (int i = 0; i < 20 * Hz && previous > 12f; i++)
                {
                    driver.Step(0f, pedal, neutral: true);
                    float v = sim.ReadSnapshot().LinearVelocityMps.Length();
                    float kph = v * 3.6f;
                    for (int b = 0; b < centres.Length; b++)
                        if (MathF.Abs(kph - centres[b]) <= 10)
                        {
                            PhysicsTelemetry t = sim.ReadTelemetry();
                            sum[b] += (previous - v) / Dt / G; n[b]++;
                            front[b] += (t.FrontLeft.LongitudinalSlipRatio + t.FrontRight.LongitudinalSlipRatio) / 2;
                            rear[b] += (t.RearLeft.LongitudinalSlipRatio + t.RearRight.LongitudinalSlipRatio) / 2;
                        }
                    previous = v;
                }
                StringBuilder line = new(string.Create(C, $"BRAKE biais {bias:+0;-0;0} pts, pédale {pedal:F2} :"));
                for (int b = 0; b < centres.Length; b++)
                    line.Append(n[b] > 0 ? string.Create(C, $"  {centres[b]}: {sum[b] / n[b]:F2} g (κ AV {front[b] / n[b]:F2} AR {rear[b] / n[b]:F2})") : $"  {centres[b]}: -");
                Console.WriteLine(line);
            }
    }

    // ---- ramp ----------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Rampe de braquage en boucle ouverte à vitesse tenue : pic d'accélération latérale (v × vitesse de rotation de la route suivie par la vitesse).</summary>
    private static void Ramp(VehicleSpecs specs, TireStartConditions? tires, float rateRoadDegPerSecond = .35f)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        Console.WriteLine($"RAMP pneus {(tires is null ? "froids" : "chauds")}, braquage des roues de 0 à croissant {rateRoadDegPerSecond:F2} °/s, vitesse tenue par la pédale (la vitesse peut chuter au pic)");
        foreach (float kph in new[] { 60f, 80f, 100f, 130f, 160f, 200f, 250f })
        {
            VehicleSimulator sim = CalibrationEnvelope.Create(specs, tires: tires);
            CalibrationEnvelope.StraightDriver driver = new(sim, specs);
            float speed = kph / 3.6f;
            driver.ReachSpeed(speed);
            for (int i = 0; i < 3 * Hz; i++) driver.Hold(speed);
            float peak = 0, peakSpeed = 0, peakAngle = 0, peakTime = 0, rearAtPeak = 0, frontAtPeak = 0;
            float t = 0, previousHeading = 0, filtered = 0;
            bool started = false;
            for (; t < 70f; t += Dt)
            {
                float roadDeg = rateRoadDegPerSecond * t;
                driver.SteeringWheelOverrideRad = roadDeg * MathF.PI / 180f * specs.SteeringRatio;
                driver.Hold(speed);
                VehicleRenderSnapshot s = sim.ReadSnapshot();
                Vector3 vel = s.LinearVelocityMps;
                float course = MathF.Atan2(vel.Y, vel.X);
                float v = new Vector2(vel.X, vel.Y).Length();
                if (!started) { previousHeading = course; started = true; continue; }
                float rate = MathF.IEEERemainder(course - previousHeading, MathF.Tau) / Dt;
                previousHeading = course;
                float lateralG = v * MathF.Abs(rate) / G;
                filtered += (lateralG - filtered) * Dt / .15f; // constante de temps 0,15 s
                if (filtered > peak)
                {
                    peak = filtered; peakSpeed = v; peakAngle = roadDeg; peakTime = t;
                    PhysicsTelemetry tel = sim.ReadTelemetry();
                    frontAtPeak = MathF.Abs(tel.FrontLeft.SlipAngleRadians + tel.FrontRight.SlipAngleRadians) * 28.65f;
                    rearAtPeak = MathF.Abs(tel.RearLeft.SlipAngleRadians + tel.RearRight.SlipAngleRadians) * 28.65f;
                }
                else if (t > peakTime + 4f || v < .55f * speed) break;
            }
            Console.WriteLine(string.Create(C, $"RAMP {kph,4:F0} km/h : pic {peak:F2} g à {peakSpeed * 3.6f:F0} km/h, roues {peakAngle:F1}° (t = {peakTime:F1} s), dérive AV {frontAtPeak:F1}° AR {rearAtPeak:F1}°"));
        }
    }

    // ---- qss -----------------------------------------------------------------------------------------------------------------------------------------

    private static LapDriver Qss(VehicleSpecs specs, TireStartConditions? tires, RacingGame.Session.StageSetup stage, float margin, float clearance, string profilePath)
    {
        CalibrationEnvelope.Envelope e = CalibrationEnvelope.MeasureEnvelope(specs, tires: tires, modulatePedals: _modulate);
        LapDriver driver = new(stage, specs, e, margin, clearance);
        Console.WriteLine(string.Create(C, $"QSS  marge au bord {margin:F2} m, dégagement des murs {clearance:F2} m : tour {Format(driver.QuasiSteadySeconds)} ({driver.QuasiSteadySeconds:F3} s) ; {Summary(e)}"));
        Console.WriteLine("QSS  km/h:acc/frein (g)" + Table(e));
        driver.WriteProfile(profilePath);
        StringBuilder csv = new(string.Create(C, $"# lateralBaseG={e.LateralBaseG:F5} lateralPerSpeedSqG={e.LateralPerSpeedSqG:E5} maxSpeedMps={e.MaxSpeedMps:F3}\nv_mps;acc_mps2;dec_mps2\n"));
        for (float v = 0; v <= 100f; v += 1f) csv.Append(string.Create(C, $"{v:F1};{e.Acceleration(v):F4};{e.Deceleration(v):F4}\n"));
        File.WriteAllText(Path.ChangeExtension(profilePath, ".envelope.csv"), csv.ToString());
        return driver;
    }

    private static string Format(float seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return $"{t.Minutes}:{t.Seconds:00}.{t.Milliseconds:000}";
    }

    // ---- sens ----------------------------------------------------------------------------------------------------------------------------------------

    private static void Sensitivity(VehicleConfiguration config, float? fuel, RacingGame.Session.StageSetup stage, string tiresOption, float margin, float clearance)
    {
        VehicleSpecs baseline = config.ToVehicleSpecs(fuel, null, _compound);
        float baseTime = LapWith(baseline, tiresOption, stage, margin, clearance, out CalibrationEnvelope.Envelope baseEnvelope);
        Console.WriteLine(string.Create(C, $"SENS référence : tour {baseTime:F3} s ({Summary(baseEnvelope)})"));
        foreach ((string name, Func<VehicleSpecs> make) in Variants(config, fuel))
        {
            VehicleSpecs v = make();
            float time = LapWith(v, tiresOption, stage, margin, clearance, out CalibrationEnvelope.Envelope e);
            Console.WriteLine(string.Create(C, $"SENS {name,-34} : tour {time:F3} s ({time - baseTime:+0.000;-0.000} s, {(time / baseTime - 1) * 100:+0.00;-0.00} %) ; {Summary(e)}"));
        }
    }

    private static float LapWith(VehicleSpecs specs, string tiresOption, RacingGame.Session.StageSetup stage, float margin, float clearance, out CalibrationEnvelope.Envelope envelope)
    {
        TireStartConditions? tires = tiresOption == "cold" ? null : TireStartConditions.Optimal(in specs, 20f);
        envelope = CalibrationEnvelope.MeasureEnvelope(specs, tires: tires, modulatePedals: _modulate);
        return new LapDriver(stage, specs, envelope, margin, clearance).QuasiSteadySeconds;
    }

    private static IEnumerable<(string, Func<VehicleSpecs>)> Variants(VehicleConfiguration config, float? fuel)
    {
        VehicleSpecs Base() => config.ToVehicleSpecs(fuel, null, _compound);
        yield return ("grip pneu +5 % (lat + long)", () => ScaleGrip(Base(), 1.05f));
        yield return ("grip pneu +10 %", () => ScaleGrip(Base(), 1.10f));
        yield return ("appui +10 %", () => ScaleDownforce(Base(), 1.10f));
        yield return ("appui -10 %", () => ScaleDownforce(Base(), .90f));
        yield return ("traînée +10 %", () => ScaleDrag(Base(), 1.10f));
        yield return ("traînée -10 %", () => ScaleDrag(Base(), .90f));
        yield return ("puissance +10 %", () => ScalePower(Base(), 1.10f));
        yield return ("puissance -10 %", () => ScalePower(Base(), .90f));
        yield return ("masse +5 % (lest, inertie proportionnelle)", () => ScaleMass(Base(), 1.05f));
        yield return ("masse -5 %", () => ScaleMass(Base(), .95f));
        yield return ("freins +10 % (couple)", () => ScaleBrakes(Base(), 1.10f));
    }

    private static VehicleSpecs ScaleGrip(VehicleSpecs s, float k)
    {
        s.TarmacDryProfile = s.TarmacDryProfile with { LateralGrip = s.TarmacDryProfile.LateralGrip * k, LongitudinalGrip = s.TarmacDryProfile.LongitudinalGrip * k };
        if (s.RearSurfaces is { } r)
            s.RearSurfaces = r with { TarmacDry = r.TarmacDry with { LateralGrip = r.TarmacDry.LateralGrip * k, LongitudinalGrip = r.TarmacDry.LongitudinalGrip * k } };
        return s;
    }

    private static VehicleSpecs ScaleDownforce(VehicleSpecs s, float k)
    {
        AeroMapSpec map = s.Aerodynamics!.AeroMap!;
        AeroMapCell[][] cells = map.Cells.Select(row => row.Select(c => c with { DownforceCoefficient = c.DownforceCoefficient * k }).ToArray()).ToArray();
        s.Aerodynamics = s.Aerodynamics with { AeroMap = map with { Cells = cells } };
        return s;
    }

    private static VehicleSpecs ScaleDrag(VehicleSpecs s, float k)
    {
        AerodynamicsSpec a = s.Aerodynamics!;
        s.Aerodynamics = a with
        {
            Body = a.Body! with { DragCoefficient = a.Body!.DragCoefficient * k },
            AeroMap = a.AeroMap! with { DragScale = a.AeroMap!.DragScale * k },
        };
        return s;
    }

    private static VehicleSpecs ScalePower(VehicleSpecs s, float k)
    {
        s.EngineTorqueCurveNm = s.EngineTorqueCurveNm!.Select(p => p with { TorqueNm = p.TorqueNm * k }).ToArray();
        return s;
    }

    private static VehicleSpecs ScaleMass(VehicleSpecs s, float k)
    {
        s.MassKg *= k;
        s.InertiaTensorKgM2 *= k;
        s.InertiaOffDiagonalKgM2 *= k;
        return s;
    }

    private static VehicleSpecs ScaleBrakes(VehicleSpecs s, float k)
    {
        s.FrontBrakeTorqueNm *= k;
        s.RearBrakeTorqueNm *= k;
        return s;
    }
}
