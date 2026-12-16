using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles portés de Registres/RubberSurfaceChecks.cs (plan 126).</summary>
public sealed class RubberSurfaceTests
{
    [Fact(DisplayName = "débris : format et rejeu")]
    public void TrackDebrisScenarios_FormatAndReplay()
    {
        TrackDebrisScenarios.FormatAndReplay(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
