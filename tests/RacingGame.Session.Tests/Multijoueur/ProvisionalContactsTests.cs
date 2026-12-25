using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Rollback;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Plan 138, prompt 08 (contrat-contacts.md, section 2) : remplacement des contacts provisoires de la cible par le définitif du résolveur.</summary>
public sealed class ProvisionalContactsTests
{
    private const int Window = 50;

    private static Vector3 V(float x, float y = 0f, float z = 0f) => new(x, y, z);

    [Fact(DisplayName = "provisoires : un provisoire à moins de W pas du définitif sort de l'anneau, retiré avec le signe opposé à son pas")]
    public void ReplacedWithinWindowWithOppositeSign()
    {
        ProvisionalContacts ring = new();
        ring.Add(0, 1000, V(3f, .2f), V(0f, 0f, -1.4f), V(.01f));
        Span<ContactCorrection> removals = stackalloc ContactCorrection[4];
        int taken = ring.Replace(0, 1004, 1004, Window, removals, out int count);
        Assert.Equal(1, taken);
        Assert.Equal(1, count);
        Assert.Equal(1000, removals[0].ContactStep);
        Assert.Equal(V(-3f, -.2f), removals[0].LinearDeltaV);
        Assert.Equal(V(0f, 0f, 1.4f), removals[0].AngularDeltaW);
        Assert.Equal(V(-.01f), removals[0].PositionShift);
        Assert.Equal(0, ring.Count);
        Assert.Equal(1, ring.Replaced);
    }

    [Theory(DisplayName = "provisoires : la fenêtre W borne le remplacement des deux côtés du définitif")]
    [InlineData(1050, 1, true)]
    [InlineData(950, 1, true)]
    [InlineData(1051, 0, false)]
    [InlineData(949, 0, false)]
    public void WindowBoundsTheReplacement(long provisionalStep, int expectedTaken, bool removed)
    {
        ProvisionalContacts ring = new();
        ring.Add(0, provisionalStep, V(1f), default, default);
        Span<ContactCorrection> removals = stackalloc ContactCorrection[4];
        Assert.Equal(expectedTaken, ring.Replace(0, 1000, 1000, Window, removals, out int count));
        Assert.Equal(expectedTaken, count);
        Assert.Equal(removed ? 0 : 1, ring.Count);
    }

    [Fact(DisplayName = "provisoires : ceux d'un autre résolveur restent, la somme des provisoires et du retrait est nulle")]
    public void OtherPairsStayAndTheSumIsZero()
    {
        ProvisionalContacts ring = new();
        ring.Add(0, 1000, V(2f), V(0f, 0f, -1f), V(.02f));
        ring.Add(1, 1001, V(5f), default, default);
        ring.Add(0, 1030, V(.5f, 1f), V(0f, 0f, .4f), default);
        Span<ContactCorrection> removals = stackalloc ContactCorrection[4];
        Assert.Equal(2, ring.Replace(0, 1000, 1000, Window, removals, out int count));
        Vector3 linear = V(2.5f, 1f), angular = V(0f, 0f, -.6f), shift = V(.02f);
        for (int i = 0; i < count; i++)
        {
            linear += removals[i].LinearDeltaV;
            angular += removals[i].AngularDeltaW;
            shift += removals[i].PositionShift;
        }
        Assert.True(linear.Length() < 1e-6f && angular.Length() < 1e-6f && shift.Length() < 1e-6f, $"{linear} {angular} {shift}");
        Assert.Equal(1, ring.Count);
    }

