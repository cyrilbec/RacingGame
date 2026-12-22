using System.Text.Json;
using RacingGame.Physics.Components;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Chantier « empreinte » : bandes en largeur, adhérence locale, état agrandi et plancher du pneu à plat.</summary>
public sealed class EmpreinteBandesTests
{
    private const float WheelRadius = .3475f, Load = 4200f, Rate = 275000f, Dt = .001f, Speed = 40f;
    private static readonly SurfacePhysicsProfile Profile = new(1.6f, 1.6f, .08f, 0f, 0f, 0f, 0f, 0f)
    {
        LateralSlidingGripFraction = .7f, SlidingVelocityScaleMps = 4f
    };

    private static PhysicsModelAxleSpecs Axle(PhysicsModelContactPatchSpecs? patch = null, PhysicsModelLocalFrictionSpecs? local = null,
        bool empirical = false) => new()
    {
        BrushStiffnessLongitudinalNPerM2 = 6.3e6f, BrushStiffnessLateralNPerM2 = 9.3e6f,
        CarcassLongitudinalStiffnessNPerM = 480000f, CarcassLateralStiffnessNPerM = 515000f, CarcassTorsionalStiffnessNmPerRad = 600f,
        CamberOptimumRad = .05f, CamberThrustPerRad = empirical ? .3f : null, CamberCurvaturePerRad2 = empirical ? 5f : null,
        ContactPatch = patch, LocalFriction = local
    };

    private sealed class Wheel(int ribs, bool bands)
    {
        public readonly TireSurfaceContact[] Surfaces = [new() { Weight = 1f, Profile = Profile, GripScale = 1f, Paved = true }];
        public readonly DiscreteBrushModel Model = new(new float[8], new float[4], new float[4 * 2 * DiscreteBrushModel.MaxElements * ribs], new int[4 * ribs],
            DiscreteBrushModel.MaxElements, ribs, bands);

        public TangentResult Run(PhysicsModelAxleSpecs axle, float slipAngleDeg, float camber, float yawRate = 0f, float[]? lanes = null, int steps = 300)
        {
            TangentResult last = default;
            float lateral = Speed * MathF.Tan(slipAngleDeg * MathF.PI / 180f);
            for (int i = 0; i < steps; i++)
            {
                TireTangentInput input = new(Surfaces, Load, Speed, lateral, Speed, 0f, camber, 1f, 0f, 0f, Dt, WheelRadius, Rate, false, 0f, .3f, yawRate,
                    lanes ?? default, TireModelSettings.Generic with { OptimalMinC = 65f, OptimalMaxC = 100f });
                last = Model.Step(0, in input, axle);
            }
            return last;
        }
    }

    private static PhysicsModelContactPatchSpecs Patch(int ribs, float spin = 1f) => new() { Ribs = ribs, SpinSlipScale = spin, CamberSpinScale = spin };

    [Fact(DisplayName = "pneu à plat : le facteur d'adhérence ne tombe jamais sous le plancher d'estimation, même à pression relative 0")]
    public void FlatTire_GripFactor_HasPhysicalFloor()
    {
        double flat = TirePressureLaw.GripFactor(-1d, .06, -1.0);
        Assert.Equal(TirePressureLaw.FlatGripFloor, flat);
        Assert.True(flat > 0d);
        Assert.Equal(1d, TirePressureLaw.GripFactor(0d, .06, -1.0));
        Assert.Equal(1d + .06 * -.2 - .04, TirePressureLaw.GripFactor(-.2, .06, -1.0), 12);
    }

    [Fact(DisplayName = "manifeste : contactPatch refuse un nombre pair de bandes et une clé inconnue, les défauts sont posés")]
    public void Parser_ContactPatch_ValidatesRibs()
    {
        static PhysicsModelContactPatchSpecs? Parse(string json) =>
            PhysicsModelContactPatchParser.ParsePatch(JsonDocument.Parse(json).RootElement, "physicsModel.front");
        Assert.Null(Parse("{}"));
        PhysicsModelContactPatchSpecs? five = Parse("{\"contactPatch\":{\"ribs\":5}}");
        Assert.Equal(5, five!.Ribs);
        Assert.Equal(.5f, five.PressureCrownPerDp);
        Assert.Throws<InvalidDataException>(() => Parse("{\"contactPatch\":{\"ribs\":4}}"));
        Assert.Throws<InvalidDataException>(() => Parse("{\"contactPatch\":{\"ribs\":9}}"));
        Assert.Throws<InvalidDataException>(() => Parse("{\"contactPatch\":{\"ribs\":5,\"inconnue\":1}}"));
        Assert.Null(PhysicsModelContactPatchParser.ParseFriction(JsonDocument.Parse("{}").RootElement, "physicsModel.front"));
        Assert.Equal(25f, PhysicsModelContactPatchParser.ParseFriction(JsonDocument.Parse("{\"localFriction\":{}}").RootElement, "physicsModel.front")!.MaxShiftKelvin);
    }

