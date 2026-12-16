using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.DevTools;

/// <summary>Rapport <c>--offtrack-calibration</c> (sol meuble) ; la roue libre est dans <see cref="SoilCoast"/>.</summary>
internal static class SoilScenariosTool
{
    public static void ReportCalibration(VehicleSpecs specs)
    {
        Console.WriteLine("surface;deceleration_g;distance_arret_m;g_lateral;enfoncement_m");
        foreach (SurfaceType surface in new[] { SurfaceType.Grass, SurfaceType.Gravel, SurfaceType.Sand, SurfaceType.Dirt })
        {
            var run = SoilCoast.CalibrationCoast(specs, surface);
            float initialSpeed = 150f / 3.6f;
            float decelerationG = SoilCoast.DecelerationG(initialSpeed, run.TimeSeconds);
            Console.WriteLine($"{surface};{decelerationG:F3};{run.DistanceMeters:F2};NA;{run.MaxSinkageMeters:F3}");
        }
    }
}
