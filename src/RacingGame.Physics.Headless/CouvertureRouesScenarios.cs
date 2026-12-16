using RacingGame.Harness;
using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Invariant de contact de caisse, sur tous les véhicules : un mur vertical abordé dans n'importe quelle direction
/// horizontale touche une sphère de caisse avant que la roue n'y entre de plus de <see cref="MarginMeters"/>.
/// Pour chaque direction n, le support des roues (centre·n + rayon·|nx| + demi-largeur·|ny|, cylindre d'axe y aux
/// quatre coins de l'empattement et des voies) ne dépasse pas celui de l'union des sphères (centre·n + rayon).
/// Le bas des roues n'a pas à être couvert : le terrain passe par les pneus et les sondes de caisse.
/// </summary>
internal static class CouvertureRouesScenarios
{
    /// <summary>Pénétration admise (m) d'une roue dans un mur avant le premier contact de sphère : souplesse du flanc.</summary>
    internal const float MarginMeters = .02f;

    private const int DirectionSamples = 360;

    public static void Verify(string packagesDirectory)
    {
        string[] folders = VehiclePackages.PackageFolders(packagesDirectory);
        Require(folders.Length > 0, $"aucun package de véhicule sous {packagesDirectory}");
        List<string> failures = [];
        foreach (string folder in folders)
        {
            VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(Path.Combine(folder, "vehicle.json"));
            VehicleSpecs specs = package.Physics.ToVehicleSpecs();
            ChassisCollisionSphere[] spheres = specs.ChassisCollisionSpheres ?? [];
            (float gap, float degrees) = WorstWallGap(specs, spheres);
            if (gap > MarginMeters)
                failures.Add($"{Path.GetFileName(folder)} : roue {gap * 100f:F1} cm dans un mur à {degrees:F0}° avant toute sphère (marge {MarginMeters * 100f:F0} cm)");
        }
        Require(failures.Count == 0, "roues hors de l'enveloppe des sphères de caisse : " + string.Join(" ; ", failures));
    }

    /// <summary>Plus grand excès (m) du support des roues sur celui des sphères, et sa direction (degrés, 0 = avant, 90 = gauche).</summary>
    private static (float Gap, float Degrees) WorstWallGap(VehicleSpecs specs, ChassisCollisionSphere[] spheres)
    {
        float halfWheelbase = specs.WheelbaseMeters * .5f;
        float frontHalfWidth = specs.GetTireModel(true).WidthMeters * .5f, rearHalfWidth = specs.GetTireModel(false).WidthMeters * .5f;
        (Vector2 Center, float Radius, float HalfWidth)[] wheels =
        [
            (new(halfWheelbase, specs.FrontTrackMeters * .5f), specs.FrontWheelRadiusMeters, frontHalfWidth),
            (new(halfWheelbase, -specs.FrontTrackMeters * .5f), specs.FrontWheelRadiusMeters, frontHalfWidth),
            (new(-halfWheelbase, specs.RearTrackMeters * .5f), specs.WheelRadiusMeters, rearHalfWidth),
            (new(-halfWheelbase, -specs.RearTrackMeters * .5f), specs.WheelRadiusMeters, rearHalfWidth),
        ];
        float worst = float.NegativeInfinity, worstDegrees = 0f;
        for (int i = 0; i < DirectionSamples; i++)
        {
            float angle = MathF.Tau * i / DirectionSamples;
            Vector2 n = new(MathF.Cos(angle), MathF.Sin(angle));
            float sphereSupport = float.NegativeInfinity;
            foreach (ChassisCollisionSphere sphere in spheres)
                sphereSupport = MathF.Max(sphereSupport, Vector2.Dot(new(sphere.CenterMeters.X, sphere.CenterMeters.Y), n) + sphere.RadiusMeters);
            float wheelSupport = float.NegativeInfinity;
            foreach ((Vector2 center, float radius, float halfWidth) in wheels)
                wheelSupport = MathF.Max(wheelSupport, Vector2.Dot(center, n) + radius * MathF.Abs(n.X) + halfWidth * MathF.Abs(n.Y));
            if (wheelSupport - sphereSupport > worst)
                (worst, worstDegrees) = (wheelSupport - sphereSupport, 360f * i / DirectionSamples);
        }
        return (worst, worstDegrees);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