    [Fact(DisplayName = "empreinte : une bande sans adhérence locale, et un adversaire, gardent l'ancien calcul")]
    public void SingleBandOrOpponent_KeepsLegacyPath()
    {
        Wheel player = new(5, true), opponent = new(5, false);
        Assert.False(player.Model.UsesBands(Axle()));
        Assert.False(player.Model.UsesBands(Axle(Patch(1))));
        Assert.True(player.Model.UsesBands(Axle(Patch(5))));
        Assert.True(player.Model.UsesBands(Axle(Patch(1), new PhysicsModelLocalFrictionSpecs())));
        Assert.False(opponent.Model.UsesBands(Axle(Patch(5), new PhysicsModelLocalFrictionSpecs())));
        Assert.False(opponent.Model.UsesLocalFriction(Axle(Patch(5), new PhysicsModelLocalFrictionSpecs())));
        TangentResult legacy = new Wheel(1, false).Run(Axle(), 4f, .05f), single = new Wheel(5, true).Run(Axle(Patch(1)), 4f, .05f);
        Assert.Equal(legacy.ForceY, single.ForceY);
        Assert.Equal(legacy.AligningMoment, single.AligningMoment);
    }

    [Theory(DisplayName = "empreinte : au carrossage optimal, sans pivotement, 3 ou 5 bandes restent à 2 % de la ligne unique (Fy, raideur de dérive)")]
    [InlineData(3)]
    [InlineData(5)]
    public void Bands_AtOptimumCamber_AreNeutral(int ribs)
    {
        PhysicsModelContactPatchSpecs patch = new() { Ribs = ribs, SpinSlipScale = 0f, CamberSpinScale = 0f, BandLoadSensitivity = 0f };
        foreach (float angle in new[] { .5f, 3f, 6f, 10f })
        {
            TangentResult single = new Wheel(1, true).Run(Axle(), angle, .05f), bands = new Wheel(ribs, true).Run(Axle(patch), angle, .05f);
            Assert.InRange(MathF.Abs(bands.ForceY) / MathF.Abs(single.ForceY), .98f, 1.02f);
        }
    }

    [Fact(DisplayName = "empreinte : penchée, la bande intérieure porte plus (déflexion plus grande) que la bande extérieure")]
    public void Camber_LoadsTheInnerBand()
    {
        Wheel wheel = new(5, true);
        wheel.Run(Axle(Patch(5, 0f)), 4f, .15f);
        // Roue gauche (0) : l'intérieur est du côté -Y, la dernière bande.
        float inner = BandDeflection(wheel, 4), outer = BandDeflection(wheel, 0);
        Assert.True(inner > outer, $"intérieur {inner}, extérieur {outer}");
    }

