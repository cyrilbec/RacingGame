using System.Numerics;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Chantier « vibreurs » : hauteur de sol par bande (<c>contactPatch.groundHeightPerRib</c>), loi de charge, brosse par bande, sol plan identique.</summary>
public sealed class VibreursParBandeTests
{
    private const float Rate = 275000f, Load = 4200f, Width = .325f, Dt = .001f;
    private const int Bands = 5;

    private static PhysicsModelContactPatchSpecs? Parse(string json) =>
        PhysicsModelContactPatchParser.ParsePatch(JsonDocument.Parse(json).RootElement, "physicsModel.front");

    [Fact(DisplayName = "manifeste : groundHeightPerRib est faux par défaut, lu s'il est vrai, refusé sous trois bandes ou hors booléen")]
    public void Parser_GroundHeightPerRib()
    {
        Assert.False(Parse("{\"contactPatch\":{\"ribs\":5}}")!.GroundHeightPerRib);
        Assert.True(Parse("{\"contactPatch\":{\"ribs\":5,\"groundHeightPerRib\":true}}")!.GroundHeightPerRib);
        Assert.False(Parse("{\"contactPatch\":{\"ribs\":1,\"groundHeightPerRib\":false}}")!.GroundHeightPerRib);
        Assert.Throws<InvalidDataException>(() => Parse("{\"contactPatch\":{\"ribs\":1,\"groundHeightPerRib\":true}}"));
        Assert.Throws<InvalidDataException>(() => Parse("{\"contactPatch\":{\"ribs\":5,\"groundHeightPerRib\":1}}"));
    }

    [Theory(DisplayName = "manifeste : hauteur de sol par bande sur les deux essieux des trois GT3, absente de l'IndyCar")]
    [InlineData("2024_porsche_992_gt3_r", true)]
    [InlineData("mercedes_amg_gt3", true)]
    [InlineData("porsche_992_gt3_cup", true)]
    [InlineData("indycar_2026_road", false)]
    public void Shipped_ManifestsCarryTheKeyOnTheGt3Only(string id, bool expected)
    {
        PhysicsModelSpecs model = TestVehicles.Specs(id).PhysicsModel!;
        Assert.Equal(expected, model.Front.ContactPatch?.GroundHeightPerRib ?? false);
        Assert.Equal(expected, model.Rear.ContactPatch?.GroundHeightPerRib ?? false);
    }

    /// <summary>Hauteur du sol (m) à l'abscisse latérale <paramref name="y"/> (+ à gauche) : un vibreur de hauteur <paramref name="height"/> mord le bord gauche
    /// sur <paramref name="bite"/> ; son bord est un chanfrein de <paramref name="ramp"/> de large (0 : marche verticale).</summary>
    private static float Ground(float y, float bite, float height, float ramp)
    {
        float edge = .5f * Width - bite;
        return ramp > 0f ? height * Math.Clamp((y - edge) / ramp, 0f, 1f) : y > edge ? height : 0f;
    }

    /// <summary>Hauteur des bandes d'un pneu sur un vibreur du bord gauche (<paramref name="mirror"/> : du bord droit).</summary>
    private static void Heights(float bite, float height, float ramp, bool mirror, Span<float> heights, Span<bool> valid)
    {
        Span<float> points = stackalloc float[2 * Bands + 1];
        Span<bool> ok = stackalloc bool[2 * Bands + 1];
        for (int j = 0; j < points.Length; j++)
        {
            float y = .5f * Width - j * .5f * (Width / Bands);
            points[j] = Ground(mirror ? -y : y, bite, height, ramp);
            ok[j] = true;
        }
        RibGroundLaw.BandHeights(points, ok, Bands, heights, valid);
    }

    private static (float Force, float Shift, float Moment, float Touching) Press(float bite, float height, float ramp, bool mirror = false)
    {
        Span<float> heights = stackalloc float[Bands], shares = stackalloc float[Bands];
        Span<bool> valid = stackalloc bool[Bands];
        Heights(bite, height, ramp, mirror, heights, valid);
        float deflection = RibGroundLaw.Distribute(Load / Rate, heights, valid, Bands, Width / Bands, 1f, shares, out float shift, out float touching);
        float force = Rate * deflection;
        return (force, shift, shift * force, touching);
    }

    [Fact(DisplayName = "vibreurs : sol plan, la loi rend l'écrasement du centre au bit près, parts égales et décalage nul")]
    public void Law_FlatGround_IsIdentical()
    {
        Span<float> heights = stackalloc float[Bands], shares = stackalloc float[Bands];
        Span<bool> valid = [true, true, true, true, true];
        foreach (float raw in new[] { .0153f, .0071f, .0001f })
        {
            float deflection = RibGroundLaw.Distribute(raw, heights, valid, Bands, Width / Bands, 1f, shares, out float shift, out float touching);
            Assert.Equal(raw, deflection);
            Assert.Equal(0f, shift);
            Assert.Equal(1f, touching);
            foreach (float share in shares) Assert.Equal(1f / Bands, share);
        }
        Assert.Equal(0f, RibGroundLaw.Distribute(-.002f, heights, valid, Bands, Width / Bands, 1f, shares, out _, out _));
    }

