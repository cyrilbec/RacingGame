using System.Numerics;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Contrat-participants.md, section 5 : contrôles de vraisemblance, fenêtres d'excuse, sanctions, portes par tiers de tour.</summary>
public sealed class PlausibilityTests
{
    private const int Hz = 1000, Id = 3;

    // An honest car at 50 m/s along X, one state per millisecond, then the state under test.
    private static (Plausibility P, long Step) Cruising()
    {
        Plausibility p = new(Hz);
        long step = 0;
        for (; step < 10; step++)
            Assert.Equal(PlausibilitySanction.None, p.Check(Id, step, new Vector3(50f * step / Hz, 0, 0), new Vector3(50f, 0, 0), step, out _));
        return (p, step);
    }

    [Theory(DisplayName = "vraisemblance : vitesse juste sous 120 m/s admise, juste au-dessus refusée")]
    [InlineData(119.9f, false)]
    [InlineData(120.1f, true)]
    public void Speed(float mps, bool violates)
    {
        Plausibility p = new(Hz);
        p.Check(Id, 0, default, new Vector3(mps, 0, 0), 0, out PlausibilityViolation v);
        Assert.Equal(violates, (v & PlausibilityViolation.Speed) != 0);
        Assert.Equal(violates ? 1 : 0, p.Violations(Id, PlausibilityViolation.Speed));
    }

    [Theory(DisplayName = "vraisemblance : gain de vitesse juste sous 30 m/s² admis, juste au-dessus refusé")]
    [InlineData(29.9f, false)]
    [InlineData(30.1f, true)]
    public void Gain(float mps2, bool violates)
    {
        (Plausibility p, long step) = Cruising();
        const float dt = 10f / Hz;
        Vector3 v = new(50f + mps2 * dt, 0, 0);
        Vector3 position = new(50f * (step - 1) / Hz + 50f * dt, 0, 0);
        p.Check(Id, step + 9, position, v, step + 9, out PlausibilityViolation kind);
        Assert.Equal(violates, (kind & PlausibilityViolation.Gain) != 0);
    }

    [Fact(DisplayName = "vraisemblance : la décélération n'est pas contrôlée")]
    public void BrakingIsFree()
    {
        (Plausibility p, long step) = Cruising();
        p.Check(Id, step, new Vector3(50f * step / Hz, 0, 0), new Vector3(0, 0, 0), step, out PlausibilityViolation kind);
        Assert.Equal(PlausibilityViolation.None, kind);
    }

    [Theory(DisplayName = "vraisemblance : téléportation juste sous 2 m + 30·Δt² admise, juste au-dessus refusée")]
    [InlineData(1.99f, false)]
    [InlineData(2.05f, true)]
    public void Teleport(float meters, bool violates)
    {
        (Plausibility p, long step) = Cruising();
        float expected = 50f * step / Hz;
        p.Check(Id, step, new Vector3(expected + meters, 0, 0), new Vector3(50f, 0, 0), step, out PlausibilityViolation kind);
        Assert.Equal(violates, (kind & PlausibilityViolation.Teleport) != 0);
    }

    [Fact(DisplayName = "vraisemblance : contrôle ignoré si Δt dépasse 0,5 s ou n'est pas positif")]
    public void DeltaBounds()
    {
        (Plausibility p, long step) = Cruising();
        p.Check(Id, step + (long)(0.5 * Hz) + 1, new Vector3(5000, 0, 0), new Vector3(50f, 0, 0), step + 600, out PlausibilityViolation late);
        Assert.Equal(PlausibilityViolation.None, late);
        (p, step) = Cruising();
        p.Check(Id, step - 1, new Vector3(5000, 0, 0), new Vector3(50f, 0, 0), step, out PlausibilityViolation old);
        Assert.Equal(PlausibilityViolation.None, old);
    }

