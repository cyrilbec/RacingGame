using System.Globalization;
using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.Harness.PhysicsView;

/// <summary>
/// Tour lancé de l'IA du jeu, enregistré pour l'outil de visualisation. Le pilote est celui d'un adversaire du jeu (<see cref="AiLineSource"/> : pilote à la limite, sinon
/// ligne apprise), seul en piste et sans personnalité, avec le modèle physique des adversaires ; il fait un tour de chauffe, puis le tour enregistré.
/// </summary>
public static class PhysicsViewLap
{
    public const string Prefix = "tour-";
    private const int WarmupLaps = 1;
    // Nœuds du couloir (5 m) parcourus avant la ligne : l'enregistrement commence un peu avant le tour.
    private const int LeadNodes = 8;
    private const float CornerG = .45f, CornerSeconds = .7f, BrakePedal = .12f;
    private const int BrakeGapFrames = 40;

    /// <summary>Retient la dernière commande du pilote.</summary>
    private sealed class CommandTap(IDriverCommandSource inner) : IDriverCommandSource
    {
        public DriverInputs Last { get; private set; }
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => Last = inner.GetCommand(in step, in observation);
        public void Reset() => inner.Reset();
        public bool UsesTarmacAssist => inner.UsesTarmacAssist;
        public void BindTrackState(TrackWaterState? water) => inner.BindTrackState(water);
    }

    public static PhysicsViewClip Record(string vehicle, VehicleConfiguration configuration, string stageId, StageSetup stage, AiLineSource lines)
    {
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        float air = stage.Weather.Evaluate(0).AirTemperatureC;
        TireStartConditions warm = TireStartConditions.Optimal(in specs, air), game = new(air, stage.TireBlanketC, stage.TireBlanketC);
        List<string> failures = [];
        if (lines.ResolveLimit(stage, stageId, vehicle, in specs, configuration) is { } plan)
            foreach (TireStartConditions tires in new[] { warm, game })
            {
                try { return Record(vehicle, specs, stageId, stage, plan.CreateDriver(in specs, tires, null), tires); }
                catch (InvalidOperationException ex) { failures.Add(ex.Message); }
            }
        // Le pilote à la limite manque ou perd sa trajectoire : le pilote prudent du jeu, sur sa ligne apprise.
        LearnedLine line = lines.Resolve(stage, stageId, vehicle, in specs, configuration, out _);
        try
        {
            AiDriver careful = new(in specs, line.LineOn(stage, in specs), line.Capability, line.Pace, line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction);
            return Record(vehicle, specs, stageId, stage, careful, warm, careful: true);
        }
        catch (InvalidOperationException ex)
        {
            failures.Add(ex.Message);
            throw new InvalidOperationException(string.Join(" ; ", failures.Distinct()), ex);
        }
    }

    public static PhysicsViewClip Record(string vehicle, VehicleSpecs specs, string stageId, StageSetup stage, AiDriver driver, TireStartConditions? tires = null, bool careful = false)
    {
        PhysicsViewClip clip = new(vehicle, new PhysicsViewManeuver(Prefix + stageId, "", "", 0f, 0f, [], (_, _) => default));
        CommandTap tap = new(driver);
        PhysicsViewDriver car = new(specs);
        PhysicsViewForces forces = new(in specs);
        int stepsPerFrame = SimulationRate.DefaultFrequencyHz / PhysicsViewClip.Hz, steps = 0, count = driver.Line.Corridor.Count;
        bool recording = false;
        Vector3 previousVelocity = default;
        LapRun run = LapSimulation.Run(stage, in specs, driver, WarmupLaps, new LapRunOptions
        {
            OpponentModel = true, TireStart = tires,
            CarObserver = simulator =>
            {
                if (!recording && (driver.LoopsCompleted < WarmupLaps || driver.NodeIndex < count - LeadNodes)) return;
                if (recording && steps++ % stepsPerFrame != stepsPerFrame - 1) return;
                car.Observe(simulator);
                VehicleRenderSnapshot state = car.State;
                if (!recording)
                {
                    // Le premier relevé ne sert qu'à dériver l'accélération du suivant.
                    recording = true;
                    previousVelocity = state.LinearVelocityMps;
                    return;
                }
                Vector3 acceleration = (state.LinearVelocityMps - previousVelocity) * PhysicsViewClip.Hz;
                previousVelocity = state.LinearVelocityMps;
                DriverInputs inputs = tap.Last;
                PhysicsViewRecorder.Capture(clip, simulator, car, in inputs, acceleration, forces);
                clip.Frames++;
            },
        }, tap);
        if (!run.Finished)
            throw new InvalidOperationException($"l'IA n'a pas fini son tour ({run.FailureReason ?? "portes manquées"}, nœud {run.FailureNode}).");
        PlaceOnRoad(clip, stage);
        float duration = (clip.Frames - 1f) / PhysicsViewClip.Hz;
        clip.Lap = new PhysicsViewLapInfo(stageId, run.Seconds, MathF.Max(0f, duration - (float)run.Seconds), careful);
        clip.Steps = Describe(clip);
        return clip;
    }