    [Fact(DisplayName = "vibreurs : la charge croît sans reculer avec la largeur mordue, sans saut supérieur au quart d'une bande par pas de 5 mm")]
    public void Law_Load_GrowsContinuouslyWithTheBite()
    {
        const float height = .03f;
        float previous = Press(0f, height, .02f).Force;
        float bandStep = Rate / Bands * height;
        for (float bite = .005f; bite <= Width + 1e-4f; bite += .005f)
        {
            float force = Press(bite, height, .02f).Force;
            Assert.True(force >= previous - 1e-2f, $"la charge recule à {bite * 100f:F1} cm : {force:F1} N pour {previous:F1} N");
            Assert.True(force - previous <= .25f * bandStep, $"saut de {force - previous:F0} N à {bite * 100f:F1} cm");
            previous = force;
        }
        Assert.True(previous > Press(0f, height, .02f).Force + .5f * bandStep, "tout le pneu sur le vibreur doit charger nettement plus");
    }

    [Fact(DisplayName = "vibreurs : mordre 5 cm ou 20 cm donne des efforts et des moments différents, du signe de la mordue, en miroir à droite")]
    public void Law_FiveAndTwentyCentimetres_DifferAndMirror()
    {
        const float height = .03f;
        (float force5, float shift5, float moment5, _) = Press(.05f, height, .02f);
        (float force20, float shift20, float moment20, float touching20) = Press(.20f, height, .02f);
        float flat = Load;
        Assert.True(force5 > flat && force20 > force5, $"forces {flat:F0} < {force5:F0} < {force20:F0} N attendues");
        Assert.True(shift5 > 0f && shift20 > 0f, "le centre de poussée passe du côté du vibreur (gauche : +)");
        Assert.True(moment5 > 0f && moment20 > moment5, $"moments {moment5:F1} puis {moment20:F1} N·m attendus croissants");
        Assert.True(MathF.Abs(shift20 - shift5) > .1f * shift5, "les deux décalages doivent différer");
        Assert.True(touching20 > 0f && touching20 <= 1f);

        (float forceRight5, float shiftRight5, float momentRight5, _) = Press(.05f, height, .02f, mirror: true);
        (float forceRight20, float shiftRight20, _, _) = Press(.20f, height, .02f, mirror: true);
        Assert.True(MathF.Abs(force5 - forceRight5) < .5f && MathF.Abs(force20 - forceRight20) < .5f, "efforts miroirs");
        Assert.True(MathF.Abs(shift5 + shiftRight5) < 1e-5f && MathF.Abs(shift20 + shiftRight20) < 1e-5f, "décalages opposés");
        Assert.True(MathF.Abs(moment5 + momentRight5) < .5f, "moments opposés");
    }

    [Fact(DisplayName = "vibreurs : une bande sans sol ne porte rien, les parts restent finies et de somme 1 ; mur et trou sont bornés")]
    public void Law_MissingGround_AndAberrantHeights_AreBounded()
    {
        Span<float> heights = [0f, 0f, 0f, 0f, 0f], shares = stackalloc float[Bands];
        Span<bool> valid = [false, true, true, true, true];
        float deflection = RibGroundLaw.Distribute(.0153f, heights, valid, Bands, Width / Bands, 1f, shares, out float shift, out float touching);
        Assert.Equal(0f, shares[0]);
        Assert.Equal(1f, shares.ToArray().Sum(), 5);
        Assert.True(float.IsFinite(deflection) && deflection > 0f && deflection < .0153f);
        Assert.True(shift < 0f, "sans la bande de gauche, le centre de poussée passe à droite");
        Assert.Equal(.8f, touching, 5);

        Span<float> aberrant = [5f, 0f, 0f, 0f, -5f];
        valid = [true, true, true, true, true];
        deflection = RibGroundLaw.Distribute(.0153f, aberrant, valid, Bands, Width / Bands, 1f, shares, out shift, out touching);
        Assert.True(float.IsFinite(deflection) && deflection <= .0153f + RibGroundLaw.MaxHeightMeters);
        Assert.Equal(0f, shares[4]);
        foreach (float share in shares) Assert.InRange(share, 0f, 1f);

        Span<bool> none = [false, false, false, false, false];
        Assert.Equal(0f, RibGroundLaw.Distribute(.0153f, heights, none, Bands, Width / Bands, 1f, shares, out _, out _));
        Assert.Equal(0f, shares.ToArray().Sum());
        Assert.Equal(0f, RibGroundLaw.Distribute(-.05f, heights, valid, Bands, Width / Bands, 1f, shares, out _, out _));
    }

