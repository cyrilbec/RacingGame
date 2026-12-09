using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Checks of the AI module (<c>RacingGame.AI</c>) that need no particular circuit: the corridor and the speed profile
/// read from synthetic stages, then a lap of every shipped vehicle driven by an <see cref="AiDriver"/> through a real
/// <see cref="PhysicsSession"/>. <see cref="VerifySebring"/> repeats the lap on the shipped circuit.
/// </summary>
internal static class AiDriverScenarios
{
    private static readonly Dictionary<string, DriverCapability> Capabilities = [];

    /// <summary>Measures the vehicle on the solver once (a few seconds) and keeps the result for the other checks.</summary>
    public static DriverCapability CapabilityOf(string id, in VehicleSpecs specs)
    {
        if (Capabilities.TryGetValue(id, out DriverCapability? known)) return known;
        CalibrationScenarios.Envelope e = CalibrationScenarios.MeasureEnvelope(specs);
        return Capabilities[id] = new DriverCapability(e.AccelerationMps2, e.DecelerationMps2, e.LateralBaseG,
            e.LateralPerSpeedSqG, e.MaxSpeedMps);
    }

    public readonly record struct LapOutcome(bool Finished, double Seconds, int Checkpoints, float MaxOffLineMeters,
        int Steps, float QuasiSteadySeconds, float FlatSpotMm = 0f);

    public static void VerifyCorridors()
    {
        StageSetup oval = SyntheticStage.Oval();
        DrivableCorridor loop = new(oval);
        float lap = 2 * 300f + 2 * MathF.PI * 90f;
        Require(loop.IsLoop && MathF.Abs(loop.LengthMeters - lap) < 1f && MathF.Abs(loop.Count * loop.SpacingMeters - lap) < 1f,
            $"l'ovale doit former une boucle de {lap:F0} m (longueur {loop.LengthMeters:F1} m, {loop.Count} nœuds)");
        for (int i = 0; i < loop.Count; i++)
            Require(MathF.Abs(loop.UpperOffset(i) - SyntheticStage.AsphaltHalfWidth) < .6f &&
                    MathF.Abs(loop.LowerOffset(i) + SyntheticStage.AsphaltHalfWidth) < .6f && MathF.Abs(loop.Grade(i)) < .01f,
                $"limites de l'ovale attendues à ±{SyntheticStage.AsphaltHalfWidth} m, plat (nœud {i} : {loop.LowerOffset(i):F2} / {loop.UpperOffset(i):F2} m)");
        Require(loop.Index(-1) == loop.Count - 1 && loop.Index(loop.Count) == 0, "les indices d'une boucle doivent se refermer sur eux-mêmes");

        DrivableCorridor open = new(SyntheticStage.Chicane());
        Require(!open.IsLoop && open.Index(-1) == 0 && open.Index(open.Count) == open.Count - 1 &&
                MathF.Abs(open.FirstStation - 5f) < .001f,
            "une spéciale en ligne doit rester ouverte, bornée, et commencer au point d'apparition");

        // The drivable materials come from the options, not from the circuit: gravel bounds the corridor unless it is allowed.
        StageSetup gravel = SyntheticStage.Oval(surface: SurfaceMaterialId.Gravel);
        DrivableCorridor shut = new(gravel);
        Require(shut.UpperOffset(3) < .5f && shut.LowerOffset(3) > -.5f,
            "le gravier ne doit pas être roulable par défaut (couloir réduit à l'axe)");
        DrivableCorridor wide = new(gravel, new CorridorOptions
        {
            DrivableMaterials = [SurfaceMaterialId.Asphalt, SurfaceMaterialId.Curb, SurfaceMaterialId.Gravel]
        });
        Require(MathF.Abs(wide.UpperOffset(3) - SyntheticStage.AsphaltHalfWidth) < .6f,
            "le gravier autorisé par les options doit élargir le couloir");
        Console.WriteLine("PASS  IA : couloir roulable (boucle, spéciale en ligne, matériaux autorisés)");
    }

