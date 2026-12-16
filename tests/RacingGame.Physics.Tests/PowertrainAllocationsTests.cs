using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/PowertrainChecks.cs (plan 126).</summary>
[Collection("Allocations")]
public sealed class PowertrainAllocationsTests
{
    [Fact(DisplayName = "rotors : précession des roues sous lacet imposé (Σ I·ω·Ω) et pivot de direction")]
    public void RotorGyro_WheelPrecession()
    {
        RotorGyroScenarios.WheelPrecession(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "rotors : réaction du moteur au point mort (−I_e·α_e, premier pas)")]
    public void RotorGyro_EngineReaction()
    {
        RotorGyroScenarios.EngineReaction(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
