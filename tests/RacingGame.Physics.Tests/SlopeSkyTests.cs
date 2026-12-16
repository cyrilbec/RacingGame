using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/SlopeSkyChecks.cs (plan 126).</summary>
public sealed class SlopeSkyTests
{
    [Fact(DisplayName = "dévers : A, sans drapeau, 31° en travers (hauteurs de bande)")]
    public void TireContactSlopeScenarios_CaseA()
    {
        TireContactSlopeScenarios.CaseA(TestVehicles.Specs("porsche_992_gt3_cup"));
    }

    [Fact(DisplayName = "dévers : B, avec drapeau, 31° en travers (patch dans le plan tangent)")]
    public void TireContactSlopeScenarios_CaseB()
    {
        TireContactSlopeScenarios.CaseB(TestVehicles.Specs("porsche_992_gt3_cup"));
    }

    [Fact(DisplayName = "dévers : C1, sans drapeau, 31° en long (hauteurs de bande)")]
    public void TireContactSlopeScenarios_CaseC1()
    {
        TireContactSlopeScenarios.CaseC1(TestVehicles.Specs("porsche_992_gt3_cup"));
    }

    [Fact(DisplayName = "dévers : C2, avec drapeau, 31° en long (patch dans le plan tangent)")]
    public void TireContactSlopeScenarios_CaseC2()
    {
        TireContactSlopeScenarios.CaseC2(TestVehicles.Specs("porsche_992_gt3_cup"));
    }

    [Fact(DisplayName = "dévers : D, 5° avec et sans drapeau (inchangé)")]
    public void TireContactSlopeScenarios_CaseD()
    {
        TireContactSlopeScenarios.CaseD(TestVehicles.Specs("porsche_992_gt3_cup"));
    }

    [Fact(DisplayName = "dévers : E, marche sur sol plat avec et sans drapeau (inchangé)")]
    public void TireContactSlopeScenarios_CaseE()
    {
        TireContactSlopeScenarios.CaseE(TestVehicles.Specs("porsche_992_gt3_cup"));
    }
}