    public static void VerifyProfile(DriverCapability capability)
    {
        DrivableCorridor corridor = new(SyntheticStage.Oval());
        RacingLine line = RacingLine.Constant(corridor, 0);
        float[] speeds = SpeedProfile.Compute(line, capability);
        float g = DriverCapability.Gravity;
        float cornerLimit = MathF.Sqrt(90f * capability.LateralMps2(MathF.Sqrt(90f * capability.LateralBaseG * g)));
        float slowest = speeds.Min(), fastest = speeds.Max();
        Require(slowest > .5f * cornerLimit && slowest < 1.15f * cornerLimit && fastest > 1.2f * slowest && fastest <= capability.MaxSpeedMps + .01f,
            $"profil de vitesse hors plage (virage {slowest * 3.6f:F0} km/h pour une limite de {cornerLimit * 3.6f:F0}, ligne droite {fastest * 3.6f:F0} km/h)");
        for (int i = 0; i < corridor.Count; i++)
        {
            float v = speeds[i], next = speeds[corridor.Index(i + 1)];
            float needed = (next * next - v * v) / (2 * corridor.SpacingMeters);
            // What the next node asks of the car between two nodes must stay within its drive and brake limits.
            Require(needed <= capability.Acceleration(v) * 1.02f + .05f && -needed <= capability.Deceleration(next) * 1.02f + .05f,
                $"le profil dépasse les capacités accélération/freinage au nœud {i} ({v * 3.6f:F0} → {next * 3.6f:F0} km/h)");
        }
        float slow = SpeedProfile.LapSeconds(corridor, SpeedProfile.Compute(line, capability, .7f));
        float quick = SpeedProfile.LapSeconds(corridor, speeds);
        Require(slow > quick * 1.05f, $"un rythme à 70 % doit être plus lent que la limite ({slow:F1} s contre {quick:F1} s)");
        Console.WriteLine($"PASS  IA : profil de vitesse (virage {slowest * 3.6f:F0} km/h, droite {fastest * 3.6f:F0} km/h, tour théorique {quick:F1} s)");
    }

