using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/ImpactAudioChecks.cs (plan 126), jamais en parallèle (mesure d'allocation).</summary>
[Collection("Allocations")]
public sealed class ImpactAudioTests
{
    public static IEnumerable<object[]> SolverFingerprint_VerifyNewModelCas() =>
        VehiclePackages.PackageFolders(TestPaths.Vehicles).Select(folder => new object[] { Path.GetFileName(folder) });

    [Theory(DisplayName = "Empreinte du mode nouveau au bit près : {0}, 400 et 1 000 Hz, dix manœuvres")]
    [MemberData(nameof(SolverFingerprint_VerifyNewModelCas))]
    public void SolverFingerprint_VerifyNewModel(string packageId)
    {
        SolverFingerprintScenarios.VerifyNewModel(Path.Combine(TestPaths.Vehicles, packageId), update: false);
    }
}
