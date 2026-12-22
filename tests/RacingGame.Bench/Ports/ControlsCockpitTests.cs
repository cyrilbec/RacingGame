using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Sites porte:Bench portés de Registres/ControlsCockpitChecks.cs (plan 127). Les deux contrôles de zéro allocation sont dans <see cref="AllocationsTests"/>.</summary>
[Collection("Horloge")]
public sealed class ControlsCockpitTests
{
    [Fact(DisplayName = "FFB : processeur injecté (runtime simulé, profil, repli)")]
    public void FfbProcessorCatalogScenarios_VerifyInjected() => Banc.Run(FfbProcessorCatalogScenarios.VerifyInjected);

    [Fact(DisplayName = "runtime DirectInput : cadence configurée, statut et arrêt du travailleur")]
    public void DirectInputRuntimeScenarios_VerifySimulatedLifecycle() => Banc.Run(DirectInputRuntimeScenarios.VerifySimulatedLifecycle);

    [Fact(DisplayName = "boucle pilote : retard des axes par l'image")]
    public void PilotAxisDelayBench_AxisDelayThroughImage() => Banc.Run(PilotAxisDelayBench.AxisDelayThroughImage);

    [Fact(DisplayName = "boucle pilote : retard des axes rapides")]
    public void PilotAxisDelayBench_AxisDelayThroughFastChannel() => Banc.Run(PilotAxisDelayBench.AxisDelayThroughFastChannel);

    [Fact(DisplayName = "temps réel : peloton de 31 adversaires, tous du mode nouveau, 1 000 Hz, sec puis pluie et gomme, série et 2 travailleurs")]
    public void RealtimeBench_Peloton() => Banc.Run(() => RealtimeBench.Peloton(TestPaths.Vehicles, SebringFixture.Stage.Value));

    [Fact(DisplayName = "temps réel : peloton de 31 adversaires pilotés par AiRoster (pilote à la limite), 1 000 Hz, sec puis pluie et gomme, série et 2 travailleurs")]
    public void RealtimeBench_PelotonLimite() => Banc.Run(() => RealtimeBench.Peloton(TestPaths.Vehicles, SebringFixture.Stage.Value, TestPaths.Content));

    [Fact(DisplayName = "ReplayHybrideTailleBench : 31 IA, 120 s à 1 000 Hz, taille extrapolée à 1 h sous 360 Mo (états sous 120 Mo)")]
    public void ReplayHybrideTailleBench_Taille() => Banc.Run(() => ReplayHybrideTailleBench.Taille(TestPaths.Vehicles, SebringFixture.Stage.Value));

    [Fact(DisplayName = "RollbackCout : sauvegarde, restauration et re-simulation (mesure 4 du plan 137)")]
    public void RollbackCoutBench_Cout() => Banc.Run(() => RollbackCoutBench.Cout(TestPaths.Vehicles, SebringFixture.Stage.Value));

    [Fact(DisplayName = "temps réel : pire cas du retard à 1 000 Hz")]
    public void RealtimeBench_WorstCaseLateness() => Banc.Run(() => RealtimeBench.WorstCaseLateness(TestVehicles.Specs(TestVehicles.ReferenceId)));

    [Fact(DisplayName = "Fréquences temps réel par défaut : physique 1 000 Hz et FFB 360 Hz")]
    public void FfbRateBench_DefaultRealtimeRates() => Banc.Run(() => FfbRateBench.DefaultRealtimeRates(TestVehicles.Specs(TestVehicles.ReferenceId)));

    [Fact(DisplayName = "Fréquence FFB temps réel : 2 000/1 000 Hz un envoi par lot, 400/360 Hz sans lot sauté")]
    public void FfbRateBench_RealtimeFfbRate() => Banc.Run(() => FfbRateBench.RealtimeFfbRate(TestVehicles.Specs(TestVehicles.ReferenceId)));
}
