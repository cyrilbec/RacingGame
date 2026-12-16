using Xunit;

namespace RacingGame.Architecture.Tests;

/// <summary>Règles d'architecture portées de Registres/SlopeSkyChecks.cs (plan 126).</summary>
public sealed class SlopeSkyTests
{
    [Fact(DisplayName = "architecture : dépendances des projets")]
    public void Architecture_Verify() => ArchitectureScenarios.Verify();

    [Fact(DisplayName = "architecture : composants (dossier = espace de noms)")]
    public void Architecture_VerifyComponents() => ArchitectureScenarios.VerifyComponents();
}
