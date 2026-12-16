using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/PowertrainChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class PowertrainAllocationsTests
{
    [Fact(DisplayName = "rotors : 0 octet alloué par pas (roues et moteur en rotation)")]
    public void RotorGyroScenarios_NoAllocation()
    {
        RotorGyroScenarios.NoAllocation(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}

/// <summary>Contrôles portés de Registres/PowertrainChecks.cs (plan 126).</summary>
public sealed class PowertrainTests
{
    [Fact(DisplayName = "moteur : frottements, M1 FMEP et couple de frottement (4,194 L, 2000 et 9000 tr/min)")]
    public void PowertrainPhysicsScenarios_FrictionM1()
    {
        PowertrainPhysicsScenarios.FrictionM1();
    }

    [Fact(DisplayName = "moteur : frottements, M2 pompage à gaz fermés (26,700 N·m)")]
    public void PowertrainPhysicsScenarios_FrictionM2()
    {
        PowertrainPhysicsScenarios.FrictionM2();
    }

    [Fact(DisplayName = "moteur : frottements, M4 combustion coupée (-124,817 N·m)")]
    public void PowertrainPhysicsScenarios_FrictionM4()
    {
        PowertrainPhysicsScenarios.FrictionM4();
    }

    [Fact(DisplayName = "moteur : wastegate, T2 fraction d'un pas (0,0016653)")]
    public void PowertrainPhysicsScenarios_WastegateT2()
    {
        PowertrainPhysicsScenarios.WastegateT2();
    }

    [Fact(DisplayName = "moteur : push-to-pass, P1 quota après 10 s actives")]
    public void PowertrainPhysicsScenarios_PushToPassP1()
    {
        PowertrainPhysicsScenarios.PushToPassP1();
    }

    [Fact(DisplayName = "moteur : push-to-pass, P2 activation refusée sans quota")]
    public void PowertrainPhysicsScenarios_PushToPassP2()
    {
        PowertrainPhysicsScenarios.PushToPassP2();
    }

    [Fact(DisplayName = "moteur : push-to-pass, P3 délai de réactivation")]
    public void PowertrainPhysicsScenarios_PushToPassP3()
    {
        PowertrainPhysicsScenarios.PushToPassP3();
    }

    [Fact(DisplayName = "freins : thermique, B1 bilan de chaleur du disque")]
    public void PowertrainPhysicsScenarios_BrakeB1()
    {
        PowertrainPhysicsScenarios.BrakeB1();
    }

    [Fact(DisplayName = "freins : thermique, B4 refroidissement par le vent, jamais sous l'ambiante")]
    public void PowertrainPhysicsScenarios_BrakeB4()
    {
        PowertrainPhysicsScenarios.BrakeB4();
    }
}
