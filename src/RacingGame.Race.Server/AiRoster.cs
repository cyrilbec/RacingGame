using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>Une voiture de la grille d'IA : véhicule, caractéristiques et configuration physique.</summary>
public readonly record struct AiRosterCar(string VehicleId, VehicleSpecs Specs, VehicleConfiguration Configuration);

/// <summary>Grille d'IA (plan 141, contrat-pilotes.md, § 5) : un pilote par adversaire, sur sa ligne résolue, avec un style tiré de la graine et de l'emplacement.</summary>
public sealed class AiRoster(AiLineSource lines, int level = AiRoster.DefaultLevel, ulong seed = AiRoster.DefaultSeed)
{
    public const int DefaultLevel = 80;
    public const ulong DefaultSeed = 1;

    /// <summary>Fabrique de pilotes pour <paramref name="cars"/> ; les lignes sont résolues à l'appel, donc à la composition.</summary>
    public Func<int, IDriverCommandSource> Factory(StageSetup stage, string stageId, IReadOnlyList<AiRosterCar> cars)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(cars);
        return index =>
        {
            AiRosterCar car = cars[index];
            VehicleSpecs specs = car.Specs;
            LearnedLine line = lines.Resolve(stage, stageId, car.VehicleId, in specs, car.Configuration, out _);
            return new AiDriver(in specs, line.LineOn(stage, in specs), line.Capability, line.Pace, line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction)
            {
                Style = new DriverStyle(DriverPersonality.Draw(seed, index), level, seed, index),
                BindsWetGrip = true,
            };
        };
    }
}
