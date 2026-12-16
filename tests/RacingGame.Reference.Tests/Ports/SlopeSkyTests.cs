using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/SlopeSkyChecks.cs (plan 127) : Hôte.</summary>
public sealed class SlopeSkyTests
{
    [Fact(DisplayName = "host : gamehost, peluche (volumes de contact renvoyés à chaque image : même état qu'après un envoi unique)")]
    public void FrontiereClientScenarios_VerifyKeychainContactsResent()
    {
        FrontiereClientScenarios.VerifyKeychainContactsResent();
    }
}
