using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Harness;

/// <summary>
/// Mesures de la deuxième vague du rapport de ressenti, côté freinage et chaussée : ABS en appui, blocage, contenu fréquentiel du couple sur la chaussée,
/// vibreur à cheval roue inclinée ou droite, arrêt et 2 km/h, coût du pas. Aucune assertion.
/// </summary>
public sealed partial class FfbPhysicsScenarios
{
    private void MeasureFeelSurface(Dictionary<string, FeelMeasure> map, Action<string[], Action> run, float gain)
    {
        void Put(string id, float value, string note = "") => map[id] = new FeelMeasure(value, note);
        void PutPair(string id, float value, string note = "") { Put(id, value, note); Put(id + "_P", value * gain, note); }

        run(["ABS_NM", "ABS_NM_P", "ABS_HZ"], () =>
        {
            (float amplitude, float hertz, string note) = AbsFeel();
            PutPair("ABS_NM", amplitude, note);
            Put("ABS_HZ", hertz, note);
        });
        run(["LOCK_CUE"], () =>
        {
            (float milliseconds, bool reached, string note) = LockFeel();
            map["LOCK_CUE"] = new FeelMeasure(milliseconds, note, !reached);
        });
        string[] roadIds = [.. new[] { "ROAD_SMOOTH_", "ROAD_NM_" }.SelectMany(prefix => new[] { "0", "10", "30", "60" }.SelectMany(suffix => new[] { prefix + suffix, prefix + suffix + "_P" })), "ROAD_ZERO", "ROAD_ZERO_P"];
        run(roadIds, () =>
        {
            RoadContent road = RoadFeel();
            string[] suffixes = ["0", "10", "30", "60"];
            for (int band = 0; band < 4; band++)
            {
                PutPair("ROAD_SMOOTH_" + suffixes[band], road.Smooth[band], road.Note);
                PutPair("ROAD_NM_" + suffixes[band], road.Rough[band], road.Note);
            }
            PutPair("ROAD_ZERO", road.Parasite, road.Note);
        });
        run(["CAMBER_KERB_NM", "CAMBER_KERB_NM_P", "CAMBER_KERB_FY", "CAMBER_KERB_DNM", "CAMBER_KERB_DNM_P", "CAMBER_KERB_DFY"], () =>
        {
            (float torque, float force, float torqueGap, float forceGap, string note) = CamberKerbFeel();
            PutPair("CAMBER_KERB_NM", torque, note);
            Put("CAMBER_KERB_FY", force, note);
            PutPair("CAMBER_KERB_DNM", torqueGap, note);
            Put("CAMBER_KERB_DFY", forceGap, note);
        });
        run(["PARK_NM", "PARK_NM_P", "PARK_DRIFT", "PARK2_NM", "PARK2_NM_P", "PARK2_DRIFT"], () =>
        {
            (float vibration, float drift) = ParkFeel(0f);
            (float vibrationSlow, float driftSlow) = ParkFeel(2f / 3.6f);
            PutPair("PARK_NM", vibration);
            Put("PARK_DRIFT", drift);
            PutPair("PARK2_NM", vibrationSlow);
            Put("PARK2_DRIFT", driftSlow);
        });
    }

    // ---- Freinage en appui ---------------------------------------------------------------------------------------------------

