using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Prompt 06 : variante GT3 R du mode nouveau (<c>variants/2024_porsche_992_gt3_r.physicsmodel.json</c>, posée sur le manifeste par
/// <see cref="PhysicsModelVariant"/> ou, ici, par <see cref="Manifest"/>). Le cas vérifie que le bloc se charge, que les raideurs dérivées
/// (<c>C_α</c>, <c>C_κ</c>, <c>σ</c> à la charge nominale) restent dans les plages publiées de la littérature (Pacejka, <i>Tire and Vehicle
/// Dynamics</i> : raideur de dérive de 20 à 50 par radian et par unité de charge pour un pneu de compétition, longueur de relaxation de
/// 0,2 à 0,6 m), et que la voiture se comporte comme l'historique à 40 % près en virage établi, avec un miroir gauche/droite et sans
/// allocation. Les plages sont des estimations de la littérature, pas la mesure courante.
/// </summary>
internal static partial class PhysiqueModeleScenarios
{
    private const double NominalLoadN = 4500, WheelRadiusM = .3475;

    internal static string VariantText(string vehicleId)
    {
        string file = Path.Combine(AppContext.BaseDirectory, "variants", vehicleId + ".physicsmodel.json");
        if (!File.Exists(file)) throw new InvalidOperationException($"P6 : variante absente ({file}).");
        return File.ReadAllText(file);
    }

}