    /// <summary>Exprime la pose de chaque image dans le repère de la route sous la voiture ; ce repère va dans le canal <c>road</c>.</summary>
    private static void PlaceOnRoad(PhysicsViewClip clip, StageSetup stage)
    {
        Quaternion previous = Quaternion.Identity;
        for (int frame = 0; frame < clip.Frames; frame++)
        {
            Vector3 position = new(clip.Value("position", frame), clip.Value("position", frame, 1), clip.Value("position", frame, 2));
            Quaternion orientation = new(clip.Value("orientation", frame), clip.Value("orientation", frame, 1), clip.Value("orientation", frame, 2), clip.Value("orientation", frame, 3));
            (Vector3 origin, Quaternion road) = PhysicsViewStage.RoadUnder(stage, position, orientation);
            // Deux images voisines gardent le même signe : la page interpole entre elles.
            if (frame > 0 && Quaternion.Dot(previous, road) < 0f) road = -road;
            previous = road;
            Quaternion toRoad = Quaternion.Conjugate(road), local = Quaternion.Normalize(toRoad * orientation);
            if (local.W < 0f) local = -local;
            Vector3 above = Vector3.Transform(position - origin, toRoad);
            clip.Set("position", frame, above.X, above.Y, above.Z);
            clip.Set("orientation", frame, local.X, local.Y, local.Z, local.W);
            clip.Add("road", 6, origin.X, origin.Y, origin.Z, road.X, road.Y, road.Z, road.W);
        }
    }

    /// <summary>Commentaires du tour : lignes droites, freinages et virages, numérotés dans l'ordre du tour, avec les vitesses et l'accélération relevées.</summary>
    private static PhysicsViewStep[] Describe(PhysicsViewClip clip)
    {
        int frames = clip.Frames;
        float[] turn = new float[frames];
        const int window = 15;
        for (int i = 0; i < frames; i++)
        {
            int from = Math.Max(0, i - window), to = Math.Min(frames - 1, i + window);
            for (int k = from; k <= to; k++) turn[i] += clip.Value("speed", k) * clip.Value("yawRate", k) / 9.80665f;
            turn[i] /= to - from + 1;
        }
        List<PhysicsViewStep> steps = [];
        int corner = 0, end = 0;
        for (int i = 0; i < frames; i++)
        {
            if (MathF.Abs(turn[i]) < CornerG) continue;
            int start = i, sign = MathF.Sign(turn[i]);
            while (i < frames && turn[i] * sign >= CornerG) i++;
            if (i - start < CornerSeconds * PhysicsViewClip.Hz) continue;
            corner++;
            int slowest = start;
            float g = 0f;
            for (int k = start; k < i; k++)
            {
                if (clip.Value("speed", k) < clip.Value("speed", slowest)) slowest = k;
                g = MathF.Max(g, MathF.Abs(turn[k]));
            }
            // Début du freinage, cherché en remontant depuis le point le plus lent ; le pilote module, un relâchement bref ne le coupe pas.
            int braking = -1;
            for (int k = slowest; k >= end && (braking < 0 || braking - k < BrakeGapFrames); k--)
                if (clip.Value("controls", k, 2) > BrakePedal) braking = k;
            bool brakesFirst = braking >= 0 && start - braking > PhysicsViewClip.Hz / 2;
            AddStraight(clip, steps, end, brakesFirst ? braking : start);
            string side = sign > 0 ? "gauche" : "droite", mark = corner.ToString(CultureInfo.InvariantCulture);
            if (brakesFirst)
                steps.Add(new(Seconds(braking), $"Freinage avant le virage {corner}", $"De {Kmh(clip, braking)} à {Kmh(clip, slowest)} km/h. Le poids passe sur l'avant, les disques chauffent."));
            steps.Add(new(Seconds(start), $"Virage {corner}, à {side}",
                $"{Kmh(clip, slowest)} km/h au plus lent, jusqu'à {g.ToString("F1", CultureInfo.GetCultureInfo("fr-FR"))} g. Les roues de {(sign > 0 ? "droite" : "gauche")}, à l'extérieur, portent le plus.", mark));
            end = i;
        }
        AddStraight(clip, steps, end, frames - 1);
        if (steps.Count == 0 || steps[0].Seconds > 0f) steps.Insert(0, new(0f, "Tour lancé", "Les pneus sont chauds : l'IA vient de faire un tour de chauffe."));
        return [.. steps];
    }

    private static void AddStraight(PhysicsViewClip clip, List<PhysicsViewStep> steps, int from, int to)
    {
        if (to - from < PhysicsViewClip.Hz) return;
        int fastest = from;
        for (int k = from; k <= to; k++)
            if (clip.Value("speed", k) > clip.Value("speed", fastest)) fastest = k;
        steps.Add(new(Seconds(from), "Ligne droite", $"Le moteur pousse, jusqu'à {Kmh(clip, fastest)} km/h. Plus la voiture va vite, plus l'air l'appuie au sol et la freine."));
    }

    private static float Seconds(int frame) => frame / (float)PhysicsViewClip.Hz;

    private static int Kmh(PhysicsViewClip clip, int frame) => (int)MathF.Round(clip.Value("speed", frame) * 3.6f);
}
