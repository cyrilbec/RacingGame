using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;
using static RacingGame.Harness.ContactAsymetriqueScenarios;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>Plan 138, prompt 08 (contrat-contacts.md, section 5) : contacts entre deux humains sur le banc à deux clients, conditions Reference, 1 000 Hz.</summary>
public sealed class ContactReseauTests
{
    private static readonly Dictionary<ContactCase, Lazy<ContactReseauScenarios.Result>> Runs = new()
    {
        [ContactCase.RearEnd] = new(() => ContactReseauScenarios.Run(TestVehicles.Specs(TestVehicles.ReferenceId), TestVehicles.ReferenceId, ContactCase.RearEnd)),
        [ContactCase.LateralInCorner] = new(() => ContactReseauScenarios.Run(TestVehicles.Specs(TestVehicles.ReferenceId), TestVehicles.ReferenceId, ContactCase.LateralInCorner)),
    };

    public static TheoryData<ContactCase> Cases => new() { ContactCase.RearEnd, ContactCase.LateralInCorner };

    private static void Within(float tolerance, float expected, float actual, string label) =>
        Assert.True(MathF.Abs(actual - expected) <= tolerance * MathF.Abs(expected), $"{label} : attendu {expected} ±{tolerance:P0}, obtenu {actual} ({(actual - expected) / expected:P1})");

    [Theory(DisplayName = "contacts réseau : ΔV des deux voitures et impulsion reçue par A à ±20 % du solveur symétrique")]
    [MemberData(nameof(Cases))]
    public void DansLaPorte(ContactCase contactCase)
    {
        ContactReseauScenarios.Result r = Runs[contactCase].Value;
        Within(.20f, r.Symmetric.DeltaVA, r.Network.DeltaVA, "ΔV A");
        Within(.20f, r.Symmetric.DeltaVB, r.Network.DeltaVB, "ΔV B");
        Within(.20f, r.Symmetric.ImpulseA, r.Network.ImpulseA, "impulsion A");
    }

    [Theory(DisplayName = "contacts réseau : somme des impulsions de la paire nulle à 1e-6 N·s, ce que B applique est ce que A a envoyé")]
    [MemberData(nameof(Cases))]
    public void Conservation(ContactCase contactCase)
    {
        ContactReseauScenarios.Result r = Runs[contactCase].Value;
        Assert.True(r.Sent > 0, "aucun contact posté");
        Assert.True(r.SentImbalanceNs <= 1e-6, $"reçu par A + envoyé à B : {r.SentImbalanceNs} N·s");
        Assert.True(r.AppliedImbalanceNs <= 1e-6, $"envoyé par A − appliqué par B : {r.AppliedImbalanceNs} N·s");
        Assert.Equal(r.Sent, r.Applied);
    }

    [Theory(DisplayName = "contacts réseau : au plus un définitif par paire et par pas de contact, des deux côtés, sans impulsion en vol perdue")]
    [MemberData(nameof(Cases))]
    public void SansDoubleApplication(ContactCase contactCase)
    {
        ContactReseauScenarios.Result r = Runs[contactCase].Value;
        Assert.InRange(r.MaxSentPerStep, 0, 1);
        Assert.InRange(r.MaxAppliedPerStep, 0, 1);
        Assert.Equal(0, r.InFlightOverflow);
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        // Un accusé couvre une rafale de définitifs (le plus grand numéro) : il y en a au moins un et jamais plus que de définitifs.
        Assert.InRange(r.Acknowledgements, 1, r.Applied);
    }
}
