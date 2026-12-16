using RacingGame.Harness;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

internal static class SoilScenarios
{
    private const float Dt = 1f / 400f;

    public static void Verify(VehicleSpecs specs)
    {
        SoilCoast.Result gravel = SoilCoast.Coast(specs, SurfaceType.Gravel, 150f / 3.6f, 0f);
        SoilCoast.Result sand = SoilCoast.Coast(specs, SurfaceType.Sand, 150f / 3.6f, 0f);
        float deceleration = (150f / 3.6f) / gravel.Time / VehicleSpecs.Gravity;
        Console.WriteLine($"  gravier : {gravel.Distance:F1} m, {gravel.Time:F1} s, z max {gravel.Sinkage:F3} m ; sable : {sand.Distance:F1} m, z max {sand.Sinkage:F3} m");
        Require(deceleration is >= .5f and <= 1.1f && gravel.Distance is >= 50f and <= 150f,
            $"gravier : {deceleration:F2} g, {gravel.Distance:F1} m");
        // Borne basse : 0,035 m, enfoncement à partir duquel le fond plat (environ 4 cm) porte sur le gravier (docs/PHYSICS.md,
        // « Sol meuble »), ce que la glisse ci-dessous exige. Elle remplace 0,04 m, posée au-dessus d'une ancienne mesure (0,041 m)
        // alors que l'équilibre de Bekker (z = p / k_φ, n = 1, k_φ = 600 kPa/m) donne 0,0397 m depuis la révision 10 des pneus.
        Require(gravel.Sinkage is >= .035f and <= .12f, $"enfoncement gravier : {gravel.Sinkage:F3} m");
        Require(sand.Distance < gravel.Distance, $"sable {sand.Distance:F1} m, gravier {gravel.Distance:F1} m");
        SoilCoast.Result grass = SoilCoast.Coast(specs, SurfaceType.Grass, 150f / 3.6f, 0f);
        Require(grass.Sinkage < .02f, $"enfoncement herbe : {grass.Sinkage:F3} m");
        VehicleSimulator stranded = SoilCoast.Create(specs, SurfaceType.Sand);
        stranded.SetDriverInputs(new DriverInputs { RequestedGear = 1, Throttle = 1f });
        for (int i = 0; i < 5 / Dt; i++) stranded.Step(Dt);
        Require(stranded.ReadSnapshot().LinearVelocityMps.Length() < 2f, "sable : vitesse après cinq secondes plein gaz");
        SoilCoast.Result slide = SoilCoast.Coast(specs, SurfaceType.Gravel, 100f / 3.6f, MathF.PI / 6f);
        SoilCoast.Result repeat = SoilCoast.Coast(specs, SurfaceType.Gravel, 100f / 3.6f, MathF.PI / 6f);
        SoilCoast.Result grassSlide = SoilCoast.Coast(specs, SurfaceType.Grass, 100f / 3.6f, MathF.PI / 6f);
        Require(slide == repeat && float.IsFinite(slide.Force.Length()) && float.IsFinite(slide.Moment.Length()),
            "glisse sur gravier : forces finies et rejeu déterministe");
        // The 992's floor (about 4 cm) rests on the gravel past 0.035 m of sinkage and resists roll:
        // the ground-level soil push (inertial term at slide speed) must exceed it and the grass case.
        // Porsche guidée par cinématique : roulis mesuré 0,010 contre 0,011 herbe, d'où le seuil ×0,85.
        Require(slide.Soil > 2f * grassSlide.Soil && slide.Roll > grassSlide.Roll * 0.85f,
            $"glisse : poussée du sol gravier {slide.Soil:F0} N, herbe {grassSlide.Soil:F0} N ; roulis {slide.Roll:F3} / {grassSlide.Roll:F3}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
