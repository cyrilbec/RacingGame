using RacingGame.AI;
using RacingGame.AI.Limit;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Race.Server;

/// <summary>
/// Ce qu'il faut pour fabriquer les pilotes à la limite d'un couple circuit et configuration (plan 143, prompt 06) : le cours partagé (profils précalculés), le couloir
/// du pilote, les gains du bloc, la capacité lue dans l'enveloppe et le cran. Immuable : toutes les IA du couple le partagent, chacune a son <see cref="LimitControl"/>.
/// </summary>
public sealed record LimitPlan(LimitCourse Course, DrivableCorridor Corridor, LimitGains Gains, DriverCapability Capability, LimitKind Kind, LineOrigin Origin, float ReferenceSeconds, float TirePlateau = 1f, bool WetValidated = false)
{
    /// <summary>Plan d'un bloc contrôlé : chemin, profils des sept adhérences et cinq freinages, plan de l'hybride.</summary>
    public static LimitPlan Create(LimitLine block, DrivableCorridor corridor, LimitEnvelope envelope, in VehicleSpecs specs, LineOrigin origin, float tirePlateau = 1f)
    {
        LimitTuning tuning = block.ToTuning();
        LimitPath path = new(new RacingLine(corridor, tuning.OffsetsMeters));
        float[] speedScale = LimitTuning.AtStations(path, tuning.SpeedScale), brakeScale = LimitTuning.AtStations(path, tuning.BrakeScale);
        LimitGains gains = block.ToGains();
        float[] boost = HybridPlan.Boost(path, envelope, block.Use, LimitProfile.Compute(path, envelope, block.Use, speedScale, brakeScale), in specs, gains.HybridKilojoules);
        LimitCourse course = new(path, envelope, block.Use, speedScale, brakeScale, allGrips: true, boost);
        return new LimitPlan(course, corridor, gains, LimitCapability.From(envelope), block.Kind, origin, block.ValidationLapSeconds.Length > 0 ? (float)block.ValidationLapSeconds.Min() : 0f, tirePlateau, block.WetValidated);
    }

    /// <summary>Un pilote de ce plan : son propre contrôle sur le cours partagé, les pneus au départ donnés (nul : les conditions du jeu, 20 °C sans couvertures).
    /// Avec <paramref name="road"/> le pilote voit les voitures autour (plans 142 et 144) : ses planificateurs lisent la ligne et les vitesses partagées du plan, l'agressivité vient du style
    /// (0,5 sans style) ; sans route, le pilote est celui d'avant, au bit près. <paramref name="startReactionSeconds"/> : temps de réaction au départ (<see cref="AiDriver.StartReactionSeconds"/>).</summary>
    public AiDriver CreateDriver(in VehicleSpecs specs, TireStartConditions? tires, DriverStyle? style, RoadAlignment? road = null, float startReactionSeconds = 0f)
    {
        LimitControl control = new(in specs, Course, Gains);
        control.StartTires(tires, TirePlateau);
        if (road is null)
            return new AiDriver(in specs, new RacingLine(Corridor, Course.Path.NodeOffsets), Capability) { Style = style, BindsWetGrip = true, Limit = control, LimitReferenceSeconds = ReferenceSeconds };
        PlanLine shared = Shared.GetValue(this, plan => new PlanLine(plan));
        float aggression = style?.Personality.Aggression ?? DriverPersonality.Neutral.Aggression;
        TacticalPlanner tactics = new(road, shared.Line, aggression);
        RacecraftPlanner racecraft = new(road, shared.Line, shared.NodeSpeeds, aggression, tactics);
        return new AiDriver(in specs, shared.Line, Capability)
        {
            Style = style, BindsWetGrip = true, Limit = control, LimitReferenceSeconds = ReferenceSeconds,
            Tactics = tactics, Racecraft = racecraft, StartReactionSeconds = startReactionSeconds,
        };
    }

    private static readonly ConditionalWeakTable<LimitPlan, PlanLine> Shared = new();

    /// <summary>Ce que les pilotes d'un même plan partagent et que personne ne modifie : la ligne sur le couloir, et la vitesse du profil à pleine adhérence à chaque nœud de ce couloir.</summary>
    private sealed class PlanLine
    {
        public PlanLine(LimitPlan plan)
        {
            LimitPath path = plan.Course.Path;
            Line = new RacingLine(plan.Corridor, path.NodeOffsets);
            NodeSpeeds = AtNodes(plan.Course.Speeds(0, 0), path, plan.Corridor.Count);
        }

        public RacingLine Line { get; }
        public float[] NodeSpeeds { get; }

        /// <summary>Le profil, lu aux stations, ramené aux nœuds du couloir (les stations croissent avec <see cref="LimitPath.NodeAt"/>).</summary>
        private static float[] AtNodes(ReadOnlySpan<float> speeds, LimitPath path, int nodes)
        {
            float[] result = new float[nodes];
            int k = 0;
            for (int node = 0; node < nodes; node++)
            {
                while (k + 1 < path.Count && path.NodeAt[k + 1] <= node) k++;
                float from = path.NodeAt[k], to = k + 1 < path.Count ? path.NodeAt[k + 1] : nodes;
                float t = to > from ? Math.Clamp((node - from) / (to - from), 0f, 1f) : 0f;
                result[node] = float.Lerp(speeds[k], speeds[k + 1 < path.Count ? k + 1 : 0], t);
            }
            return result;
        }
    }
}