    private static readonly SurfacePhysicsProfile Profile = new(1.6f, 1.6f, .08f, 0f, 0f, 0f, 0f, 0f)
    {
        LateralSlidingGripFraction = .7f, SlidingVelocityScaleMps = 4f
    };

    /// <summary>Glissement partiel : à 4° cette brosse glisse entièrement et son moment d'auto-alignement est nul, il n'y a alors rien à comparer.</summary>
    private const float PartialSlipDegrees = 1f;

    private static PhysicsModelAxleSpecs Axle() => new()
    {
        BrushStiffnessLongitudinalNPerM2 = 6.3e6f, BrushStiffnessLateralNPerM2 = 9.3e6f,
        CarcassLongitudinalStiffnessNPerM = 480000f, CarcassLateralStiffnessNPerM = 515000f, CarcassTorsionalStiffnessNmPerRad = 600f,
        CamberOptimumRad = .05f, ContactPatch = new PhysicsModelContactPatchSpecs { Ribs = Bands, GroundHeightPerRib = true }
    };

    private static TangentResult Brush(int wheel, float slipDegrees, float[]? shares)
    {
        TireSurfaceContact[] surfaces = [new() { Weight = 1f, Profile = Profile, GripScale = 1f, Paved = true }];
        DiscreteBrushModel model = new(new float[8], new float[4], new float[4 * 2 * DiscreteBrushModel.MaxElements * Bands], new int[4 * Bands],
            DiscreteBrushModel.MaxElements, Bands, true);
        PhysicsModelAxleSpecs axle = Axle();
        float[] rows = new float[Bands];
        Array.Fill(rows, 1f);
        float speed = 40f, lateral = speed * MathF.Tan(slipDegrees * MathF.PI / 180f);
        TangentResult last = default;
        for (int i = 0; i < 300; i++)
        {
            TireTangentInput input = new(surfaces, Load, speed, lateral, speed, 0f, 0f, 1f, 0f, 0f, Dt, .3475f, Rate, false, 0f, Width, 0f,
                default, TireModelSettings.Generic with { OptimalMinC = 65f, OptimalMaxC = 100f },
                shares ?? default, shares is null ? default : rows);
            last = model.Step(wheel, in input, axle);
        }
        return last;
    }

    [Fact(DisplayName = "vibreurs : des parts égales entre bandes redonnent la brosse sans hauteur de sol (à l'arrondi près)")]
    public void Brush_UniformShares_MatchThePlainBands()
    {
        TangentResult plain = Brush(0, PartialSlipDegrees, null), uniform = Brush(0, PartialSlipDegrees, [.2f, .2f, .2f, .2f, .2f]);
        Assert.True(MathF.Abs(uniform.ForceY / plain.ForceY - 1f) < .005f, $"Fy {uniform.ForceY:F1} pour {plain.ForceY:F1} N");
        Assert.True(MathF.Abs(uniform.AligningMoment / plain.AligningMoment - 1f) < .01f, $"Mz {uniform.AligningMoment:F2} pour {plain.AligningMoment:F2} N·m");
    }

    [Fact(DisplayName = "vibreurs : la brosse chargée d'un seul côté change le moment, et reste le miroir de l'autre côté")]
    public void Brush_OneSidedLoad_ChangesTheMomentAndMirrors()
    {
        float[] left = [.6f, .4f, 0f, 0f, 0f], right = [0f, 0f, 0f, .4f, .6f];
        TangentResult plain = Brush(0, PartialSlipDegrees, null), onLeft = Brush(0, PartialSlipDegrees, left), mirrored = Brush(1, -PartialSlipDegrees, right);
        Assert.True(MathF.Abs(plain.AligningMoment) > 5f && MathF.Abs(onLeft.AligningMoment) > 5f, $"le pneu doit garder un moment : {plain.AligningMoment:F2} et {onLeft.AligningMoment:F2} N·m");
        Assert.True(float.IsFinite(onLeft.ForceY) && float.IsFinite(onLeft.AligningMoment));
        Assert.True(MathF.Abs(onLeft.AligningMoment - plain.AligningMoment) > .01f * MathF.Abs(plain.AligningMoment), "la charge d'un seul côté doit changer le moment");
        Assert.True(MathF.Abs(mirrored.ForceY / onLeft.ForceY + 1f) < .01f, $"Fy miroir {mirrored.ForceY:F1} pour {onLeft.ForceY:F1} N");
        Assert.True(MathF.Abs(mirrored.AligningMoment / onLeft.AligningMoment + 1f) < .02f, $"Mz miroir {mirrored.AligningMoment:F2} pour {onLeft.AligningMoment:F2} N·m");
    }

