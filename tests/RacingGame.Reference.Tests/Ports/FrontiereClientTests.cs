using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/FrontiereClientChecks.cs (plan 127).</summary>
public sealed class FrontiereClientTests
{
    [Fact(DisplayName = "défaut de simulation : NaN injecté (boucle temps réel, retour de force nul en moins de 35 ms, Porsche 992)")]
    public void SimulationFaultScenarios_InjectedNan()
    {
        SimulationFaultScenarios.InjectedNan(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "défaut de simulation : publié par l'hôte (un événement SimulationFault, Health.Faulted = 1)")]
    public void SimulationFaultScenarios_PublishedByHost()
    {
        SimulationFaultScenarios.PublishedByHost();
    }
}
