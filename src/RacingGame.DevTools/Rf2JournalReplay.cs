using System.Globalization;
using System.Numerics;
using System.Text;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--rf2-replay</c> : rejoue un tour enregistré dans rFactor 2 (journal <c>telemetrie.csv</c>) avec une voiture du jeu, en boucle fermée, sur sol plat sec.
/// Le pilote automatique suit la trajectoire (x, z) du tour et la vitesse rF2 à chaque abscisse curviligne ; la sortie CSV sert à comparer le couple au volant
/// virage par virage (<c>tools/rf2/rf2_compare.py</c>).
/// </summary>
/// <remarks>
/// Repère : rF2 a y vertical, plan horizontal (x, z). Le jeu a Z vertical, X devant, Y à gauche (virage à gauche = lacet positif).
/// Choix : X = x, Y = sgn·z, sgn = ±1 choisi pour que la trajectoire ne soit pas en miroir : le volant rF2 est positif à droite (<c>session.json</c>),
/// donc sgn rend la corrélation entre l'angle volant rF2 et la courbure signée négative (virage à droite = courbure négative).
/// Construction de la référence (reprise à l'identique par le script Python) : points du tour sans doublons (&lt; 2 cm), boucle fermée, départ au point le plus lent,
/// rééchantillonnage linéaire par abscisse curviligne au pas ≈ 0,5 m (longueur / arrondi), puis 3 passes de moyenne glissante circulaire sur 7 points (x, y), cap par
/// différence centrée, courbure par différence centrée du cap, 1 passe de moyenne sur 5 points.
/// </remarks>
internal static partial class Rf2JournalReplay
{
    internal const string Usage = "--rf2-replay dossier_journal --vehicle id [--lap N] [--out fichier.csv] [--passes N] [--grip-margin 0.95]";
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;
    private const double TargetStepMeters = .5, BlendMeters = 100;
    /// <summary>Part de l'adhérence latérale mesurée (pneus froids) que le profil de vitesse utilise ; option --grip-margin.</summary>
    private static double GripMargin = .95;
    private const int Hz = CalibrationBenchSetup.Hz;
    private const float Dt = CalibrationBenchSetup.Dt;
    private const double SampleHz = 48.5;
    private const double RunUpMeters = 250, SlipSoft = .09, BrakeMargin = .95, FeedbackOmega = 3.5, Zeta = .9, YawDamping = 1.0, KInt = 5e-6, CurvInt = 2.0;

