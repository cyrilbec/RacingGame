using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/TracksideChecks.cs (plan 127).</summary>
public sealed class TracksideTests
{
    [Fact(DisplayName = "mobiles bord de piste : sommeil réveil et snapshot")]
    public void MobileObjectScenarios_SleepWakeAndSnapshot()
    {
        MobileObjectScenarios.SleepWakeAndSnapshot();
    }

    [Fact(DisplayName = "mobiles bord de piste : rupture et réinitialisation")]
    public void MobileObjectScenarios_BreakingAndReset()
    {
        MobileObjectScenarios.BreakingAndReset();
    }

    [Fact(DisplayName = "mobiles bord de piste : GrilleIdentiqueBoucle")]
    public void MobileObjectScenarios_GrilleIdentiqueBoucle()
    {
        MobileObjectScenarios.GrilleIdentiqueBoucle(Path.Combine(TestPaths.Content, "stages", "sebring"), HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "bord de piste : OptionCoupee")]
    public void BordDePisteScenarios_OptionCoupee()
    {
        BordDePisteScenarios.OptionCoupee(Path.Combine(TestPaths.Content, "stages", "sebring"), HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "bord de piste : DebrisAbsentSansObjet")]
    public void BordDePisteScenarios_DebrisAbsentSansObjet()
    {
        BordDePisteScenarios.DebrisAbsentSansObjet();
    }

    [Fact(DisplayName = "barrières pneus : empreinte sans configuration")]
    public void TireBarrierScenarios_UnconfiguredFingerprint()
    {
        TireBarrierScenarios.UnconfiguredFingerprint(TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }

    [Fact(DisplayName = "mobiles bord de piste : empreinte sans configuration")]
    public void MobileObjectScenarios_UnconfiguredFingerprint()
    {
        MobileObjectScenarios.UnconfiguredFingerprint(TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }

    [Fact(DisplayName = "pilote Sebring : rejeu à 60 et 144 images/s")]
    public void TracksidePilotScenarios_Replay()
    {
        TracksidePilotScenarios.Replay(TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value);
    }
}
