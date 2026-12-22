using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>Une voiture de la grille d'IA : véhicule, caractéristiques et configuration physique.</summary>
public readonly record struct AiRosterCar(string VehicleId, VehicleSpecs Specs, VehicleConfiguration Configuration);

/// <summary>
/// Grille d'IA (plan 141, contrat-pilotes.md, § 5 ; plan 143, prompt 06) : un pilote par adversaire, avec un style tiré de la graine et de l'emplacement. Sur un circuit bouclé
/// le pilote est celui « à la limite » du couple (<see cref="AiLineSource.ResolveLimit"/>, cran 1 ou 2) ; sinon le pilote historique, sur sa ligne résolue. Une spéciale avec de
/// l'eau ne donne le pilote à la limite qu'à un bloc dont <see cref="AI.Limit.LimitLine.WetValidated"/> est vrai ; les autres gardent le pilote historique.
/// </summary>
/// <param name="personality">Personnalité d'un emplacement ; nul : tirée de la graine (<see cref="DriverPersonality.Draw"/>). Pour les tests.</param>
public sealed class AiRoster(AiLineSource lines, int level = AiRoster.DefaultLevel, ulong seed = AiRoster.DefaultSeed, Func<int, DriverPersonality>? personality = null)
{
    public const int DefaultLevel = 80;
    public const ulong DefaultSeed = 1;

    /// <summary>The drivers see the cars around: they follow, avoid and race them (plans 142 and 144). False: each one drives alone, as in plan 143.</summary>
    public bool Avoidance { get; init; } = true;

    /// <summary>Fabrique de pilotes pour <paramref name="cars"/> ; les lignes sont résolues à l'appel, donc à la composition.</summary>
    public Func<int, IDriverCommandSource> Factory(StageSetup stage, string stageId, IReadOnlyList<AiRosterCar> cars)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(cars);
        // Les pneus partent comme ceux de la partie (conditions du circuit) : le pilote à la limite en tient compte.
        TireStartConditions tires = new(stage.Weather.Evaluate(0).AirTemperatureC, stage.TireBlanketC, stage.TireBlanketC);
        bool water = stage.CreateWater() is not null;
        // Avec la perception : la ligne et la vitesse de la ligne du pilote historique, partagées entre les voitures d'un même modèle (immuables).
        Dictionary<(string Vehicle, string Compound, int Mass), (RacingLine Line, RacecraftTrack Track)> shared = [];
        return index =>
        {
            AiRosterCar car = cars[index];
            VehicleSpecs specs = car.Specs;
            DriverStyle style = new(personality?.Invoke(index) ?? DriverPersonality.Draw(seed, index), level, seed, index);
            // Sous la pluie, le pilote à la limite n'est fabriqué que pour un bloc dont le relais de pluie a été validé (L8) ; sinon le pilote historique.
            float reaction = Avoidance ? StartGateDriver.DrawReactionSeconds(seed, index, level) : 0f;
            if (lines.ResolveLimit(stage, stageId, car.VehicleId, in specs, car.Configuration) is { } plan && (!water || plan.WetValidated))
                return Avoidance ? plan.CreateDriver(in specs, tires, style, stage.Course.Road, reaction) : plan.CreateDriver(in specs, tires, style);
            LearnedLine line = lines.Resolve(stage, stageId, car.VehicleId, in specs, car.Configuration, out _);
            if (!Avoidance)
                return new AiDriver(in specs, line.LineOn(stage, in specs), line.Capability, line.Pace, line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction)
                {
                    Style = style,
                    BindsWetGrip = true,
                };
            (string, string, int) key = (car.VehicleId, specs.TireCompoundName ?? "slick", (int)MathF.Round(specs.MassKg / 10f));
            if (!shared.TryGetValue(key, out (RacingLine Line, RacecraftTrack Track) kit))
            {
                RacingLine racingLine = line.LineOn(stage, in specs);
                kit = (racingLine, new RacecraftTrack(racingLine, SpeedProfile.Compute(racingLine, line.Capability, line.Pace, line.SpeedScale, SpeedProfile.RobustBrakeFraction)));
                shared[key] = kit;
            }
            float aggression = style.Personality.Aggression;
            TacticalPlanner tactics = new(stage.Course.Road, kit.Line, aggression);
            return new AiDriver(in specs, kit.Line, line.Capability, line.Pace, line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction)
            {
                Style = style,
                BindsWetGrip = true,
                Tactics = tactics,
                Racecraft = new RacecraftPlanner(kit.Track, aggression, tactics),
                StartReactionSeconds = reaction,
            };
        };
    }
}
