using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;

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

    /// <summary>Un pilote de ce plan : son propre contrôle sur le cours partagé, les pneus au départ donnés (nul : les conditions du jeu, 20 °C sans couvertures).</summary>
    public AiDriver CreateDriver(in VehicleSpecs specs, TireStartConditions? tires, DriverStyle? style)
    {
        LimitControl control = new(in specs, Course, Gains);
        control.StartTires(tires, TirePlateau);
        return new AiDriver(in specs, new RacingLine(Corridor, Course.Path.NodeOffsets), Capability) { Style = style, BindsWetGrip = true, Limit = control, LimitReferenceSeconds = ReferenceSeconds };
    }
}
