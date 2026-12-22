using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Setup;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Réglages du garage : application au manifeste avant le calcul des <c>VehicleSpecs</c> (bloc <c>setup</c>, <see cref="SetupCatalog"/>).</summary>
public sealed class ReglagesGarageTests
{
    private const string Gt3 = "mercedes_amg_gt3";
    private static readonly string[] Vehicles = ["2024_porsche_992_gt3_r", "indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup"];

    private static VehiclePackageDefinition Load(string id, VehicleSetup? setup, List<string>? notes = null)
    {
        using FileStream manifest = File.OpenRead(TestPaths.VehicleManifest(id));
        return VehicleConfigLoader.LoadPackage(manifest, setup, notes);
    }

    [Fact(DisplayName = "réglage vide : manifeste et spécifications identiques au bit près")]
    public void Reglage_vide_ne_change_rien()
    {
        foreach (string id in Vehicles)
        {
            JsonObject root = JsonNode.Parse(File.ReadAllText(TestPaths.VehicleManifest(id)))!.AsObject();
            Assert.True(JsonNode.DeepEquals(root, VehicleSetupApplier.Apply(root, VehicleSetup.Origin)), id);
            VehicleSpecs plain = Load(id, null).Physics.ToVehicleSpecs(), origin = Load(id, VehicleSetup.Origin).Physics.ToVehicleSpecs();
            Assert.Equal(plain.FrontBrakeTorqueNm, origin.FrontBrakeTorqueNm);
            Assert.Equal(plain.FinalDriveRatio, origin.FinalDriveRatio);
            Assert.Equal(plain.GetSuspension(true).SpringRateNPerMeter, origin.GetSuspension(true).SpringRateNPerMeter);
        }
    }

    [Fact(DisplayName = "valeur hors bornes : ramenée à la borne, avec un diagnostic")]
    public void Valeur_hors_bornes_ramenee_a_la_borne()
    {
        List<string> notes = [];
        VehicleSpecs specs = Load(Gt3, VehicleSetup.Origin.With("tirePressureFrontKpa", 900), notes).Physics.ToVehicleSpecs();
        Assert.Equal(1.8f, specs.FrontTireModel!.Value.Thermal!.Value.ColdPressureBar, 3);
        Assert.Single(notes);
    }

    [Fact(DisplayName = "carrossage et pincement passent par wheelAxis, freinage et aileron par leurs clés")]
    public void Reglages_appliques_a_la_physique()
    {
        VehicleSetup setup = VehicleSetup.Origin.With("camberFrontDeg", -3.5).With("toeFrontDeg", 0.2)
            .With("brakeBiasFrontPercent", 60).With("rearWingPercent", 105).With("springRearNPerMm", 250);
        VehicleSpecs specs = Load(Gt3, setup).Physics.ToVehicleSpecs();
        Vector3Equal(specs.GetSuspension(true).Kinematics!.WheelAxis, -3.5, 0.2);
        Assert.Equal(0.60, specs.FrontBrakeTorqueNm!.Value / (specs.FrontBrakeTorqueNm.Value + specs.RearBrakeTorqueNm!.Value), 4);
        Assert.Equal(1.05f, specs.Aerodynamics!.AeroMap!.RearDownforceScale, 4);
        Assert.Equal(250_000f, specs.GetSuspension(false).SpringRateNPerMeter, 1);
    }

    [Fact(DisplayName = "réglage sans donnée physique ou inconnu : non proposé et ignoré")]
    public void Reglage_non_propose_est_ignore()
    {
        using FileStream manifest = File.OpenRead(TestPaths.VehicleManifest(Gt3));
        VehicleSetupOffers offers = VehicleSetupOffers.Read(manifest);
        Assert.NotNull(offers.Find("springFrontNPerMm"));
        Assert.Null(offers.Find("heaveSpringFrontNPerMm"));
        List<string> notes = [];
        float before = Load(Gt3, null).Physics.ToVehicleSpecs().GetSuspension(true).SpringRateNPerMeter;
        VehicleSpecs specs = Load(Gt3, VehicleSetup.Origin.With("heaveSpringFrontNPerMm", 100).With("nExistePas", 1), notes).Physics.ToVehicleSpecs();
        Assert.Equal(before, specs.GetSuspension(true).SpringRateNPerMeter);
        Assert.Equal(2, notes.Count);
    }

    private static void Vector3Equal(System.Numerics.Vector3 axis, double camberDegrees, double toeDegrees)
    {
        double camber = -Math.Asin(axis.Z / axis.Length()) * 180 / Math.PI, toe = Math.Atan2(axis.X, axis.Y) * 180 / Math.PI;
        Assert.Equal(camberDegrees, camber, 3);
        Assert.Equal(toeDegrees, toe, 3);
    }
}
