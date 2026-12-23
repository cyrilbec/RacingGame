using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Chantier « ressenti pneu » : adhérence à froid, courbe de montée facultative, termes de pression de μ et couple de carrossage.</summary>
public sealed class RessentiPneuTests
{
    private static TireModelSettings Slick(float floor, float exponent = 0f) => TireModelSettings.Generic with
    {
        ColdGripFloor = floor, OptimalMinC = 65f, OptimalMaxC = 100f, HotGripLoss = .12f, ColdGripCurveExponent = exponent
    };

    private static void Close(float expected, float actual) => Assert.True(MathF.Abs(expected - actual) < 1e-5f, $"{actual} au lieu de {expected}");

    [Fact(DisplayName = "adhérence thermique : sans exposant, montée linéaire inchangée")]
    public void ColdGrip_WithoutExponent_IsLinear()
    {
        TireModelSettings tire = Slick(.83f);
        Close(.83f, VehicleSimulator.TireTemperatureGrip(20f, tire));
        Close(float.Lerp(.83f, 1f, .5f), VehicleSimulator.TireTemperatureGrip(42.5f, tire));
        Close(1f, VehicleSimulator.TireTemperatureGrip(65f, tire));
        Close(1f, VehicleSimulator.TireTemperatureGrip(100f, tire));
    }

    [Fact(DisplayName = "adhérence thermique : l'exposant lisse l'entrée de la fenêtre")]
    public void ColdGrip_WithExponent_EasesInAtWindowEdge()
    {
        TireModelSettings linear = Slick(.83f), smooth = Slick(.83f, 1.5f);
        Close(.83f, VehicleSimulator.TireTemperatureGrip(20f, smooth));
        Close(1f, VehicleSimulator.TireTemperatureGrip(65f, smooth));
        // Même extrémités, montée plus rapide au début et pente nulle à l'entrée de la fenêtre.
        Assert.True(VehicleSimulator.TireTemperatureGrip(42.5f, smooth) > VehicleSimulator.TireTemperatureGrip(42.5f, linear));
        float slopeAtEdge = (1f - VehicleSimulator.TireTemperatureGrip(64f, smooth)) / 1f;
        Assert.True(slopeAtEdge < .5f * (1f - VehicleSimulator.TireTemperatureGrip(64f, linear)));
        float previous = 0f;
        for (float t = 20f; t <= 65f; t += 1f)
        {
            float grip = VehicleSimulator.TireTemperatureGrip(t, smooth);
            Assert.True(grip >= previous - 1e-6f);
            previous = grip;
        }
    }

    [Theory(DisplayName = "manifeste : pneu froid de GT3, avant au plus aussi adhérent que l'arrière")]
    [InlineData("2024_porsche_992_gt3_r")]
    [InlineData("mercedes_amg_gt3")]
    [InlineData("porsche_992_gt3_cup")]
    public void Manifest_ColdGripFloor_IsRealisticAndFrontNotAboveRear(string id)
    {
        VehicleSpecs specs = TestVehicles.Specs(id);
        TireModelSettings front = specs.GetTireModel(true), rear = specs.GetTireModel(false);
        Assert.InRange(front.ColdGripFloor, .88f, .91f); // voulu 0,90 à l'avant
        Assert.InRange(rear.ColdGripFloor, .90f, .93f); // voulu 0,92 à l'arrière
        // Un arrière qui chauffe plus vite et ne démarre pas moins adhérent : sous-virage à froid, jamais l'inverse.
        Assert.True(rear.ColdGripFloor >= front.ColdGripFloor);
        // Perte à chaud douce conservée (lever de pied en virage).
        Close(.12f, front.HotGripLoss);
    }

    [Theory(DisplayName = "pression : μ garde son maximum près de la pression chaude, −2 à −3 % à ±0,3 bar")]
    [InlineData("2024_porsche_992_gt3_r")]
    [InlineData("mercedes_amg_gt3")]
    [InlineData("porsche_992_gt3_cup")]
    public void PressureGrip_IsGentleAndPeaksNearHotPressure(string id)
    {
        VehicleSpecs specs = TestVehicles.Specs(id);
        foreach (PhysicsModelAxleSpecs axle in new[] { specs.PhysicsModel!.Front, specs.PhysicsModel!.Rear })
        {
            double p0 = specs.GetTireModel(true).NominalPressureBar;
            double Lateral(double bar) => TirePressureLaw.GripFactor(TirePressureLaw.PressureRatio(bar, p0), axle.PressureGripLateralLinear, axle.PressureGripLateralQuadratic);
            Assert.InRange(Lateral(2.0), .999, 1.003);
            Assert.InRange(Lateral(2.3), .96, .985);
            Assert.InRange(Lateral(1.7), .96, .985);
            Assert.True(Lateral(2.0) >= Lateral(1.95) && Lateral(2.0) >= Lateral(2.1));
        }
    }

    [Fact(DisplayName = "couple de carrossage : symétrique entre les deux côtés et nul à saturation")]
    public void CamberAligningMoment_MirrorsAndFadesWithSaturation()
    {
        const double arm = .015, camber = .05, fz = 3100d;
        double left = TangentDynamics.CamberAligningMoment(arm, camber, fz, true, 0d);
        double right = TangentDynamics.CamberAligningMoment(arm, camber, fz, false, 0d);
        Assert.Equal(arm * camber * fz, left, 9);
        Assert.Equal(-left, right, 9);
        Assert.Equal(.5 * left, TangentDynamics.CamberAligningMoment(arm, camber, fz, true, .5), 9);
        Assert.Equal(0d, TangentDynamics.CamberAligningMoment(arm, camber, fz, true, 1d), 9);
        Assert.Equal(0d, TangentDynamics.CamberAligningMoment(arm, 0d, fz, true, 0d), 9);
        // Le même carrossage rentrant sur les deux côtés oppose les couples ; un carrossage opposé les aligne.
        Assert.Equal(-TangentDynamics.CamberAligningMoment(arm, camber, fz, false, 0d), left, 9);
    }

    [Theory(DisplayName = "manifeste : couple de carrossage actif et prudent sur les GT3")]
    [InlineData("2024_porsche_992_gt3_r")]
    [InlineData("mercedes_amg_gt3")]
    [InlineData("porsche_992_gt3_cup")]
    public void Manifest_CamberAligningArm_IsSetAndModest(string id)
    {
        PhysicsModelSpecs model = TestVehicles.Specs(id).PhysicsModel!;
        foreach (PhysicsModelAxleSpecs axle in new[] { model.Front, model.Rear })
            Assert.InRange(axle.CamberAligningMomentArmMeters ?? 0f, .005f, .03f);
    }
}
