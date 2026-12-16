using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/TerrainWildlifeChecks.cs (plan 127).</summary>
public sealed class TerrainWildlifeTests
{
    [Fact(DisplayName = "dents : sans fichier (état identique au bit)")]
    public void KerbTeethSolverScenarios_SansFichier()
    {
        KerbTeethSolverScenarios.SansFichier(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "dalles : sans fichier (état identique au bit)")]
    public void SlabJointSolverScenarios_SansFichier()
    {
        SlabJointSolverScenarios.SansFichier(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "eau sur la piste : bilan de masse, équilibre, cuvette, séchage, trajectoire des roues, états initiaux, déterminisme")]
    public void TrackWaterScenarios_Verify()
    {
        TrackWaterScenarios.Verify();
    }

    [Fact(DisplayName = "météo et rejeu : averse x20 enregistrée puis rejouée (solveur et eau), replay sec sans champ, composé inconnu refusé")]
    public void WeatherReplayScenarios_Verify()
    {
        WeatherReplayScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }
}
