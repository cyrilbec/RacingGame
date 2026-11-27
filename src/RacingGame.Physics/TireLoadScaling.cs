using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public static class TireLoadScaling
{
    /// α* effectif = α*0 · clamp(Fz/Fz0, 0.2, 3)^exposant, borné à 1.2 rad. Exposant 0 : profil renvoyé tel quel.
    public static SurfacePhysicsProfile ScaleForLoad(in SurfacePhysicsProfile profile, float relativeLoad)
    {
        float exponent = profile.PeakSlipAngleLoadExponent;
        if (exponent == 0f) return profile;
        float scale = MathF.Pow(Math.Clamp(relativeLoad, 0.2f, 3f), exponent);
        return profile with { PeakSlipAngleRadians = MathF.Min(profile.PeakSlipAngleRadians * scale, 1.2f) };
    }
}