    /// <summary>Drives one attempt from the spawn point to the finish line and reports how it went.</summary>
    public static LapOutcome Drive(StageSetup stage, string id, in VehicleSpecs specs, float pace = .85f,
        float offsetMeters = 0f, float maxSeconds = 600f)
    {
        DriverCapability capability = CapabilityOf(id, in specs);
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, offsetMeters);
        AiDriver driver = new(in specs, line, capability, pace);
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        PhysicsSession session = new(simulator, driver, stage.Course, stage.Terrain);
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);
        PublishedStep step = default;
        float maxOffLine = 0;
        int steps = 0, limit = (int)(maxSeconds * PhysicsSession.ReferenceFrequencyHz);
        while (steps < limit && !step.Stage.IsFinished)
        {
            step = session.Advance();
            steps++;
            maxOffLine = MathF.Max(maxOffLine, MathF.Abs(driver.OffLineMeters));
        }
        // The flat-spot profile only grows (bounded), so the end-of-lap depth is the lap maximum.
        PhysicsTelemetry end = simulator.ReadTelemetry();
        float flatSpotMm = MathF.Max(MathF.Max(end.FrontLeft.FlatSpotDepthMeters, end.FrontRight.FlatSpotDepthMeters),
            MathF.Max(end.RearLeft.FlatSpotDepthMeters, end.RearRight.FlatSpotDepthMeters)) * 1e3f;
        return new LapOutcome(step.Stage.IsFinished, step.Stage.ElapsedSeconds, step.Stage.CheckpointsPassed, maxOffLine,
            steps, SpeedProfile.LapSeconds(corridor, driver.TargetSpeeds), flatSpotMm);
    }

    public static void VerifyLaps(IReadOnlyList<(string Id, VehicleSpecs Specs)> vehicles)
    {
        StageSetup oval = SyntheticStage.Oval();
        foreach ((string id, VehicleSpecs specs) in vehicles)
        {
            LapOutcome lap = Drive(oval, id, in specs);
            Require(lap.Finished && lap.Checkpoints == 4,
                $"{id} : l'IA doit boucler l'ovale en franchissant les 4 portes (fini {lap.Finished}, {lap.Checkpoints} portes, {lap.Steps / 400f:F0} s simulées)");
            Require(lap.MaxOffLineMeters < 3f, $"{id} : l'IA s'est écartée de {lap.MaxOffLineMeters:F1} m de sa ligne sur l'ovale");
            Require(lap.Seconds > .9 * lap.QuasiSteadySeconds,
                $"{id} : le tour ({lap.Seconds:F1} s) ne peut pas battre le profil théorique ({lap.QuasiSteadySeconds:F1} s)");
            Console.WriteLine($"  IA ovale {id} : {lap.Seconds:F1} s (théorique {lap.QuasiSteadySeconds:F1} s), écart maximal {lap.MaxOffLineMeters:F2} m");
        }

        (string refId, VehicleSpecs reference) = vehicles[0];
        LapOutcome first = Drive(oval, refId, in reference), repeat = Drive(oval, refId, in reference);
        // A second car for the same driver: the reference with 30 % more mass. Its measured envelope, hence the lap, differs.
        VehicleSpecs heavy = reference;
        heavy.MassKg *= 1.3f;
        LapOutcome loaded = Drive(oval, refId + "+30%", in heavy);
        // Porsche guidée par cinématique : mesuré 31,9 s contre 31,4 s (x1,016), seuil x1,01.
        Require(loaded.Finished && loaded.Checkpoints == 4 && loaded.MaxOffLineMeters < 3f && loaded.Seconds > first.Seconds * 1.01,
            $"la même IA doit boucler la variante alourdie, plus lentement ({loaded.Seconds:F1} s contre {first.Seconds:F1} s, écart {loaded.MaxOffLineMeters:F1} m)");
        Console.WriteLine($"  IA ovale {refId} +30 % de masse : {loaded.Seconds:F1} s (référence {first.Seconds:F1} s)");
        Require(first.Seconds == repeat.Seconds && first.MaxOffLineMeters == repeat.MaxOffLineMeters,
            $"deux tours identiques doivent donner le même résultat ({first.Seconds:F3} s contre {repeat.Seconds:F3} s)");
        LapOutcome calm = Drive(oval, refId, in reference, pace: .7f);
        Require(calm.Finished && calm.Seconds > first.Seconds * 1.03,
            $"un rythme à 70 % doit être plus lent que 85 % ({calm.Seconds:F1} s contre {first.Seconds:F1} s)");
        LapOutcome offset = Drive(oval, refId, in reference, offsetMeters: 2.5f);
        Require(offset.Finished && offset.Checkpoints == 4 && offset.MaxOffLineMeters < 3f,
            $"une ligne décalée de 2,5 m (emplacement de grille) doit aussi être suivie (fini {offset.Finished}, écart {offset.MaxOffLineMeters:F1} m)");
        LapOutcome chicane = Drive(SyntheticStage.Chicane(), refId, in reference);
        Require(chicane.Finished && chicane.Checkpoints == 4 && chicane.MaxOffLineMeters < 3f,
            $"l'IA doit aussi parcourir une spéciale en ligne (fini {chicane.Finished}, écart {chicane.MaxOffLineMeters:F1} m)");

        VehicleSpecs probe = reference;
        AiDriver driver = new(in probe, RacingLine.Constant(new DrivableCorridor(oval), 0), CapabilityOf(refId, in reference));
        bool refused = false;
        try { driver.GetCommand(new DriverStep(1, .0025f), new DriverObservation(1f, 1000f, 1f)); }
        catch (InvalidOperationException) { refused = true; }
        Require(refused, "l'IA doit refuser une observation sans pose du véhicule");
        Console.WriteLine($"PASS  IA : tours de l'ovale pour {vehicles.Count} véhicule(s), déterminisme, rythme, ligne décalée, spéciale en ligne");
    }

    public static void VerifySebring(StageSetup sebring, string id, in VehicleSpecs specs)
    {
        DrivableCorridor corridor = new(sebring);
        float length = sebring.Course.FinishStation - sebring.Course.StartStation;
        Require(corridor.IsLoop && MathF.Abs(corridor.LengthMeters - length) < 1f,
            $"Sebring doit être lu comme une boucle de {length:F0} m (longueur {corridor.LengthMeters:F0} m)");
        LapOutcome lap = Drive(sebring, id, in specs, pace: .8f, maxSeconds: 600f);
        Require(lap.Finished && lap.Checkpoints == sebring.Course.CheckpointStations.Length && lap.MaxOffLineMeters < 5f,
            $"l'IA doit boucler Sebring (fini {lap.Finished}, {lap.Checkpoints} portes, écart {lap.MaxOffLineMeters:F1} m, {lap.Steps / 400f:F0} s simulées)");
        // À RECALIBRER : 0,05 mm était la borne mesurée à Imola ; 0,1 mm provisoire sur Sebring (0,069 mm mesuré).
        Require(lap.FlatSpotMm <= .1f, $"avec l'ABS par défaut, aucun plat ne doit dépasser 0,1 mm sur un tour de Sebring de l'IA (mesuré {lap.FlatSpotMm:F4} mm)");
        Console.WriteLine($"PASS  IA : tour de Sebring en {lap.Seconds:F1} s (théorique {lap.QuasiSteadySeconds:F1} s), écart maximal {lap.MaxOffLineMeters:F2} m, plat de pneu maximal {lap.FlatSpotMm:F4} mm");
    }

    /// <summary>Wraps a source and keeps the steering-wheel angle it commanded at every step.</summary>
    private sealed class SteeringProbe(IDriverCommandSource inner) : IDriverCommandSource
    {
        public List<float> Angles { get; } = [];
        public void Reset() { Angles.Clear(); inner.Reset(); }
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            DriverInputs command = inner.GetCommand(in step, in observation);
            Angles.Add(command.SteeringWheelAngleRad);
            return command;
        }
    }

    /// <summary>Steering-wheel angle (rad) at every step of a regular lap, as the driver commands it.</summary>
    public static float[] SteeringSeries(StageSetup stage, string id, in VehicleSpecs specs, float pace = .85f, float maxSeconds = 600f)
    {
        DriverCapability capability = CapabilityOf(id, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        SteeringProbe probe = new(new AiDriver(in specs, line, capability, pace));
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        PhysicsSession session = new(simulator, probe, stage.Course, stage.Terrain);
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);
        PublishedStep step = default;
        for (int i = 0; i < (int)(maxSeconds * PhysicsSession.ReferenceFrequencyHz) && !step.Stage.IsFinished; i++) step = session.Advance();
        return [.. probe.Angles];
    }

    /// <summary>Largest and root-mean-square change of a signal from one step to the next.</summary>
    public static (float Max, float Rms) StepChange(IReadOnlyList<float> series)
    {
        float max = 0;
        double sumSquares = 0;
        for (int i = 1; i < series.Count; i++)
        {
            float change = MathF.Abs(series[i] - series[i - 1]);
            max = MathF.Max(max, change);
            sumSquares += change * change;
        }
        return (max, (float)Math.Sqrt(sumSquares / Math.Max(1, series.Count - 1)));
    }

    /// <summary>
    /// The wheel must move like a hand, not in steps: the line data the driver reads (direction, curvature, offset) is
    /// interpolated between nodes, so the command has no jump when the car passes a node.
    /// </summary>
    public static void VerifySteeringSmoothness(string id, in VehicleSpecs specs)
    {
        foreach ((string name, StageSetup stage) in new[] { ("ovale", SyntheticStage.Oval()), ("spéciale en ligne", SyntheticStage.Chicane()) })
        {
            float[] angles = SteeringSeries(stage, id, in specs);
            (float max, float rms) = StepChange(angles);
            Console.WriteLine($"  braquage {name} : {angles.Length} pas, plus grand saut {max:F4} rad/pas, écart quadratique {rms:F5} rad/pas, volant maximal {angles.Max(MathF.Abs):F2} rad");
            Require(max < MaxWheelStepRad && rms < MaxWheelRmsStepRad,
                $"{name} : le volant fait des à-coups (saut maximal {max:F3} rad/pas pour {MaxWheelStepRad} admis, écart quadratique {rms:F4} pour {MaxWheelRmsStepRad})");
        }
        Console.WriteLine("PASS  IA : continuité du braquage (pas de saut au passage d'un nœud de la ligne)");
    }

    /// <summary>The same continuity on the shipped circuit, where kerbs and bumps jolt the yaw rate the driver damps.</summary>
    public static void VerifySebringSteering(StageSetup sebring, string id, in VehicleSpecs specs)
    {
        float[] angles = SteeringSeries(sebring, id, in specs, pace: .8f);
        (float max, float rms) = StepChange(angles);
        // The chicanes need a quick wheel, so the criterion here is the rate limit of the driver, not a smooth signal: no
        // jump beyond it, and only a few steps at it. Without the limit a bump or a kerb moved the wheel by up to 1 rad in one step.
        float limitStep = new AiDriver(in specs, RacingLine.Constant(new DrivableCorridor(sebring), 0), CapabilityOf(id, in specs)).MaxWheelRateRadPerSec
            / PhysicsSession.ReferenceFrequencyHz;
        int atLimit = 0;
        for (int i = 1; i < angles.Length; i++) if (MathF.Abs(angles[i] - angles[i - 1]) > .97f * limitStep) atLimit++;
        float share = atLimit / (float)angles.Length;
        Console.WriteLine($"  braquage Sebring : {angles.Length} pas, plus grand saut {max:F4} rad/pas (limite {limitStep:F4}), {atLimit} pas à la limite ({share * 100:F2} %), écart quadratique {rms:F5} rad/pas, volant maximal {angles.Max(MathF.Abs):F2} rad");
        Require(max <= limitStep * 1.01f && share < .005f && rms < .008f,
            $"Sebring : le volant fait des à-coups (saut maximal {max:F3} rad/pas pour {limitStep:F3} admis, {share * 100:F2} % des pas à la limite pour 0,5 % admis, écart quadratique {rms:F4})");
        Console.WriteLine("PASS  IA : continuité du braquage à Sebring (vibreurs et bosses compris)");
    }

    // A hand turns a wheel at 4 rad/s at most (0,01 rad per 400 Hz step); the driver may be quicker, but without jumps.
    private const float MaxWheelStepRad = .05f;
    private const float MaxWheelRmsStepRad = .005f;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
