using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;
using static RacingGame.Harness.ContactAsymetriqueScenarios;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 136, prompt 05 : les contacts du joueur contre une IA passent par la connexion (fantôme, <c>ContactMessage</c>, impulsion externe), avec la
/// pile complète (session et serveur local). Les références sont les constantes symétriques de <see cref="ContactAsymetriqueTests"/>.
/// </summary>
public sealed class ContactConnexionTests
{
    private static VehicleSpecs Specs() => TestVehicles.Specs(TestVehicles.ReferenceId);

    public static TheoryData<ContactCase, int, float, float, float> References => new()
    {
        { ContactCase.RearEnd, 1000, ContactAsymetriqueTests.SymRearDvA1000, ContactAsymetriqueTests.SymRearDvB1000, ContactAsymetriqueTests.SymRearImpulse1000 },
        { ContactCase.RearEnd, 2000, ContactAsymetriqueTests.SymRearDvA2000, ContactAsymetriqueTests.SymRearDvB2000, ContactAsymetriqueTests.SymRearImpulse2000 },
        { ContactCase.LateralInCorner, 1000, ContactAsymetriqueTests.SymLateralDvA1000, ContactAsymetriqueTests.SymLateralDvB1000, ContactAsymetriqueTests.SymLateralImpulse1000 },
        { ContactCase.LateralInCorner, 2000, ContactAsymetriqueTests.SymLateralDvA2000, ContactAsymetriqueTests.SymLateralDvB2000, ContactAsymetriqueTests.SymLateralImpulse2000 },
    };

    private static void Within(float tolerance, float expected, float actual, string label) =>
        Assert.True(MathF.Abs(actual - expected) <= tolerance * MathF.Abs(expected), $"{label} : attendu {expected} ±{tolerance:P1}, obtenu {actual} ({(actual - expected) / expected:P1})");

    [Theory(DisplayName = "contacts par la connexion : ΔV des deux voitures et impulsion de A à ±10 % du symétrique")]
    [MemberData(nameof(References))]
    public void Connexion_DansLaPorte(ContactCase contactCase, int hz, float dvA, float dvB, float impulse)
    {
        ConnectionOutcome outcome = ThroughConnection(Specs(), contactCase, hz, ContactAsymetriqueTests.RearOffsetMeters);
        Within(.10f, dvA, outcome.Indicators.DeltaVA, "ΔV A");
        Within(.10f, dvB, outcome.Indicators.DeltaVB, "ΔV B");
        Within(.10f, impulse, outcome.Indicators.ImpulseA, "impulsion A");
        // La voiture du serveur est planifiée à 550 Hz et reçoit l'impulsion un pas plus tard : l'interpénétration dépasse un peu celle du symétrique (au plus 5 cm).
        float symmetric = Compare(Specs(), contactCase, hz, rearOffsetMeters: ContactAsymetriqueTests.RearOffsetMeters).Symmetric.Penetration;
        Assert.True(outcome.Indicators.Penetration <= symmetric + .05f, $"interpénétration {outcome.Indicators.Penetration} m contre {symmetric} m en symétrique");
    }

    [Theory(DisplayName = "contacts par la connexion : somme des impulsions de la paire nulle, une application par pas et par côté, rien en vol ni perdu")]
    [MemberData(nameof(References))]
    public void Connexion_Registre(ContactCase contactCase, int hz, float dvA, float dvB, float impulse)
    {
        _ = (dvA, dvB, impulse);
        ConnectionOutcome outcome = ThroughConnection(Specs(), contactCase, hz, ContactAsymetriqueTests.RearOffsetMeters);
        Assert.True(outcome.Sent > 0, "aucune impulsion envoyée");
        Assert.True(outcome.PairImbalanceNs <= 1e-6, $"somme des impulsions de la paire {outcome.PairImbalanceNs} N·s");
        // La dernière impulsion émise au dernier pas n'a pas encore été livrée.
        Assert.True(outcome.Sent - outcome.Applied is >= 0 and <= 1, $"{outcome.Sent} impulsions envoyées, {outcome.Applied} appliquées");
        Assert.True(outcome.MaxSentPerStep <= 1, $"{outcome.MaxSentPerStep} impulsions envoyées au même pas à une voiture");
        Assert.True(outcome.MaxAppliedPerStep <= 1, $"{outcome.MaxAppliedPerStep} impulsions appliquées au même pas par une voiture");
        Assert.Equal(0, outcome.InFlightOverflow);
        Assert.Equal(0L, outcome.Dropped);
    }
}
