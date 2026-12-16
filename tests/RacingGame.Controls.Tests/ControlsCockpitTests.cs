using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Controls.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/ControlsCockpitChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class ControlsCockpitAllocationsTests
{
    [Fact(DisplayName = "axes rapides : équivalence avec la résolution de l'image, canal sans allocation")]
    public void PilotLoopScenarios_FastAxesMatchImage()
    {
        PilotLoopScenarios.FastAxesMatchImage();
    }

    [Fact(DisplayName = "axes rapides : priorités")]
    public void PilotLoopScenarios_FastAxisPriorities()
    {
        PilotLoopScenarios.FastAxisPriorities();
    }

    [Fact(DisplayName = "contrôles : banque d'échantillons sans allocation")]
    public void ControlsScenarios_VerifySampleBank()
    {
        ControlsScenarios.VerifySampleBank();
    }
}

/// <summary>Contrôles portés de Registres/ControlsCockpitChecks.cs (plan 126).</summary>
public sealed class ControlsCockpitTests
{
    [Fact(DisplayName = "réglages utilisateur par véhicule : FOV, siège, magasin et migration")]
    public void VehicleSettingsScenarios_Verify()
    {
        VehicleSettingsScenarios.Verify();
    }

    [Fact(DisplayName = "commandes hors client : réglages du véhicule")]
    public void CommandMappingScenarios_VehicleSettings()
    {
        CommandMappingScenarios.VehicleSettings();
    }

    [Fact(DisplayName = "commandes hors client : commande de conduite")]
    public void CommandMappingScenarios_DrivingCommand()
    {
        CommandMappingScenarios.DrivingCommand();
    }
}
