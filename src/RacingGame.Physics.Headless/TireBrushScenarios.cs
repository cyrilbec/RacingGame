using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;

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

    public static void LoadDependentSaturation(VehicleSpecs specs)
    {
        SurfacePhysicsProfile original = specs.GetSurfaceProfile(SurfaceType.TarmacDry);
        SurfacePhysicsProfile profile = original with { PeakSlipAngleLoadExponent = 0.3f };
        SurfacePhysicsProfile neutralProfile = original with { PeakSlipAngleLoadExponent = 0f };
        SurfacePhysicsProfile neutral = TireLoadScaling.ScaleForLoad(neutralProfile, 2f);
        Require(neutral.PeakSlipAngleRadians == neutralProfile.PeakSlipAngleRadians,
            $"exposant nul : α* {neutral.PeakSlipAngleRadians:F6} au lieu de {neutralProfile.PeakSlipAngleRadians:F6}");

        SurfacePhysicsProfile atHalf = TireLoadScaling.ScaleForLoad(profile, 0.5f);
        SurfacePhysicsProfile atOne = TireLoadScaling.ScaleForLoad(profile, 1f);
        SurfacePhysicsProfile atTwo = TireLoadScaling.ScaleForLoad(profile, 2f);
        float expected = profile.PeakSlipAngleRadians * MathF.Pow(2f, 0.3f);
        Require(MathF.Abs(atTwo.PeakSlipAngleRadians - expected) < 1e-4f,
            $"α* à charge 2 {atTwo.PeakSlipAngleRadians:F6} au lieu de {expected:F6}");
        float slopeOne = BrushTireModel.LateralSlope(atOne);
        float slopeTwo = BrushTireModel.LateralSlope(atTwo);
        Require(slopeTwo < slopeOne, $"pente normalisée à charge 2 {slopeTwo:F4} >= charge 1 {slopeOne:F4}");

        float peakFy = 0f, peakFyAngle = 0f;
        const int steps = 600;
        for (int i = 1; i <= steps; i++)
        {
            float angle = i * (15f * MathF.PI / 180f) / steps;
            BrushForce force = Pure(atTwo, angle);
            if (force.Y > peakFy) { peakFy = force.Y; peakFyAngle = angle; }
        }
        Require(MathF.Abs(peakFyAngle - atTwo.PeakSlipAngleRadians) < .5f * MathF.PI / 180f,
            $"pic de Fy à {Deg(peakFyAngle):F2}° au lieu de l'angle de saturation {Deg(atTwo.PeakSlipAngleRadians):F2}° à charge 2");

        long allocated = GC.GetAllocatedBytesForCurrentThread();
        float sum = 0f;
        for (int i = 0; i < 10_000; i++) sum += TireLoadScaling.ScaleForLoad(profile, .5f + i * 2e-4f).PeakSlipAngleRadians;
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Require(allocated == 0 && float.IsFinite(sum), $"ScaleForLoad alloue {allocated} octets sur 10 000 appels");

        // The solver applies the exponent: a launch with steering differs from the constant-angle reference.
        VehicleSpecs scaledSpecs = specs;
        scaledSpecs.TarmacDryProfile = profile;
        VehicleSpecs neutralSpecs = specs;
        neutralSpecs.TarmacDryProfile = neutralProfile;
        var reference = TireForceModelScenarios.Launch(neutralSpecs, SurfaceType.TarmacDry);
        var scaled = TireForceModelScenarios.Launch(scaledSpecs, SurfaceType.TarmacDry);
        Require(scaled != reference && float.IsFinite(scaled.Velocity.Length()),
            "le solveur doit appliquer l’exposant de charge pendant un départ braqué");
        Console.WriteLine($"  α* à charge 0,5/1/2 : {Deg(atHalf.PeakSlipAngleRadians):F2}/{Deg(atOne.PeakSlipAngleRadians):F2}/{Deg(atTwo.PeakSlipAngleRadians):F2}°, pic Fy à charge 2 : {Deg(peakFyAngle):F2}°");
    }

    private static BrushForce Pure(in SurfacePhysicsProfile profile, float angle) =>
        BrushTireModel.Evaluate(profile, 0f, false, MathF.Tan(angle), TravelSpeedMps * MathF.Tan(angle));

    private static float Deg(float radians) => radians * 180f / MathF.PI;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