    /// <summary>Virage de rayon <paramref name="radius"/> tenu à <paramref name="speed"/>, puis freinage à fond volant figé : couple de colonne, glissement longitudinal avant maximal et indice du début du freinage.</summary>
    private (float[] Torque, float[] FrontSlip, int BrakeStart) CornerBraking(VehicleSpecs specs, float speed, float radius, float rampSeconds, int brakeTicks)
    {
        int gear = GearFor(speed);
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "feel_freinage_appui", null, Dt, Hz, SmoothCatalog.Value);
        trial.Launch(speed, 40f, gear);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, radius);
        float heldSteering = 0f;
        int settle = 6 * Hz, averaged = Hz;
        for (int tick = 0; tick < settle; tick++)
        {
            CircleStep(trial, center, radius, speed, 1f, gear);
            if (tick >= settle - averaged) heldSteering += trial.Command.SteeringWheelAngleRad / averaged;
        }
        float[] torque = new float[Hz / 2 + brakeTicks], slip = new float[torque.Length];
        for (int tick = 0; tick < torque.Length; tick++)
        {
            float brake = tick < Hz / 2 ? 0f : rampSeconds <= 0f ? 1f : Math.Min(1f, (tick - Hz / 2 + 1) / (rampSeconds * Hz));
            trial.Step(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = heldSteering, Brake = brake, Throttle = tick < Hz / 2 ? Math.Clamp(.18f + .21f * (speed - trial.Speed), 0f, .92f) : 0f });
            torque[tick] = trial.Torque;
            slip[tick] = MathF.Max(MathF.Abs(trial.Telemetry.FrontLeft.LongitudinalSlipRatio), MathF.Abs(trial.Telemetry.FrontRight.LongitudinalSlipRatio));
        }
        return (torque, slip, Hz / 2);
    }

    /// <summary>
    /// Freinage ABS en appui : 40 m/s sur un cercle de 200 m (environ 0,8 g), puis freinage à fond, volant figé, ABS du manifeste. Sur 1 024 pas à partir de 0,3 s de freinage,
    /// amplitude crête (√2 × valeur efficace, 2-60 Hz) et fréquence de la raie dominante (3-40 Hz) du couple de colonne.
    /// </summary>
    private (float Amplitude, float Hertz, string Note) AbsFeel()
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        (float[] torque, _, int start) = CornerBraking(specs, 40f, 200f, 0f, (int)(1.8f * Hz));
        int from = start + (int)(.3f * Hz);
        float[] window = torque[from..(from + 1024)];
        float rms = FeelSpectrum.BandRms(window, Hz, [2f, 60f])[0];
        (float hertz, _) = FeelSpectrum.Dominant(window, Hz, 3f, 40f);
        return (MathF.Sqrt(2f) * rms, hertz, specs.Abs is null ? "voiture sans ABS au manifeste : cycles de blocage" : "");
    }

    /// <summary>
    /// Blocage d'une roue avant : même virage, sans ABS, freinage porté à fond en 0,3 s. Début du blocage : glissement longitudinal avant de 0,3. Baisse nette : valeur absolue du couple
    /// sous 75 % de son maximum depuis le début du freinage. Temps entre les deux (ms) ; négatif si la baisse précède le blocage. Borné à 1 s.
    /// </summary>
    private (float Milliseconds, bool Reached, string Note) LockFeel()
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        specs.Abs = null;
        specs.TractionControl = null;
        (float[] torque, float[] slip, int start) = CornerBraking(specs, 35f, 150f, .3f, 2 * Hz);
        int onset = -1;
        for (int i = start; i < torque.Length && onset < 0; i++) if (slip[i] >= .3f) onset = i;
        if (onset < 0) throw new InvalidOperationException("aucune roue avant ne se bloque (glissement longitudinal avant sous 0,3)");
        float running = 0f;
        for (int i = start; i < Math.Min(torque.Length, onset + Hz); i++)
        {
            float magnitude = MathF.Abs(torque[i]);
            if (running > .5f && i > start + Hz / 20 && magnitude <= .75f * running)
                return ((i - onset) * 1000f / Hz, true, string.Create(Inv, $"couple de référence {running:F1} N·m"));
            running = MathF.Max(running, magnitude);
        }
        return (1000f, false, string.Create(Inv, $"pas de baisse de 25 % du couple de référence ({running:F1} N·m) dans la seconde"));
    }

    // ---- Contenu du couple sur la chaussée -----------------------------------------------------------------------------------

    private sealed class FeelRoadTrack(RoadProfileField? profile) : ITrackQuery, ITrackRoadProfile
    {
        public RoadProfileField? RoadProfile => profile;

        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Asphalt, Surface = SurfaceType.TarmacDry, GripScale = 1f };
            return true;
        }
    }

    private readonly record struct RoadContent(float[] Smooth, float[] Rough, float Parasite, string Note);

    /// <summary>
    /// Contenu du couple de colonne par bande (0-10, 10-30, 30-60, 60-120 Hz, valeur efficace) à 50 m/s, volant à 0 et embrayage débrayé, sur 4 096 pas après 3 s : chaussée plate avec la
    /// rugosité propre à la voiture, puis la même avec un relief de chaussée (<c>RoadProfileField</c>, 0,4 / 1,2 / 2 / 4,2 mm RMS par bande de longueur d'onde, ordre de grandeur d'une chaussée
    /// de classe B), et contenu parasite (0,5-120 Hz) quand la route et le volant sont parfaitement lisses (sans rugosité synthétique).
    /// </summary>
    private RoadContent RoadFeel()
    {
        const float speed = 50f;
        float[] edges = [0f, 10f, 30f, 60f, 120f];
        RoadProfileField field = new(new RoadProfileDefinition(1, true, null, 1, null, null, 8f, null,
            [new RoadProfileSectionDefinition(0f, CalibrationBenchSetup.RoadLength + CalibrationBenchSetup.RoadStart, [.0004f, .0012f, .002f, .0042f])]));
        float[] Content(VehicleSpecs specs, RoadProfileField? profile, float[] bands)
        {
            int gear = GearFor(speed);
            TrackWaterState water = CalibrationBenchSetup.NewWater(WeatherTimeline.Dry);
            Trial trial = new(specs, new FeelRoadTrack(profile), StaticSpawn(in specs), "feel_chaussee", null, Dt, Hz, SmoothCatalog.Value, water: water);
            trial.SeedSpeed(speed, gear, 0f);
            DriverInputs coast = new() { RequestedGear = gear, Clutch = 1f };
            for (int tick = 0; tick < 3 * Hz; tick++) trial.Step(in coast);
            float[] torque = new float[4096];
            for (int tick = 0; tick < torque.Length; tick++)
            {
                trial.Step(in coast);
                torque[tick] = trial.Torque;
            }
            return FeelSpectrum.BandRms(torque, Hz, bands);
        }
        VehicleSpecs real = vehicle;
        float[] smooth = Content(real, null, edges), rough = Content(real, field, edges);
        float parasite = Content(WithoutSyntheticRoughness(vehicle), null, [.5f, 120f])[0];
        return new RoadContent(smooth, rough, parasite, "50 m/s au départ, embrayage débrayé (la vitesse baisse un peu pendant les 7 s)");
    }

    // ---- Vibreur à cheval, roue inclinée ou droite ---------------------------------------------------------------------------

    /// <summary>Bande de vibreur longitudinale de 0,3 m de large dont le bord extérieur passe par le centre de la roue avant gauche : sa moitié intérieure roule dessus (hauteur lissée, normale de la pente).</summary>
    private sealed class StraddleTrack(float startX, float length, float centerY, float height) : ITrackQuery
    {
        private const float Width = .30f, Edge = .05f, Ramp = .15f;

        private static float Smooth(float x) { x = Math.Clamp(x, 0f, 1f); return x * x * (3f - 2f * x); }

        private float Height(float x, float y) =>
            height * Smooth((x - startX) / Ramp) * Smooth((startX + length - x) / Ramp) * Smooth((centerY - y) / Edge) * Smooth((y - (centerY - Width)) / Edge);

        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            const float h = .01f;
            float dx = (Height(point.X + h, point.Y) - Height(point.X - h, point.Y)) / (2 * h), dy = (Height(point.X, point.Y + h) - Height(point.X, point.Y - h)) / (2 * h);
            sample = new TrackSurfaceSample
            {
                HeightMeters = Height(point.X, point.Y), Normal = Vector3.Normalize(new Vector3(-dx, -dy, 1f)),
                MaterialId = SurfaceMaterialId.Asphalt, Surface = SurfaceType.TarmacDry, GripScale = 1f
            };
            return true;
        }
    }

    /// <summary>
    /// Vibreur de 5 cm sur 30 m à cheval sous la roue avant gauche à 20 m/s (volant à 0, embrayage débrayé), comparé au passage sur route plate : pic de l'écart de couple de colonne (N·m) et de
    /// l'effort latéral de la roue avant gauche (N), avec le carrossage du manifeste puis avec carrossage nul (réglage de garage à 0) ; écart des deux pics (inclinée moins droite).
    /// </summary>
    private (float Torque, float Force, float TorqueGap, float ForceGap, string Note) CamberKerbFeel()
    {
        if (StraightCamberVehicle is not { } straightVehicle) throw new InvalidOperationException("spécifications à carrossage nul indisponibles (réglage de garage absent)");
        (float torque, float force) = Pass(vehicle);
        (float straightTorque, float straightForce) = Pass(straightVehicle);
        return (torque, force, torque - straightTorque, force - straightForce, string.Create(Inv, $"roue droite : {straightTorque:F2} N·m, {straightForce:F0} N"));

        (float Torque, float Force) Pass(VehicleSpecs source)
        {
            const float speed = 20f;
            VehicleSpecs specs = WithoutSyntheticRoughness(source);
            int gear = GearFor(speed);
            ITrackQuery flat = new FlatTrack(SurfaceType.TarmacDry);
            VehicleSpawn spawn = StaticSpawn(in specs);
            Trial baseline = new(specs, flat, spawn, "", null, Dt, Hz), actual = new(specs, flat, spawn, "feel_vibreur_cheval", null, Dt, Hz);
            baseline.Launch(speed, 30f, gear);
            actual.Launch(speed, 30f, gear);
            float startX = baseline.Frame.State.PositionMeters.X + specs.FrontAxleOffsetMeters + 2f;
            actual.SetTrack(new StraddleTrack(startX, 30f, specs.FrontTrackMeters * .5f, .05f));
            DriverInputs command = new() { RequestedGear = gear, Clutch = 1f };
            float peakTorque = 0f, peakForce = 0f;
            for (int tick = 0; tick < 3 * Hz; tick++)
            {
                baseline.Step(in command);
                actual.Step(in command);
                peakTorque = MathF.Max(peakTorque, MathF.Abs(actual.Torque - baseline.Torque));
                peakForce = MathF.Max(peakForce, MathF.Abs(actual.Telemetry.FrontLeft.LateralForceNewtons - baseline.Telemetry.FrontLeft.LateralForceNewtons));
            }
            return (peakTorque, peakForce);
        }
    }

    // ---- Arrêt et 2 km/h -----------------------------------------------------------------------------------------------------

    /// <summary>
    /// À l'arrêt (freins serrés, débrayé) ou à 2 km/h (rapport 1, gaz de maintien) : volant à 0, 3 s de mise en place puis 3 s de mesure. Vibration du couple de colonne : écart type
    /// autour de sa tendance linéaire (N·m) ; dérive de position : déplacement latéral (m) en 3 s, ou déplacement total à l'arrêt.
    /// </summary>
    private (float Vibration, float Drift) ParkFeel(float speed)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), speed > 0f ? "feel_arret_2kmh" : "feel_arret", null, Dt, Hz, SmoothCatalog.Value);
        if (speed > 0f) trial.SeedSpeed(speed, 1, 0f);
        DriverInputs Command() => speed > 0f
            ? new DriverInputs { RequestedGear = 1, Throttle = Math.Clamp(.1f + .5f * (speed - trial.Speed), 0f, .3f) }
            : new DriverInputs { RequestedGear = 1, Brake = 1f, Clutch = 1f };
        for (int tick = 0; tick < 3 * Hz; tick++) trial.Step(Command());
        Vector3 start = trial.Frame.State.PositionMeters;
        int count = 3 * Hz;
        double[] torque = new double[count];
        for (int tick = 0; tick < count; tick++)
        {
            trial.Step(Command());
            torque[tick] = trial.Torque;
        }
        double meanT = (count - 1) / 2.0, meanY = torque.Average(), sumTT = 0, sumTY = 0;
        for (int i = 0; i < count; i++) { sumTT += (i - meanT) * (i - meanT); sumTY += (i - meanT) * (torque[i] - meanY); }
        double slope = sumTY / sumTT, variance = 0;
        for (int i = 0; i < count; i++) { double residual = torque[i] - (meanY + slope * (i - meanT)); variance += residual * residual; }
        Vector3 end = trial.Frame.State.PositionMeters;
        float drift = speed > 0f ? MathF.Abs(end.Y - start.Y) : (end - start).Length();
        return ((float)Math.Sqrt(variance / count), drift);
    }

    // ---- Coût du pas ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Coût du pas du joueur : solveur et lecture de la télémétrie, sans le retour de force, 6 000 pas dans un cercle de 60 m à 25 m/s après 1 000 pas de chauffe. Moyenne et 99e centile
    /// en microsecondes (valeur propre à la machine : à afficher sur une ligne « ~ », jamais jugée). À lancer seul, sans autre charge.
    /// </summary>
    internal (double MeanMicroseconds, double P99Microseconds, int Steps) MeasureStepCost()
    {
        const float speed = 25f, radius = 60f;
        int gear = GearFor(speed);
        Trial trial = FeelTrial("feel_cout_pas");
        trial.Launch(speed, 40f, gear);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, radius);
        for (int tick = 0; tick < Hz; tick++) CircleStep(trial, center, radius, speed, 1f, gear);
        double[] cost = new double[6 * Hz];
        for (int tick = 0; tick < cost.Length; tick++)
        {
            DriverInputs command = CircleCommand(trial.Frame.State, trial.Speed, center, radius, speed, 1f, gear);
            cost[tick] = trial.StepTimed(in command) * 1e6 / System.Diagnostics.Stopwatch.Frequency;
        }
        double mean = cost.Average();
        Array.Sort(cost);
        return (mean, cost[(int)(.99 * (cost.Length - 1))], cost.Length);
    }
}
