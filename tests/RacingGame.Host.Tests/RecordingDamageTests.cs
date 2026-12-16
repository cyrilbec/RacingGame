using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/RecordingDamageChecks.cs (plan 126).</summary>
public sealed class RecordingDamageTests
{
    [Fact(DisplayName = "Dégâts : aéro, refroidissement et moteur (appui, eau sur 60 s, surrégime, casse, moteur serré, VisualOnly)")]
    public void DamageScenarios_AeroCoolingEngine()
    {
        DamageScenarios.AeroCoolingEngine(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : tableau de bord damageWarning, force audio et réglage du mode")]
    public void DamageScenarios_WarningAudioSetting()
    {
        DamageScenarios.WarningAudioSetting(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