    private static float BandDeflection(Wheel wheel, int band)
    {
                float[] state = (float[])typeof(DiscreteBrushModel).GetField("_brushDeflection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(wheel.Model)!;
        float sum = 0f;
        int start = band * 2 * DiscreteBrushModel.MaxElements;
        for (int i = 0; i < 2 * DiscreteBrushModel.MaxElements; i++) sum += MathF.Abs(state[start + i]);
        return sum;
    }

    [Fact(DisplayName = "empreinte : le pivotement du carrossage crée seul un effort latéral vers l'intérieur, nul si le pivotement est coupé")]
    public void CamberSpin_MakesLateralForce_ButNotWhenDisabled()
    {
        TangentResult on = new Wheel(5, true).Run(Axle(Patch(5, 1f)), 0f, .06f);
        TangentResult off = new Wheel(5, true).Run(Axle(Patch(5, 0f)), 0f, .06f);
        Assert.True(MathF.Abs(off.ForceY) < 1f, $"sans pivotement {off.ForceY} N");
        Assert.True(MathF.Abs(on.ForceY) > 5f, $"avec pivotement {on.ForceY} N");
        // Roue gauche, carrossage rentrant : la poussée va vers l'intérieur (-Y), comme le terme empirique.
        Assert.True(on.ForceY < 0f);
    }

    [Fact(DisplayName = "empreinte : le lacet de l'empreinte crée un moment d'auto-alignement sans glissement latéral moyen")]
    public void PatchYaw_MakesAligningMoment()
    {
        PhysicsModelAxleSpecs axle = Axle(Patch(5, 1f));
        TangentResult still = new Wheel(5, true).Run(axle, 0f, 0f, 0f), turning = new Wheel(5, true).Run(axle, 0f, 0f, .8f);
        Assert.True(MathF.Abs(turning.AligningMoment) > MathF.Abs(still.AligningMoment) + .05f);
    }

    [Fact(DisplayName = "adhérence locale : sans échauffement, dans la fenêtre, elle redonne la brosse commune à 0,5 % près")]
    public void LocalFriction_InsideWindow_MatchesCommonDrop()
    {
        PhysicsModelLocalFrictionSpecs local = new() { FlashScale = 0f };
        float[] lanes = [82f, 82f, 82f];
        TangentResult common = new Wheel(1, true).Run(Axle(), 8f, .05f), withLocal = new Wheel(1, true).Run(Axle(Patch(1, 0f), local), 8f, .05f, 0f, lanes);
        Assert.InRange(MathF.Abs(withLocal.ForceY) / MathF.Abs(common.ForceY), .995f, 1.005f);
    }

    [Fact(DisplayName = "adhérence locale : l'échauffement éclair d'une glissade ôte de l'adhérence, une gomme plus chaude en ôte davantage")]
    public void LocalFriction_FlashHeating_LosesGrip()
    {
        float[] lanes = [96f, 96f, 96f];
        PhysicsModelContactPatchSpecs patch = Patch(1);
        float cold = MathF.Abs(new Wheel(1, true).Run(Axle(patch, new PhysicsModelLocalFrictionSpecs { FlashScale = 0f }), 14f, .05f, 0f, lanes).ForceY);
        float flash = MathF.Abs(new Wheel(1, true).Run(Axle(patch, new PhysicsModelLocalFrictionSpecs { FlashScale = 1.5f }), 14f, .05f, 0f, lanes).ForceY);
        Assert.True(flash < cold, $"avec échauffement {flash} N, sans {cold} N");
        float[] hotLanes = [130f, 130f, 130f];
        float hot = MathF.Abs(new Wheel(1, true).Run(Axle(patch, new PhysicsModelLocalFrictionSpecs { FlashScale = 0f }), 14f, .05f, 0f, hotLanes).ForceY);
        Assert.True(hot < cold);
    }

    [Fact(DisplayName = "adhérence locale : la puissance de glissement se répartit sur les trois bandes thermiques (somme 1) seulement en bandes")]
    public void LaneShares_SumToOne_OnlyWithBands()
    {
        TangentResult banded = new Wheel(5, true).Run(Axle(Patch(5)), 10f, .06f);
        Assert.InRange(banded.LaneShare0 + banded.LaneShare1 + banded.LaneShare2, .999f, 1.001f);
        TangentResult legacy = new Wheel(1, true).Run(Axle(), 10f, .06f);
        Assert.Equal(0f, legacy.LaneShare0 + legacy.LaneShare1 + legacy.LaneShare2);
    }

    [Fact(DisplayName = "état : l'état de brosse grandit avec les bandes, taille déclarée = octets écrits, Reset remet à zéro")]
    public void State_GrowsWithBands_AndRoundTrips()
    {
        PhysicsModelState one = new(20), five = new(20, 5, true);
        Assert.Equal(one.BrushDeflectionMeters.Length * 5, five.BrushDeflectionMeters.Length);
        Assert.Equal(one.BrushSlidingMask.Length * 5, five.BrushSlidingMask.Length);
        Assert.Equal(12, five.TireLaneSlipJoules.Length);
        Assert.Empty(one.TireLaneSlipJoules);
        Assert.Equal(one.SizeBytes + (five.BrushDeflectionMeters.Length - one.BrushDeflectionMeters.Length) * sizeof(float)
            + (five.BrushSlidingMask.Length - one.BrushSlidingMask.Length) * sizeof(int) + 12 * sizeof(float), five.SizeBytes);
        foreach (PhysicsModelState state in new[] { one, five })
        {
            StateWriter measure = StateWriter.Measuring();
            state.Save(ref measure);
            Assert.Equal(state.SizeBytes, measure.Position);
        }
        five.BrushDeflectionMeters[five.BrushDeflectionMeters.Length - 1] = 1f;
        five.TireLaneSlipJoules[7] = 2f;
        five.Reset();
        Assert.All(five.BrushDeflectionMeters, value => Assert.Equal(0f, value));
        Assert.All(five.TireLaneSlipJoules, value => Assert.Equal(0f, value));
    }
}
