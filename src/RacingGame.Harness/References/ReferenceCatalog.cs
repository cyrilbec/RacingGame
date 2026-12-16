using RacingGame.Harness.References.Courses;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness.References;

public interface IReferenceCourse
{
    string Id { get; }

    /// <summary>perturb : appliqué aux spécifications avant la construction du solveur.</summary>
    ReferenceTrace Run(Func<VehicleSpecs, VehicleSpecs>? perturb = null);
}

public static class ReferenceCatalog
{
    /// <summary>Courses du lot A (solveur seul, piste plate), prompt 05, puis du lot B (circuits et sessions), prompt 06.</summary>
    public static IReadOnlyList<IReferenceCourse> All { get; } =
    [
        new ADepartPassagesGt3r(), new AFreinageAbsGt3r(), new AVirageLimiteMercedes(), new AAeroHauteVitesseMercedes(),
        new ATractionVirageCup(), new ALimiteurStandIndycar(), new ACarburantTemperaturesMercedes(), new ACercle35mGt3r(),
        new APluieEssuieGlaceGt3r(), new AVibreursBossesDallesGt3r(),
        new BSebringIaGt3r(), new BSebringPluieGt3r(), new BSebringDegatsMercedes(), new BSebringEchauffementGt3r(),
        new BSebringAdversairesGt3r(), new BLongBeachVirage6Indycar(), new BSebringVentOrageGt3r(), new BSebringPassagesCup()
    ];

    public static IReferenceCourse Get(string id) => All.FirstOrDefault(c => c.Id == id) ?? throw new ArgumentException($"Course de référence inconnue : {id}.");
}
