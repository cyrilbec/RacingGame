using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Ligne, profil et recherche de ligne sur un anneau de synthèse (droites de 300 m, demi-cercles de 90 m).</summary>
public sealed class LimitCourseTests
{
    private static readonly DrivableCorridor Corridor = new(SyntheticStage.Oval(), new CorridorOptions { EdgeMarginMeters = 1f });
    private static readonly LimitEnvelope Envelope = LimitFixtures.Envelope();

    [Fact(DisplayName = "Ligne : la spline passe par les nœuds, courbure exacte au milieu du virage et nulle au milieu de la droite")]
    public void Path_fits_the_line()
    {
        RacingLine line = RacingLine.Constant(Corridor, 0f);
        LimitPath path = new(line);
        Assert.InRange(path.StepMeters, 1.9f, 2.1f);
        Assert.Equal(Corridor.LengthMeters, path.LengthMeters, 1f);
        for (int i = 0; i < Corridor.Count; i++) Assert.InRange(path.NodeOffsets[i], -.05f, .05f);
        for (int i = 0; i < path.Count; i++) Assert.Equal(1f, path.Tangents[i].Length(), 3);
        // La spline lisse le passage de la droite à l'arc : la courbure y dépasse un peu celle du cercle, qu'elle tient partout ailleurs.
        Assert.InRange(path.Curvature.Max(), 1 / 90f, 1 / 78f);
        Assert.True(path.Curvature.Count(k => k > 1 / 92f && k < 1 / 88f) * path.StepMeters > .8f * MathF.Tau * 90f);
        Assert.InRange(path.Curvature.Min(MathF.Abs), 0f, 1e-4f);
    }

    [Fact(DisplayName = "Profil : virage à la limite, freinage et accélération dans l'enveloppe, plus rapide avec une échelle plus haute")]
    public void Profile_respects_the_envelope()
    {
        LimitPath path = new(RacingLine.Constant(Corridor, 0f));
        LimitUse use = new(.9f, .8f, 1f);
        float[] v = LimitProfile.Compute(path, Envelope, use);
        Assert.InRange(v.Min(), MathF.Sqrt(.9f * LimitFixtures.Lateral * 78f), MathF.Sqrt(.9f * LimitFixtures.Lateral * 91f));
        for (int i = 0; i < v.Length; i++)
        {
            float next = v[(i + 1) % v.Length], a = (next * next - v[i] * v[i]) / (2f * path.StepMeters);
            Assert.InRange(a, -.8f * LimitFixtures.Brake - .1f, LimitFixtures.Drive + .1f);
        }
        float[] faster = new float[path.Count], late = new float[path.Count];
        Array.Fill(faster, 1.05f);
        Array.Fill(late, 1.2f);
        float lap = LimitProfile.LapSeconds(v, path.StepMeters);
        Assert.True(LimitProfile.LapSeconds(LimitProfile.Compute(path, Envelope, use, faster), path.StepMeters) < lap);
        Assert.True(LimitProfile.LapSeconds(LimitProfile.Compute(path, Envelope, use, default, late), path.StepMeters) < lap);
    }

    [Fact(DisplayName = "Profil : une bosse coûte plus de vitesse en virage qu'un creux de même rayon n'en rend")]
    public void Crests_cost_more_than_dips_give()
    {
        float Corner(float vertical)
        {
            LimitProfile.Course course = new([1 / 90f], [2f], [0f], [0f], [vertical]);
            return LimitProfile.CornerSpeed(in course, 0, Envelope, 1f);
        }
        float flat = Corner(0f), dip = Corner(1 / 400f), crest = Corner(-1 / 400f);
        Assert.True(dip > flat && crest < flat);
        Assert.True(flat - crest > 1.2f * (dip - flat), $"bosse {crest}, plat {flat}, creux {dip}");
    }

    [Fact(DisplayName = "Recherche de ligne : plus rapide que l'axe, dans le couloir, déterministe")]
    public void Optimizer_gains_time_inside_the_corridor()
    {
        RacingLine axis = RacingLine.Constant(Corridor, 0f);
        LimitLineOptions options = new() { InsetMeters = .2f, Sweeps = 1 };
        (RacingLine line, float seconds) = LimitLineOptimizer.Optimize(axis, Envelope, options);
        LimitPath start = new(axis);
        Assert.True(seconds < LimitProfile.LapSeconds(LimitProfile.Compute(start, Envelope, LimitUse.Full), start.StepMeters) - .3f);
        for (int i = 0; i < Corridor.Count; i++) Assert.InRange(line.Offsets[i], Corridor.LowerOffset(i), Corridor.UpperOffset(i));
        Assert.Equal(line.Offsets, LimitLineOptimizer.Optimize(axis, Envelope, options).Line.Offsets);
    }

    [Fact(DisplayName = "Couloir : une marche du relief ne borne le couloir que si on le demande")]
    public void Corridor_step_is_optional()
    {
        DrivableCorridor bounded = new(SyntheticStage.Oval(), new CorridorOptions { EdgeMarginMeters = 1f, MaxStepMeters = .06f });
        for (int i = 0; i < Corridor.Count; i++) Assert.Equal((Corridor.LowerOffset(i), Corridor.UpperOffset(i)), (bounded.LowerOffset(i), bounded.UpperOffset(i)));
    }

    [Fact(DisplayName = "Rapports : montée près du régime maximal, descente sans aller-retour")]
    public void Gears_do_not_hunt()
    {
        VehicleSpecs specs = TestVehicles.Specs("porsche_992_gt3_cup");
        GearSelector gears = GearSelector.First;
        int changes = 0, last = 1, top = 1;
        for (float v = 5f; v < 75f; v += .02f) { int g = gears.Update(.005f, v, 0f, specs.WheelRadiusMeters, in specs); if (g != last) changes++; Assert.True(g >= last); last = g; top = g; }
        Assert.Equal(top - 1, changes);
        Assert.True(top >= 5);
        for (float v = 75f; v > 5f; v -= .05f) { int g = gears.Update(.005f, v, 0f, specs.WheelRadiusMeters, in specs); Assert.True(g <= last); last = g; }
        Assert.Equal(1, last);
    }
}
