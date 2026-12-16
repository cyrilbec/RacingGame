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
    /// <summary>Vide jusqu'au prompt 05.</summary>
    public static IReadOnlyList<IReferenceCourse> All { get; } = [];

    public static IReferenceCourse Get(string id) => All.FirstOrDefault(c => c.Id == id) ?? throw new ArgumentException($"Course de référence inconnue : {id}.");
}
