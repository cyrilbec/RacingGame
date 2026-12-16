using RacingGame.Harness;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

internal static class OffTrackFfbScenarios
{
    public static void Verify(VehicleSpecs specs)
    {
        SurfaceCatalog catalog = SurfaceCatalog.Default;
        var asphalt = catalog.Get(SurfaceType.TarmacDry);
        var gravel = catalog.Get(SurfaceType.Gravel);
        Vector3 point = new(gravel.RoughnessWavelengthMeters / 3.2f, 0f, 0f);
        // The soil profile is a height (m), independent of the speed: nil on asphalt, growing with the sinkage, bounded by its amplitude.
        const float staticDeflection = .013f;
        float road = VehicleSimulator.SoilProfileAt(in asphalt, .05f, point, staticDeflection);
        float shallow = VehicleSimulator.SoilProfileAt(in gravel, .01f, point, staticDeflection);
        float deep = VehicleSimulator.SoilProfileAt(in gravel, .05f, point, staticDeflection);
        float bound = gravel.Roughness * gravel.RoughnessLoadAmplitude * staticDeflection;
        Require(road == 0f && MathF.Abs(deep) > MathF.Abs(shallow) && shallow != 0f && MathF.Abs(deep) <= bound,
            "texture : asphalte nul, hauteur du gravier croissante avec l'enfoncement et bornée par son amplitude");
        float grass = Aligning(specs, SurfaceType.Grass);
        float tarmac = Aligning(specs, SurfaceType.TarmacDry);
        Require(grass < tarmac, $"chasse à dérive égale : herbe {grass:F3}, asphalte {tarmac:F3} N·m");
    }

    private static float Aligning(VehicleSpecs specs, SurfaceType surface)
    {
        VehicleSimulator car = new();
        car.SetVehicleSpecs(in specs);
        car.SetTrackQuery(new FlatTrack(surface));
        car.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .03f), Quaternion.Identity);
        car.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < 800; i++) car.Step(.0025f);
        ChassisContactFields.LinearVelocity.SetValue(car, new Vector3(12f, 1f, 0f));
        car.Step(.0025f);
        PhysicsTelemetry t = car.ReadTelemetry();
        return MathF.Abs(t.FrontLeft.AligningMomentNm) + MathF.Abs(t.FrontRight.AligningMomentNm);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