    public static int Run(string[] args)
    {
        string? vehiclesDirectory = null, journal = null, vehicle = null, outPath = null;
        int? lapOption = null;
        int passes = 8;
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length) { Console.Error.WriteLine(Usage); return 2; }
            switch (args[i])
            {
                case "--vehicles": vehiclesDirectory = args[i + 1]; break;
                case "--rf2-replay": journal = args[i + 1]; break;
                case "--vehicle": vehicle = args[i + 1]; break;
                case "--out": outPath = args[i + 1]; break;
                case "--grip-margin" when double.TryParse(args[i + 1], NumberStyles.Float, C, out double margin) && margin > .5 && margin < 1.5: GripMargin = margin; break;
                case "--passes" when int.TryParse(args[i + 1], NumberStyles.Integer, C, out int count) && count >= 1: passes = count; break;
                case "--lap" when int.TryParse(args[i + 1], NumberStyles.Integer, C, out int lap): lapOption = lap; break;
                default: Console.Error.WriteLine(Usage); return 2;
            }
        }
        if (journal is null || vehicle is null) { Console.Error.WriteLine(Usage); return 2; }
        try
        {
            vehiclesDirectory ??= Path.Combine("content", "vehicles");
            string manifest = Path.Combine(vehiclesDirectory, vehicle, "vehicle.json");
            if (!File.Exists(manifest)) { Console.Error.WriteLine($"Véhicule introuvable : {manifest}."); return 2; }
            VehicleSpecs specs = VehicleConfigLoader.LoadPackage(manifest).Physics.ToVehicleSpecs();

            Table table = Table.Read(Path.Combine(journal, "telemetrie.csv"));
            (int lapNumber, int from, int to) = ChooseLap(table, lapOption);
            Reference reference = Reference.Build(table, from, to);
            outPath ??= Path.Combine("artifacts", "rf2-replay", $"{vehicle}-{Path.GetFileName(Path.TrimEndingDirectorySeparator(journal))}-tour{lapNumber}.csv");
            string? directory = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (directory is not null) Directory.CreateDirectory(directory);
            Console.WriteLine(string.Create(C, $"RF2  tour {lapNumber} : {to - from + 1} échantillons, durée {reference.LapSeconds:F2} s, longueur {reference.Length:F0} m, départ au point le plus lent ({reference.V[0] * 3.6:F0} km/h), miroir Y {(reference.Sign > 0 ? "non" : "oui (z → -Y)")}"));
            Drive(specs, reference, outPath, passes);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or FormatException or KeyNotFoundException)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
    }

    // ---- journal --------------------------------------------------------------------------------------------------------------------------------------------

    private static double Wrap(double angle) => Math.IEEERemainder(angle, 2 * Math.PI);

    // ---- pilote ----------------------------------------------------------------------------------------------------------------------------------------------

    private readonly record struct Sample(double S, double T, double SpeedKmh, double TargetKmh, int Gear, double Throttle, double Brake, double WheelDeg, double RoadDeg,
        double ColumnNm, double Ay, double Ax, double FrontLoadN, double SlipDeg, double Lateral, double X, double Y, double YawRate);

    /// <summary>Passe de pilotage ; <paramref name="scale"/> multiplie la vitesse cible par abscisse (apprentissage de la vitesse tenable d'une passe à l'autre).</summary>
    private sealed record Pass(List<Sample> Samples, double LapSeconds, double SpinAt, bool Spun, bool Finished, double[] LossAt);

    private static void Drive(VehicleSpecs specs, Reference reference, string outPath, int passes)
    {
        double[] scale = Enumerable.Repeat(1d, reference.N).ToArray();
        CalibrationEnvelope.Envelope envelope = CalibrationEnvelope.MeasureEnvelope(specs, tires: TireStartConditions.Optimal(in specs, 20f));
        Console.WriteLine(string.Create(C, $"JEU  enveloppe mesurée : adhérence latérale {envelope.LateralBaseG:F2} g + {envelope.LateralPerSpeedSqG * 1000:F3} g par (m/s)² ·1e-3, vitesse maximale {envelope.MaxSpeedMps * 3.6f:F0} km/h, freinage à 70 m/s {envelope.Deceleration(70) / 9.80665f:F2} g, à 30 m/s {envelope.Deceleration(30) / 9.80665f:F2} g"));
        Pass best = null!;
        double[] lastCap = [];
        for (int attempt = 1; attempt <= passes; attempt++)
        {
            double[] cap = TenableSpeed(reference, scale, envelope);
            lastCap = cap;
            Pass pass = DrivePass(specs, reference, cap);
            best = pass;
            bool trouble = pass.Spun || !pass.Finished || pass.Samples.Any(s => Math.Abs(s.Lateral) > 3);
            Console.WriteLine(string.Create(C, $"PASSE {attempt} : {(pass.Finished ? "tour terminé" : "interrompue à s = " + pass.SpinAt.ToString("F0", C) + " m")}, écart max {(pass.Samples.Count == 0 ? 0 : pass.Samples.Max(s => Math.Abs(s.Lateral))):F2} m"));
            if (!trouble || attempt == passes) break;
            // Vitesse tenable : là où la voiture a quitté la trajectoire (écart > 3 m ou tête-à-queue), la cible baisse de 6 % sur les 80 m qui précèdent.
            bool changed = false;
            double lastFlag = double.NegativeInfinity;
            foreach (Sample sample in pass.Samples)
            {
                if (Math.Abs(sample.Lateral) <= 3 || sample.S - lastFlag < 40) continue;
                lastFlag = sample.S;
                for (double s = sample.S - 80; s <= sample.S; s += reference.Ds)
                {
                    int j = ((int)Math.Round(s / reference.Ds) % reference.N + reference.N) % reference.N;
                    scale[j] *= .94; changed = true;
                }
            }
            if (!pass.Finished && pass.Spun)
                for (double s = pass.SpinAt - 100; s <= pass.SpinAt; s += reference.Ds)
                {
                    int j = ((int)Math.Round(s / reference.Ds) % reference.N + reference.N) % reference.N;
                    scale[j] *= .92; changed = true;
                }
            if (!changed) break;
        }
        Write(outPath, best);
        WriteReference(Path.ChangeExtension(outPath, ".reference.csv"), reference, lastCap);
        Report(reference, best, lastCap, outPath);
    }

    private static Pass DrivePass(VehicleSpecs specs, Reference reference, double[] cap)
    {
        VehicleSimulator sim = CalibrationEnvelope.Create(specs, tires: TireStartConditions.Optimal(in specs, 20f));
        double psi0 = reference.AtAngle(0), x0 = reference.X[0], y0 = reference.Y[0];
        Vector3 start = new((float)(x0 - Math.Cos(psi0) * RunUpMeters), (float)(y0 - Math.Sin(psi0) * RunUpMeters), specs.CenterOfMassHeightMeters - .03f);
        sim.ResetVehicle(start, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)psi0));
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < Hz; i++) sim.Step(Dt);

        int topGear = specs.ForwardGearRatios?.Length ?? 1;
        float maxWheel = specs.SteeringRatio * specs.EffectiveMaximumRoadWheelAngleRadians;
        double wheelbase = specs.WheelbaseMeters;
        double sp = -RunUpMeters, speedIntegral = 0, lateralIntegral = 0, curvatureIntegral = 0, t0 = double.NaN, nextSample = 0, lapSeconds = 0;
        List<Sample> samples = [];
        double[] lossAt = new double[reference.N];
        bool spun = false, finished = false;
        double spinAt = 0, tickTime = 0, maxTime = reference.LapSeconds * 2.5 + 40;
        double previousLateral = 0, rearSlip = 0;
        VehicleRenderSnapshot s0 = sim.ReadSnapshot();
        for (long tick = 0; tick * Dt < maxTime; tick++)
        {
            VehicleRenderSnapshot s = tick == 0 ? s0 : sim.ReadSnapshot();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            double yaw = Math.Atan2(heading.Y, heading.X), px = s.PositionMeters.X, py = s.PositionMeters.Y;
            double v = HandlingBench.Speed(s);

            // Abscisse du pied de la perpendiculaire (deux itérations de Newton à partir de la dernière).
            sp += v * Dt;
            for (int it = 0; it < 3; it++)
            {
                Point(reference, sp, out double qx, out double qy, out double qpsi, out _);
                sp += (px - qx) * Math.Cos(qpsi) + (py - qy) * Math.Sin(qpsi);
            }
            Point(reference, sp, out double cx, out double cy, out double cpsi, out _);
            double lateral = Math.Cos(cpsi) * (py - cy) - Math.Sin(cpsi) * (px - cx);        // positif à gauche de la trajectoire
            double headingError = Wrap(cpsi - yaw);

            // Direction : retour d'état dans le repère de la trajectoire (écart latéral e, cap relatif) sur la courbure de la trajectoire à ~0,2 s devant ;
            // pôles du retour : pulsation 1,6 rad/s, amortissement 0,9 (gains a1 = ω²/v², a2 = 2ζω/v) ; intégrale lente de l'écart ;
            // intégrale de la courbure réelle (lacet / vitesse) qui apprend le sous-virage ; contre-braquage au-delà de 8° de dérapage.
            double vc = Math.Max(v, 8), look = Math.Max(2, v * .2);
            Point(reference, sp + look, out _, out _, out _, out double kappa);
            lateralIntegral = Math.Clamp(lateralIntegral + lateral * v * Dt, -150, 150);
            double a1 = FeedbackOmega * FeedbackOmega / (vc * vc), a2 = 2 * Zeta * FeedbackOmega / vc;
            double kappaCommand = kappa - a1 * lateral + a2 * headingError - KInt * lateralIntegral;
            double miss = lateral;
            double course = Math.Atan2(s.LinearVelocityMps.Y, s.LinearVelocityMps.X), sideslip = v > 4 ? Wrap(course - yaw) : 0;
            double counter = Math.Sign(sideslip) * Math.Max(0, Math.Abs(sideslip) - 8 * Math.PI / 180);
            double yawCurvature = v > 3 ? s.AngularVelocityRadPerSec.Z / v : kappaCommand;
            if (v > 8) curvatureIntegral = Math.Clamp(curvatureIntegral + CurvInt * (kappaCommand - yawCurvature) * wheelbase * Dt, -.12, .12);
            double road = Math.Atan(wheelbase * kappaCommand) + curvatureIntegral + YawDamping * wheelbase * (kappaCommand - yawCurvature) + .8 * counter;
            double wheel = Math.Clamp(road * specs.SteeringRatio, -maxWheel, maxWheel);

            // Vitesse : profil tenable (vitesse rF2 bornée par ce que le freinage de la voiture permet) à l'abscisse en avant (0,1 s) ; PI sur les gaz, frein proportionnel.
            double ahead = sp + Math.Max(0, v * .10);
            double sSafe = Math.Max(0, ahead);
            double target = reference.At(cap, sSafe);
            double error = target - v;
            speedIntegral = Math.Clamp(speedIntegral + .15 * error * Dt, -.5, .6);
            double ffThrottle = reference.At(reference.Throttle, sSafe);
            double throttle, brake;
            if (sp < 0)
            {
                // Élan : cible = vitesse du point de départ, gaz progressifs.
                double hold = reference.V[0];
                throttle = Math.Clamp(.6 * (hold - v) + .3, 0, 1);
                brake = v > hold + 2 ? Math.Clamp((v - hold - 2) * .1, 0, .6) : 0;
                target = hold; speedIntegral = 0;
            }
            else if (error < -.3)
            {
                throttle = 0;
                brake = Math.Clamp((-error - .3) * .25, 0, 1);
                speedIntegral = Math.Max(0, speedIntegral * .98);
            }
            else
            {
                throttle = Math.Clamp(ffThrottle * .9 + .35 * error + speedIntegral, 0, 1);
                brake = 0;
            }
            int gear = Math.Clamp((int)reference.AtGear(sSafe), 1, topGear);
            if (sp < 0) gear = v < 6 ? 1 : Math.Clamp((int)reference.AtGear(0), 1, topGear);

            // Le pilote retire les gaz quand les roues arrière patinent (la voiture n'a pas d'antipatinage) : même règle que HandlingBench.PrepareStraight.
            throttle *= Math.Clamp(1 - (rearSlip - SlipSoft) / .06, 0, 1);
            sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = (float)wheel, Throttle = (float)throttle, Brake = (float)brake });
            sim.Step(Dt);
            tickTime = (tick + 1) * Dt;
            s = sim.ReadSnapshot();
            PhysicsTelemetry after = sim.ReadTelemetry();
            rearSlip = (after.RearLeft.LongitudinalSlipRatio + after.RearRight.LongitudinalSlipRatio) * .5;

            if (sp >= 0 && double.IsNaN(t0)) { t0 = tickTime; nextSample = 0; }
            if (!double.IsNaN(t0))
            {
                double t = tickTime - t0;
                if (t >= nextSample)
                {
                    nextSample += 1d / SampleHz;
                    PhysicsTelemetry telemetry = sim.ReadTelemetry();
                    Vector3 h = Vector3.Transform(Vector3.UnitX, s.Orientation);
                    double yawNow = Math.Atan2(h.Y, h.X);
                    double mass = telemetry.VehicleMassKg > 0 ? telemetry.VehicleMassKg : specs.MassKg;
                    double ay = (-Math.Sin(yawNow) * telemetry.TotalForceNewtons.X + Math.Cos(yawNow) * telemetry.TotalForceNewtons.Y) / mass;
                    double ax = (Math.Cos(yawNow) * telemetry.TotalForceNewtons.X + Math.Sin(yawNow) * telemetry.TotalForceNewtons.Y) / mass;
                    samples.Add(new Sample(sp, t, HandlingBench.Speed(s) * 3.6, target * 3.6, gear, throttle, brake, wheel * 180 / Math.PI,
                        (telemetry.FrontLeft.SteeringAngleRadians + telemetry.FrontRight.SteeringAngleRadians) * .5 * 180 / Math.PI,
                        s.ForceFeedback?.SteeringWheelTorqueNm ?? 0f, ay, ax, telemetry.FrontLeft.NormalLoadNewtons + telemetry.FrontRight.NormalLoadNewtons,
                        (telemetry.FrontLeft.SlipAngleRadians + telemetry.FrontRight.SlipAngleRadians) * .5 * 180 / Math.PI, lateral, px, py, s.AngularVelocityRadPerSec.Z));
                }
            }

            // Tête-à-queue (dérive > 70° à plus de 5 m/s) ou perte de la piste (> 20 m) : arrêt propre.
            Vector3 velocity = s.LinearVelocityMps;
            double slip = Math.Abs(Wrap(Math.Atan2(velocity.Y, velocity.X) - Math.Atan2(Vector3.Transform(Vector3.UnitX, s.Orientation).Y, Vector3.Transform(Vector3.UnitX, s.Orientation).X)));
            if (sp >= 0 && ((slip > 70 * Math.PI / 180 && v > 5) || Math.Abs(lateral) > 20))
            {
                spun = true; spinAt = sp;
                break;
            }
            previousLateral = lateral;
            if (sp >= reference.Length) { lapSeconds = tickTime - t0; finished = true; break; }
        }
        _ = previousLateral;
        return new Pass(samples, lapSeconds, spinAt, spun, finished, lossAt);
    }

    /// <summary>
    /// Profil de vitesse tenable par la voiture : vitesse rF2 × <paramref name="scale"/>, bornée par l'adhérence latérale mesurée (<see cref="CalibrationEnvelope.MeasureEnvelope"/>,
    /// marge <see cref="GripMargin"/>), puis balayages arrière (freinage) et avant (accélération) avec l'enveloppe mesurée, l'effort longitudinal réduit par l'adhérence
    /// latérale déjà utilisée (ellipse de frottement). Deux tours de circuit pour fermer la boucle.
    /// </summary>
    private static double[] TenableSpeed(Reference r, double[] scale, CalibrationEnvelope.Envelope envelope)
    {
        double[] cap = new double[r.N];
        double perSpeedSq = envelope.LateralPerSpeedSqG * 9.80665 * GripMargin, baseAcceleration = envelope.LateralBaseG * 9.80665 * GripMargin;
        for (int j = 0; j < r.N; j++)
        {
            double curvature = Math.Abs(r.Kappa[j]), limit = double.PositiveInfinity;
            if (curvature > perSpeedSq) limit = Math.Sqrt(baseAcceleration / (curvature - perSpeedSq));
            cap[j] = Math.Min(r.V[j] * scale[j], limit);
        }
        double Used(int j, double v) => Math.Clamp(v * v * Math.Abs(r.Kappa[j]) / Math.Max(1e-6, envelope.LateralMps2((float)v) * GripMargin), 0, 1);
        double Spare(int j, double v) => Math.Max(.15, Math.Sqrt(1 - Math.Pow(Used(j, v), 2)));
        for (int sweep = 0; sweep < 2 * r.N; sweep++)
        {
            int j = ((r.N - 1 - sweep) % r.N + r.N) % r.N, next = (j + 1) % r.N;
            double vn = cap[next], limit = Math.Sqrt(vn * vn + 2 * BrakeMargin * envelope.Deceleration((float)vn) * Spare(j, vn) * r.Ds);
            if (limit < cap[j]) cap[j] = limit;
        }
        for (int sweep = 0; sweep < 2 * r.N; sweep++)
        {
            int j = sweep % r.N, next = (j + 1) % r.N;
            double v = cap[j], limit = Math.Sqrt(v * v + 2 * envelope.Acceleration((float)v) * Spare(j, v) * r.Ds);
            if (limit < cap[next]) cap[next] = limit;
        }
        return cap;
    }

    /// <summary>Point de la trajectoire à l'abscisse s : droite d'élan avant 0, circuit cyclique ensuite.</summary>
    private static void Point(Reference r, double s, out double x, out double y, out double psi, out double kappa)
    {
        if (s < 0)
        {
            psi = r.AtAngle(0); x = r.X[0] + Math.Cos(psi) * s; y = r.Y[0] + Math.Sin(psi) * s; kappa = 0;
            return;
        }
        x = r.At(r.X, s); y = r.At(r.Y, s); psi = r.AtAngle(s); kappa = r.At(r.Kappa, s);
    }

    // ---- sortie ----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Write(string path, Pass pass)
    {
        StringBuilder text = new();
        text.Append("s_m,t_s,vitesse_kmh,cible_kmh,rapport,gaz,frein,angle_volant_deg,angle_roue_av_deg,couple_colonne_nm,ay_mps2,ax_mps2,charge_av_n,derive_av_deg,ecart_lateral_m,pos_x_m,pos_y_m,lacet_rads\n");
        foreach (Sample s in pass.Samples)
            text.Append(string.Create(C, $"{s.S:F2},{s.T:F4},{s.SpeedKmh:F3},{s.TargetKmh:F3},{s.Gear},{s.Throttle:F4},{s.Brake:F4},{s.WheelDeg:F3},{s.RoadDeg:F4},{s.ColumnNm:F4},{s.Ay:F4},{s.Ax:F4},{s.FrontLoadN:F1},{s.SlipDeg:F4},{s.Lateral:F4},{s.X:F3},{s.Y:F3},{s.YawRate:F5}\n"));
        File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
    }

    /// <summary>Trajectoire de référence rééchantillonnée (s, x, y, cap, courbure, vitesse, temps, rapport, pédales rF2) : le script de comparaison en vérifie sa propre reconstruction.</summary>
    private static void WriteReference(string path, Reference r, double[] cap)
    {
        StringBuilder text = new();
        text.Append("s_m,x_m,y_m,cap_rad,courbure_1pm,vitesse_kmh,t_s,rapport,gaz,frein,tenable_kmh\r\n");
        for (int j = 0; j < r.N; j++)
            text.Append(string.Create(C, $"{j * r.Ds:F2},{r.X[j]:F3},{r.Y[j]:F3},{r.Psi[j]:F5},{r.Kappa[j]:F6},{r.V[j] * 3.6:F3},{r.Time[j]:F4},{r.Gear[j]:F0},{r.Throttle[j]:F3},{r.Brake[j]:F3},{cap[j] * 3.6:F3}\r\n"));
        File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
    }

    private static void Report(Reference reference, Pass pass, double[] cap, string outPath)
    {
        List<Sample> samples = pass.Samples;
        if (samples.Count == 0) { Console.WriteLine("RESULTAT aucun échantillon."); return; }
        double rms = Math.Sqrt(samples.Average(s => s.Lateral * s.Lateral)), max = samples.Max(s => Math.Abs(s.Lateral));
        double[] diff = samples.Select(s => s.SpeedKmh - reference.At(reference.V, Math.Min(s.S, reference.Length - 1e-6)) * 3.6).ToArray();
        double[] absDiff = diff.Select(Math.Abs).OrderBy(v => v).ToArray();
        double median = diff.OrderBy(v => v).ElementAt(diff.Length / 2);
        int excursions = 0;
        bool outside = false;
        foreach (Sample s in samples)
        {
            if (Math.Abs(s.Lateral) > 5 && !outside) { excursions++; outside = true; }
            else if (Math.Abs(s.Lateral) <= 5) outside = false;
        }
        int limited = Enumerable.Range(0, reference.N).Count(j => cap[j] < reference.V[j] - 2 / 3.6);
        Console.WriteLine(string.Create(C, $"RESULTAT durée rF2 {reference.LapSeconds:F2} s, durée jeu {(pass.Finished ? pass.LapSeconds.ToString("F2", C) : "tour non terminé")} s"));
        Console.WriteLine(string.Create(C, $"RESULTAT écart latéral RMS {rms:F2} m, max {max:F2} m (critère RMS < 0,5 m : {(rms < .5 ? "tenu" : "NON tenu")})"));
        Console.WriteLine(string.Create(C, $"RESULTAT écart de vitesse (jeu - rF2) médian {median:F2} km/h, |écart| médian {absDiff[absDiff.Length / 2]:F2} km/h, p95 {absDiff[(int)(absDiff.Length * .95)]:F2} km/h (critère ±2 km/h : {(Math.Abs(median) <= 2 ? "tenu" : "NON tenu")})"));
        Console.WriteLine(string.Create(C, $"RESULTAT sorties de piste (écart > 5 m) {excursions}, tête-à-queue {(pass.Spun ? "oui à s = " + pass.SpinAt.ToString("F0", C) + " m (arrêt)" : "non")}"));
        Console.WriteLine(string.Create(C, $"RESULTAT vitesse tenable : la voiture ne peut pas suivre la vitesse rF2 (adhérence latérale, freinage ou accélération mesurés) sur {limited * reference.Ds:F0} m du tour sur {reference.Length:F0}, cible abaissée jusqu'à {reference.V.Zip(cap, (v, c) => v - c).Max() * 3.6:F0} km/h"));
        Console.WriteLine($"CSV {Path.GetFullPath(outPath)}");
    }
}