    [Fact(DisplayName = "vraisemblance : 1 s sans contrôle après une connexion, 0,5 s après un contact")]
    public void ExcuseWindows()
    {
        (Plausibility p, long step) = Cruising();
        p.Restart(Id, step);
        p.Check(Id, step, new Vector3(0, 0, 0), new Vector3(50f, 0, 0), step + 999, out PlausibilityViolation joined);
        Assert.Equal(PlausibilityViolation.None, joined);
        p.Check(Id, step + 1, new Vector3(0.05f, 0, 0), new Vector3(50f, 0, 0), step + 1000, out PlausibilityViolation after);
        Assert.Equal(PlausibilityViolation.None, after);

        (p, step) = Cruising();
        p.Excuse(Id, p.ContactExcuseEnd(step));
        p.Check(Id, step, new Vector3(100, 0, 0), new Vector3(50f, 0, 0), step + 499, out PlausibilityViolation inside);
        Assert.Equal(PlausibilityViolation.None, inside);
        p.Check(Id, step + 1, new Vector3(200, 0, 0), new Vector3(50f, 0, 0), step + 500, out PlausibilityViolation outside);
        Assert.Equal(PlausibilityViolation.Teleport, outside & PlausibilityViolation.Teleport);
    }

    [Fact(DisplayName = "vraisemblance : trois violations en 10 s avertissent, dix excluent")]
    public void Sanctions()
    {
        Plausibility p = new(Hz);
        long step = 0;
        PlausibilitySanction Cheat() => p.Check(Id, step += 10, new Vector3(step * .05f + 1000f * step, 0, 0), new Vector3(50f, 0, 0), step, out _);
        p.Check(Id, 0, default, new Vector3(50f, 0, 0), 0, out _);
        Assert.Equal(PlausibilitySanction.None, Cheat());
        Assert.Equal(PlausibilitySanction.None, Cheat());
        Assert.Equal(PlausibilitySanction.Warning, Cheat());
        Assert.Equal(1, p.Warnings(Id));
        Assert.True(p.FirstWarningStep(Id) > 0);
        for (int i = 4; i < 10; i++) Assert.NotEqual(PlausibilitySanction.Exclusion, Cheat());
        Assert.Equal(PlausibilitySanction.Exclusion, Cheat());
        Assert.Equal(10, p.Violations(Id));
        Assert.True(p.ExcludedStep(Id) > 0);
    }

    [Fact(DisplayName = "vraisemblance : trois violations espacées de plus de 10 s n'avertissent pas")]
    public void SparseViolations()
    {
        Plausibility p = new(Hz);
        p.Check(Id, 0, default, new Vector3(50f, 0, 0), 0, out _);
        long step = 0;
        for (int i = 0; i < 3; i++)
        {
            step += 6000;
            // The honest state between two cheats re-anchors the previous pose.
            p.Check(Id, step - 1, new Vector3(i * 10000f, 0, 0), new Vector3(50f, 0, 0), step - 1, out _);
            Assert.Equal(PlausibilitySanction.None, p.Check(Id, step, new Vector3(i * 10000f + 3000f, 0, 0), new Vector3(50f, 0, 0), step, out _));
        }
        Assert.Equal(0, p.Warnings(Id));
    }

    private static long Racing(RaceRig rig)
    {
        long start = rig.Director.StartStep;
        for (long s = 1; s <= start; s++) rig.Step(s, (0, 1), (1, 1));
        return start;
    }

    [Fact(DisplayName = "vraisemblance : un tour vérifié compte s'il a été observé dans les trois tiers")]
    public void LapCountsWithThirds()
    {
        RaceRig rig = new(3, Hz);
        rig.Director.Verify(0);
        long s = Racing(rig);
        foreach (double fraction in new[] { .1, .4, .8, 1.01 }) rig.Step(++s, (0, fraction * rig.Length), (1, fraction * rig.Length));
        Assert.Equal(1, rig.Director.LapsOf(0));
        Assert.Equal(1, rig.Director.LapsOf(1));
    }

