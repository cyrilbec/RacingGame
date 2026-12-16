using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Tests;

/// <summary>Courbes de la brosse analytique <see cref="BrushTireModel"/> sur le profil sec de la Porsche (force latérale et longitudinale) ; le moment
/// d'auto-alignement vient de la brosse discrétisée et se contrôle dans ses propres scénarios.</summary>
internal static class TireBrushScenarios
{
    private const float TravelSpeedMps = 30f;

    public static void Curves(VehicleSpecs specs)
    {
        SurfacePhysicsProfile profile = specs.GetSurfaceProfile(SurfaceType.TarmacDry);
        float saturationAngle = profile.PeakSlipAngleRadians;

        // Pure side slip sweep 0..15° at 30 m/s: Fy normalized by mu Fz.
        float peakFy = 0f, peakFyAngle = 0f;
        float fyAt15 = 0f;
        const int steps = 600;
        for (int i = 1; i <= steps; i++)
        {
            float angle = i * (15f * MathF.PI / 180f) / steps;
            BrushForce force = Pure(profile, angle);
            if (force.Y > peakFy) { peakFy = force.Y; peakFyAngle = angle; }
            fyAt15 = force.Y;
        }

        float stiffness = Pure(profile, 1e-4f).Y / 1e-4f;
        float expectedStiffness = 3f / MathF.Tan(saturationAngle);
        BrushForce combined = BrushTireModel.Evaluate(profile, -.10f, true, MathF.Tan(4f * MathF.PI / 180f),
            TravelSpeedMps * MathF.Sqrt(.01f + MathF.Pow(MathF.Tan(4f * MathF.PI / 180f), 2f)));
        float pureAt4 = Pure(profile, 4f * MathF.PI / 180f).Y;
        float lockedX = MathF.Abs(BrushTireModel.Evaluate(profile, -1f, true, 0f, TravelSpeedMps).X);
        float kinetic = profile.LateralSlidingGripFraction > 0f ? profile.LateralSlidingGripFraction : .7f;

        Console.WriteLine($"  Fy max {peakFy:F3} μFz à {Deg(peakFyAngle):F1}°, Fy à 15° {fyAt15:F3}, raideur {stiffness:F1}/rad, " +
            $"Fy à 4° freiné (κ = −0,10) {combined.Y / pureAt4:P0} du virage pur, roue bloquée {lockedX:F3}");

        Require(MathF.Abs(stiffness / expectedStiffness - 1f) < .02f,
            $"raideur de dérive {stiffness:F2}/rad au lieu de 3/tan(α*) = {expectedStiffness:F2}/rad");
        Require(peakFy is > .995f and <= 1.0001f && MathF.Abs(peakFyAngle - saturationAngle) < .2f * MathF.PI / 180f,
            $"Fy doit culminer à μFz à la saturation ({peakFy:F3} à {Deg(peakFyAngle):F2}°, attendu {Deg(saturationAngle):F2}°)");
        Require(fyAt15 < .97f * peakFy && fyAt15 > kinetic,
            $"au-delà de la saturation, Fy doit baisser vers le frottement de glissement ({fyAt15:F3}, plancher {kinetic:F2})");
        Require(combined.Y < .8f * pureAt4 && combined.X < -.5f,
            $"freiner en virage doit consommer l’adhérence latérale (Fy {combined.Y:F3} contre {pureAt4:F3}, Fx {combined.X:F3})");
        float locked = profile.BrakeSlip?.LockedGripFraction ?? kinetic;
        Require(MathF.Abs(lockedX - locked) < .02f,
            $"roue bloquée à 30 m/s : Fx {lockedX:F3} μFz au lieu de {locked:F2}");
    }

    private static BrushForce Pure(in SurfacePhysicsProfile profile, float angle) =>
        BrushTireModel.Evaluate(profile, 0f, false, MathF.Tan(angle), TravelSpeedMps * MathF.Tan(angle));

    private static float Deg(float radians) => radians * 180f / MathF.PI;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
