using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;

namespace RacingGame.Session.Hosting;

/// <summary>
/// Ce dont le serveur local a besoin pour composer ses voitures : fréquence, piste, gomme et eau partagées, adversaires et pilotes.
/// <paramref name="AiPipeline"/> : le monde des IA tourne dans un thread à part, un lot derrière le joueur (contrat-pipeline.md) ; il impose le mode réseau et une latence d'au moins
/// 2 lots, et reste sans effet sans adversaire. <paramref name="SeparateServer"/> : le mode réseau, sans thread, avec des conditions nulles (la référence du pipeline).
/// </summary>
public sealed record RaceCompositionContext(
    SimulationRate Rate, StageSetup Stage, TrackRubberState? Rubber, TrackWaterState? Water, TireStartConditions Tires, DamageMode PlayerDamage,
    IReadOnlyList<OpponentRequest> Opponents, Func<int, IDriverCommandSource>? OpponentDriverFactory,
    Func<SimulationSetup, IVehicleSimulation>? SimulationFactory, int Workers, int LatencyBatches = 1, int RaceLaps = 0, NetworkConditions Network = default,
    bool AiPipeline = false, bool SeparateServer = false)
{
    /// <summary>Mode réseau : piste du serveur séparée, effets et classement sérialisés, voitures de la course vues par messages seulement.</summary>
    public bool NetworkMode => !Network.IsNone || SeparateServer || (AiPipeline && Opponents.Count > 0);
}

/// <summary>
/// Ce que la composition rend à la session : la connexion, le serveur local à avancer et le propriétaire à libérer avec elle.
/// <paramref name="ClockRate"/> : partie rejointe sur le réseau, correction de cadence de l'horloge du client (<c>ClockSync.Rate</c>, dans [-0,005 ; 0,005]) que l'hôte applique
/// à chaque image à la vitesse de la boucle ; nul : la boucle garde sa vitesse.
/// </summary>
public sealed record RaceAttachment(IRaceConnection Connection, ILocalRaceServer? LocalServer, IDisposable? Owner, bool PredictsRemoteCars = false, Func<double>? ClockRate = null);

/// <summary>Création d'un adversaire : même piste, même eau et même gomme que le joueur, dont seul le solveur fait avancer l'eau.</summary>
public static class OpponentSolverFactory
{
    public static IVehicleSimulation Create(OpponentRequest opponent, RaceCompositionContext context)
    {
        StageSetup stage = context.Stage;
        SimulationSetup setup = new(opponent.Specs, stage.Terrain, stage.Terrain, PitLimitKph: stage.PitLimitKph,
            Rubber: context.Rubber, Water: context.Water, AdvancesTrackState: false,
            // Dégâts visuels seulement : la caisse des adversaires s'écrase (publiée dans la vue), sans effet sur leur dynamique.
            Damage: context.PlayerDamage == DamageMode.Off ? DamageMode.Off : DamageMode.VisualOnly, Tires: context.Tires,
            // Brosse discrétisée à 10 éléments pour les adversaires (coût du peloton) ; le joueur reste à 32.
            BrushElements: PhysicsModelRevision.OpponentElementCount);
        return context.SimulationFactory is { } factory
            ? factory(setup) ?? throw new InvalidOperationException("The simulation factory returned no solver.")
            : new VehicleSimulator(setup);
    }
}
