using System.Globalization;

namespace RacingGame.Tests.Support;

/// <summary>Fixture d'assemblage : les tests tournent en culture invariante (nombres et dates indépendants de la machine).</summary>
public sealed class InvariantCultureFixture
{
    public InvariantCultureFixture()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
    }
}