    [Fact(DisplayName = "vraisemblance : un tour vérifié dont un tiers manque, ou avec téléportation, ne compte pas")]
    public void LapCancelled()
    {
        RaceRig rig = new(3, Hz);
        rig.Director.Verify(0);
        long s = Racing(rig);
        foreach (double fraction in new[] { .1, .3, .7, 1.01 }) rig.Step(++s, (0, fraction * rig.Length), (1, fraction * rig.Length));
        Assert.Equal(0, rig.Director.LapsOf(0));
        Assert.Equal(1, rig.Director.LapsOf(1));

        rig = new RaceRig(3, Hz);
        rig.Director.Verify(0);
        s = Racing(rig);
        foreach (double fraction in new[] { .1, .4, .8 }) rig.Step(++s, (0, fraction * rig.Length), (1, fraction * rig.Length));
        rig.Director.VoidLap(0);
        rig.Step(++s, (0, 1.01 * rig.Length), (1, 1.01 * rig.Length));
        Assert.Equal(0, rig.Director.LapsOf(0));
        foreach (double fraction in new[] { 1.1, 1.4, 1.8, 2.01 }) rig.Step(++s, (0, fraction * rig.Length), (1, fraction * rig.Length));
        Assert.Equal(1, rig.Director.LapsOf(0));
    }

    [Theory(DisplayName = "vraisemblance : l'EmitStep reçu est borné à [pas - 2 Hz ; pas + latence + Hz / 10]")]
    [InlineData(10_000L, 8_000L, true)]
    [InlineData(10_000L, 7_999L, false)]
    [InlineData(10_000L, 10_150L, true)]
    [InlineData(10_000L, 10_151L, false)]
    public void EmitStepBounds(long now, long emit, bool inside)
    {
        Plausibility p = new(Hz);
        Assert.Equal(inside, p.EmitStepInBounds(emit, now, 50));
    }

    [Fact(DisplayName = "vraisemblance : un EmitStep hors bornes compte une violation, un EmitStep non postérieur est ignoré sans violation")]
    public void EmitStepViolationAndStale()
    {
        (Plausibility p, long step) = Cruising();
        Assert.Equal(PlausibilitySanction.None, p.Reject(Id, PlausibilityViolation.EmitStep, step));
        Assert.Equal(1, p.Violations(Id));
        Assert.Equal(1, p.Violations(Id, PlausibilityViolation.EmitStep));
        Assert.True(p.IsStale(Id, step - 1));
        Assert.True(p.IsStale(Id, step - 1 + 1 - 1));
        Assert.False(p.IsStale(Id, step + 1));
        Assert.Equal(1, p.Violations(Id));
    }

    [Fact(DisplayName = "vraisemblance : l'excuse de contact n'existe qu'après un contact relayé")]
    public void ContactExcuseNeedsRelayedContact()
    {
        (Plausibility p, long step) = Cruising();
        Assert.False(p.HasRelayedContact(Id, step));
        p.Check(Id, step + 1, new Vector3(500, 0, 0), new Vector3(50f, 0, 0), step + 1, out PlausibilityViolation without);
        Assert.NotEqual(PlausibilityViolation.None, without & PlausibilityViolation.Teleport);

        (p, step) = Cruising();
        p.ContactRelayed(Id, step);
        Assert.True(p.HasRelayedContact(Id, step + 499));
        Assert.False(p.HasRelayedContact(Id, step + 501));
        p.Check(Id, step + 1, new Vector3(500, 0, 0), new Vector3(50f, 0, 0), step + 1, out PlausibilityViolation with);
        Assert.Equal(PlausibilityViolation.None, with);
    }

    [Fact(DisplayName = "vraisemblance : une impulsion hors bornes compte une violation d'impulsion")]
    public void ImpulseViolationCounted()
    {
        Plausibility p = new(Hz);
        p.Reject(Id, PlausibilityViolation.Impulse, 0);
        Assert.Equal(1, p.Violations(Id, PlausibilityViolation.Impulse));
    }
}
