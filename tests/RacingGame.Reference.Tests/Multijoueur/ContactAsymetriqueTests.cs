using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;
using static RacingGame.Harness.ContactAsymetriqueScenarios;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 136, mesure 1 (contrat-mesures.md) : contacts asymétriques contre contacts symétriques, Porsche Cup, voies plates.
/// Les valeurs symétriques sont figées par le prompt 01 et servent de référence au prompt 05.
/// </summary>
public sealed class ContactAsymetriqueTests
{
    // Valeurs de la physique du 25/12/2026 (masses réelles, transmission élastique). Un choc arrière parfaitement aligné est une bifurcation (aller droit ou pivoter,
    // ΔV A de 3,3 à 3,8 m/s selon le chemin) : B est décalée de 10 cm, au milieu d'un palier (5 à 19 cm) où 1 000 et 2 000 Hz s'accordent et où ±1 cm ne change rien.
    public const float RearOffsetMeters = .10f;
    // Choc arrière : A à 110 km/h contre B à 80 km/h, 1 000 et 2 000 Hz. ΔV en m/s, impulsion reçue par A en N·s.
    public const float SymRearDvA1000 = 3.81658f, SymRearDvB1000 = 5.60461f, SymRearImpulse1000 = 6431.18f;
    public const float SymRearDvA2000 = 3.82608f, SymRearDvB2000 = 5.60844f, SymRearImpulse2000 = 6424.98f;
    // Choc latéral en courbe (rayon 120 m, 90 km/h).
    public const float SymLateralDvA1000 = 2.85690f, SymLateralDvB1000 = .51715f, SymLateralImpulse1000 = 4158.81f;
    public const float SymLateralDvA2000 = 2.85353f, SymLateralDvB2000 = .51710f, SymLateralImpulse2000 = 4151.98f;

    private static VehicleSpecs Specs() => TestVehicles.Specs(TestVehicles.ReferenceId);

    public static TheoryData<ContactCase, int, float, float, float> References => new()
    {
        { ContactCase.RearEnd, 1000, SymRearDvA1000, SymRearDvB1000, SymRearImpulse1000 },
        { ContactCase.RearEnd, 2000, SymRearDvA2000, SymRearDvB2000, SymRearImpulse2000 },
        { ContactCase.LateralInCorner, 1000, SymLateralDvA1000, SymLateralDvB1000, SymLateralImpulse1000 },
        { ContactCase.LateralInCorner, 2000, SymLateralDvA2000, SymLateralDvB2000, SymLateralImpulse2000 },
    };

    public static TheoryData<ContactCase, int> Combinations => new()
    {
        { ContactCase.RearEnd, 1000 }, { ContactCase.RearEnd, 2000 },
        { ContactCase.LateralInCorner, 1000 }, { ContactCase.LateralInCorner, 2000 },
    };

    private static void Within(float tolerance, float expected, float actual, string label) =>
        Assert.True(MathF.Abs(actual - expected) <= tolerance * MathF.Abs(expected), $"{label} : attendu {expected} ±{tolerance:P1}, obtenu {actual} ({(actual - expected) / expected:P1})");

    [Theory(DisplayName = "contacts symétriques : ΔV des deux voitures et impulsion reçue par A figés (±0,5 %)")]
    [MemberData(nameof(References))]
    public void Symetrique_ValeursFigees(ContactCase contactCase, int hz, float dvA, float dvB, float impulse)
    {
        Indicators sym = Compare(Specs(), contactCase, hz, rearOffsetMeters: RearOffsetMeters).Symmetric;
        Within(.005f, dvA, sym.DeltaVA, "ΔV A");
        Within(.005f, dvB, sym.DeltaVB, "ΔV B");
        Within(.005f, impulse, sym.ImpulseA, "impulsion A");
    }

    // Une référence prise sur une bifurcation diffère d'une fréquence à l'autre : elle est refusée ici avant d'être figée.
    [Theory(DisplayName = "contacts symétriques : ΔV des deux voitures et impulsion de A à 1 000 et 2 000 Hz à moins de 2 %")]
    [InlineData(ContactCase.RearEnd)]
    [InlineData(ContactCase.LateralInCorner)]
    public void Symetrique_FrequencesDaccord(ContactCase contactCase)
    {
        Indicators slow = Compare(Specs(), contactCase, 1000, rearOffsetMeters: RearOffsetMeters).Symmetric;
        Indicators fast = Compare(Specs(), contactCase, 2000, rearOffsetMeters: RearOffsetMeters).Symmetric;
        Within(.02f, slow.DeltaVA, fast.DeltaVA, "ΔV A");
        Within(.02f, slow.DeltaVB, fast.DeltaVB, "ΔV B");
        Within(.02f, slow.ImpulseA, fast.ImpulseA, "impulsion A");
    }

    // Impulsions en vol acquittées (contrat-contacts.md) : le fantôme ne résout pas deux fois le même choc.
    [Theory(DisplayName = "contacts asymétriques : ΔV de A, ΔV de B et impulsion totale à ±10 % du symétrique, interpénétration au plus + 0,01 m")]
    [MemberData(nameof(Combinations))]
    public void Asymetrique_DansLaPorte(ContactCase contactCase, int hz)
    {
        Outcome outcome = Compare(Specs(), contactCase, hz, rearOffsetMeters: RearOffsetMeters);
        Within(.10f, outcome.Symmetric.DeltaVA, outcome.Asymmetric.DeltaVA, "ΔV A");
        Within(.10f, outcome.Symmetric.DeltaVB, outcome.Asymmetric.DeltaVB, "ΔV B");
        Within(.10f, outcome.Symmetric.ImpulseA, outcome.Asymmetric.ImpulseA, "impulsion A");
        Assert.True(outcome.Asymmetric.Penetration <= outcome.Symmetric.Penetration + .01f,
            $"interpénétration {outcome.Asymmetric.Penetration} m contre {outcome.Symmetric.Penetration} m");
    }
}