    [Fact(DisplayName = "provisoires : des pas voisins partagent une entrée datée du pas moyen pondéré par ΔV, au plus 32 entrées")]
    public void NeighbouringStepsShareAnEntry()
    {
        ProvisionalContacts ring = new();
        ring.Add(0, 1000, V(3f), default, default);
        ring.Add(0, 1003, V(1f), default, default);
        Assert.Equal(1, ring.Count);
        Assert.Equal(2, ring.Recorded);
        Span<ContactCorrection> removals = stackalloc ContactCorrection[4];
        ring.Replace(0, 1000, 1003, Window, removals, out int count);
        Assert.Equal(1, count);
        Assert.Equal(1001, removals[0].ContactStep);
        Assert.Equal(V(-4f), removals[0].LinearDeltaV);

        for (int i = 0; i < ProvisionalContacts.Capacity + 5; i++) ring.Add(0, 10_000 + 100 * i, V(1f), default, default);
        Assert.Equal(ProvisionalContacts.Capacity, ring.Count);
        Assert.Equal(5, ring.Overflow);
    }

    [Fact(DisplayName = "provisoires : trop d'entrées pour les créneaux de retrait, les dernières sont absorbées sans rien perdre")]
    public void RemovalsAreCappedWithoutLosingImpulse()
    {
        ProvisionalContacts ring = new();
        for (int i = 0; i < 6; i++) ring.Add(0, 1000 + 20 * i, V(1f), default, default);
        Span<ContactCorrection> removals = stackalloc ContactCorrection[3];
        Assert.Equal(6, ring.Replace(0, 1050, 1050, 200, removals, out int count));
        Assert.Equal(3, count);
        Vector3 sum = default;
        for (int i = 0; i < count; i++) sum += removals[i].LinearDeltaV;
        Assert.Equal(V(-6f), sum);
    }

    [Fact(DisplayName = "provisoires : un définitif partiel ne retire que sa part, le reste sort ensuite et le total retiré est exactement ce qui a été appliqué")]
    public void PartialDefinitiveTakesOnlyItsShare()
    {
        ProvisionalContacts ring = new();
        ring.Add(0, 1000, V(4f), V(0f, 0f, -2f), V(.04f));
        Span<ContactCorrection> removals = stackalloc ContactCorrection[4];
        double budget = 1;
        Assert.Equal(0, ring.Consume(0, 1040, 1040, Window, ref budget, removals, out int count));
        Assert.Equal(1, count);
        Assert.Equal(1000, removals[0].ContactStep);
        Assert.Equal(V(-1f), removals[0].LinearDeltaV);
        Assert.Equal(V(0f, 0f, .5f), removals[0].AngularDeltaW);
        Assert.Equal(V(-.01f), removals[0].PositionShift);
        Assert.Equal(0d, budget);
        Assert.Equal(1, ring.Count);

        Assert.Equal(1, ring.Replace(0, 1040, 1040, Window, removals, out count));
        Assert.Equal(1, count);
        Assert.Equal(V(-3f), removals[0].LinearDeltaV);
        Assert.Equal(V(0f, 0f, 1.5f), removals[0].AngularDeltaW);
        Assert.Equal(0, ring.Count);
    }

    [Fact(DisplayName = "provisoires : un définitif plus grand que le provisoire l'épuise et rend le solde")]
    public void LargerDefinitiveEmptiesTheProvisional()
    {
        ProvisionalContacts ring = new();
        ring.Add(0, 1000, V(2f), default, default);
        Span<ContactCorrection> removals = stackalloc ContactCorrection[4];
        double budget = 5;
        Assert.Equal(1, ring.Consume(0, 1000, 1000, Window, ref budget, removals, out _));
        Assert.Equal(V(-2f), removals[0].LinearDeltaV);
        Assert.Equal(3d, budget);
        Assert.Equal(0, ring.Count);
    }

    [Fact(DisplayName = "provisoires : un provisoire que personne ne confirme reste appliqué et est compté à la sortie de son horizon")]
    public void UnconfirmedLeavesAfterItsHorizon()
    {
        ProvisionalContacts ring = new();
        ring.Add(0, 1000, V(1f), default, default);
        ring.Expire(1000 + 300, 300);
        Assert.Equal(1, ring.Count);
        Assert.Equal(0, ring.Unconfirmed);
        ring.Expire(1000 + 301, 300);
        Assert.Equal(0, ring.Count);
        Assert.Equal(1, ring.Unconfirmed);
        Assert.Equal(0, ring.Replaced);
    }
}
