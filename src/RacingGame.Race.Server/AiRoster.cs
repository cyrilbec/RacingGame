using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>Une voiture de la grille d'IA : véhicule, caractéristiques et configuration physique.</summary>
public readonly record struct AiRosterCar(string VehicleId, VehicleSpecs Specs, VehicleConfiguration Configuration);

/// <summary>
/// Grille d'IA (plan 141, contrat-pilotes.md, § 5 ; plan 143, prompt 06) : un pilote par adversaire, avec un style tiré de la graine et de l'emplacement. Sur un circuit bouclé
/// sec, le pilote est celui « à la limite » du couple (<see cref="AiLineSource.ResolveLimit"/>, cran 1 ou 2) ; sinon le pilote historique, sur sa ligne résolue. L'eau n'agit pas
/// encore sur le pilote à la limite : une spéciale avec de l'eau garde le pilote historique.
/// </summary>
/// <param name="personality">Personnalité d'un emplacement ; nul : tirée de la graine (<see cref="DriverPersonality.Draw"/>). Pour les tests.</param>
public sealed class AiRoster(AiLineSource lines, int level = AiRoster.DefaultLevel, ulong seed = AiRoster.DefaultSeed, Func<int, DriverPersonality>? personality = null)
{
    public const int DefaultLevel = 80;
    public const ulong DefaultSeed = 1;

    /// <summary>Fabrique de pilotes pour <paramref name="cars"/> ; les lignes sont résolues à l'appel, donc à la composition.</summary>
    public Func<int, IDriverCommandSource> Factory(StageSetup stage, string stageId, IReadOnlyList<AiRosterCar> cars)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(cars);
        // Les pneus partent comme ceux de la partie (conditions du circuit) : le pilote à la limite en tient compte.
        TireStartConditions tires = new(stage.Weather.Evaluate(0).AirTemperatureC, stage.TireBlanketC, stage.TireBlanketC);
        bool water = stage.CreateWater() is not null;
        return index =>
        {
            AiRosterCar car = cars[index];
            VehicleSpecs specs = car.Specs;
            DriverStyle style = new(personality?.Invoke(index) ?? DriverPersonality.Draw(seed, index), level, seed, index);
            if (!water && lines.ResolveLimit(stage, stageId, car.VehicleId, in specs, car.Configuration) is { } plan)
                return plan.CreateDriver(in specs, tires, style);
            LearnedLine line = lines.Resolve(stage, stageId, car.VehicleId, in specs, car.Configuration, out _);
            return new AiDriver(in specs, line.LineOn(stage, in specs), line.Capability, line.Pace, line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction)
            {
                Style = style,
                BindsWetGrip = true,
            };
        };
    }
}