    private static VehicleSpecs WithGroundHeight(VehicleSpecs specs, bool on)
    {
        PhysicsModelSpecs model = specs.PhysicsModel!;
        specs.PhysicsModel = model.WithAxles(Retouched(model.Front, on), Retouched(model.Rear, on));
        return specs;
    }

    private static PhysicsModelAxleSpecs Retouched(PhysicsModelAxleSpecs axle, bool on)
    {
        PhysicsModelContactPatchSpecs patch = axle.ContactPatch!;
        PhysicsModelAxleSpecs copy = axle.WithBelt(axle.Belt);
        typeof(PhysicsModelAxleSpecs).GetProperty("ContactPatch", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(copy,
            new PhysicsModelContactPatchSpecs
            {
                Ribs = patch.Ribs, PressureCrownPerDp = patch.PressureCrownPerDp, BandLoadSensitivity = patch.BandLoadSensitivity,
                CamberThrustEmergentShare = patch.CamberThrustEmergentShare, CamberMomentEmergentShare = patch.CamberMomentEmergentShare,
                SpinSlipScale = patch.SpinSlipScale, CamberSpinScale = patch.CamberSpinScale, GroundHeightPerRib = on
            });
        return copy;
    }

    private static byte[] Drive(VehicleSpecs specs, int steps)
    {
        SolverFingerprintScenarios.Maneuver maneuver = SolverFingerprintScenarios.Maneuvers[1];
        (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, maneuver);
        for (int i = 0; i < steps; i++)
        {
            DriverInputs inputs = maneuver.Inputs(i * Dt, specs.SteeringRatio);
            solver.Step(Dt, in inputs);
        }
        byte[] bytes = new byte[solver.StateSizeBytes];
        solver.SaveState(bytes);
        return bytes;
    }

    [Fact(DisplayName = "vibreurs : sur sol plan, la clé ne change rien au bit près sur 1,5 s de manœuvre")]
    public void FlatGround_KeyOnOrOff_IsBitIdentical()
    {
        VehicleSpecs on = WithGroundHeight(TestVehicles.Specs(TestVehicles.ReferenceId), true), off = WithGroundHeight(on, false);
        Assert.True(on.PhysicsModel!.Front.ContactPatch!.GroundHeightPerRib && !off.PhysicsModel!.Front.ContactPatch!.GroundHeightPerRib);
        Assert.True(Drive(on, 1500).AsSpan().SequenceEqual(Drive(off, 1500)));
    }

    /// <summary>Sol plat dont la partie à gauche de <c>edgeY</c> (y &gt; edgeY) porte un vibreur de <c>height</c>.</summary>
    private sealed class KerbEdgeTrack(float edgeY, float height) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            bool kerb = point.Y > edgeY;
            sample = new TrackSurfaceSample
            {
                Normal = Vector3.UnitZ, GripScale = 1f, HeightMeters = kerb ? height : 0f,
                Surface = kerb ? SurfaceType.Curb : SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt
            };
            return true;
        }
    }

    private static WheelTelemetry FrontLeftOnKerb(float bite, int steps)
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        float edge = .5f * specs.FrontTrackMeters + .5f * specs.GetTireModel(true).WidthMeters - bite;
        VehicleSimulator solver = new(new SimulationSetup(specs, new KerbEdgeTrack(edge, .03f)));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        DriverInputs inputs = new();
        for (int i = 0; i < steps; i++) solver.Step(Dt, in inputs);
        return solver.ReadTelemetry().FrontLeft;
    }

    [Fact(DisplayName = "vibreurs : la voiture à l'arrêt, roue avant gauche à 5 cm puis à 20 cm sur un vibreur de 3 cm, reste finie et chargée, et les deux cas diffèrent")]
    public void Solver_KerbBite_IsFiniteAndDifferent()
    {
        WheelTelemetry narrow = FrontLeftOnKerb(.05f, 800), wide = FrontLeftOnKerb(.20f, 800);
        foreach (WheelTelemetry wheel in new[] { narrow, wide })
        {
            Assert.True(float.IsFinite(wheel.NormalLoadNewtons) && wheel.NormalLoadNewtons > 500f);
            Assert.True(float.IsFinite(wheel.SteeringPivotMomentNm) && float.IsFinite(wheel.NormalForcePivotMomentNm));
        }
        Assert.NotEqual(narrow.NormalLoadNewtons, wide.NormalLoadNewtons);
        Assert.NotEqual(narrow.NormalForcePivotMomentNm, wide.NormalForcePivotMomentNm);
    }
}
