using System.Numerics;
using RacingGame.Frontend;

namespace RacingGame.Physics.Headless;

// Préréglages de repère moteur (contrat-repere.md) : cas de référence, rotations, bits Godot et aller-retour.
internal static class EngineCoordinatesScenarios
{
    private const float Epsilon = 1e-6f;

    public static void Verify()
    {
        Require(new EngineCoordinates(EngineAxes.Godot).MetersToEngineUnits == 1f, "Godot : 1 unité par mètre attendue");
        Require(new EngineCoordinates(EngineAxes.Unreal).MetersToEngineUnits == 100f, "Unreal : 100 unités par mètre attendues");
        Require(new EngineCoordinates(EngineAxes.Unity).MetersToEngineUnits == 1f, "Unity : 1 unité par mètre attendue");

        VerifyPositions();
        VerifyRotationCases();
        VerifyGodotBitExact();
        VerifyRoundTrip();
    }

    private static void VerifyPositions()
    {
        Vector3 iso = new(1f, 2f, 3f);
        Near(new EngineCoordinates(EngineAxes.Godot).Position(iso), new Vector3(-2f, 3f, -1f), "Position Godot de (1, 2, 3)");
        Near(new EngineCoordinates(EngineAxes.Unreal).Position(iso), new Vector3(100f, -200f, 300f), "Position Unreal de (1, 2, 3)");
        Near(new EngineCoordinates(EngineAxes.Unity).Position(iso), new Vector3(-2f, 3f, 1f), "Position Unity de (1, 2, 3)");

        Vector3 direction = new EngineCoordinates(EngineAxes.Godot).Position(iso);
        Require(BitsEqual(direction, new EngineCoordinates(EngineAxes.Godot).Direction(iso)),
            "Godot : Position doit être égal au bit près à Direction (pas de multiplication par 1)");
    }

    private static void VerifyRotationCases()
    {
        // Lacet ISO +90° : l'avant ISO devient la gauche ISO.
        Quaternion yaw = new(0f, 0f, 0.70710678f, 0.70710678f);
        Vector3 forward = new(1f, 0f, 0f);
        Vector3 left = new(0f, 1f, 0f);
        Near(Vector3.Transform(new EngineCoordinates(EngineAxes.Godot).Direction(forward), new EngineCoordinates(EngineAxes.Godot).Rotation(yaw)),
            new EngineCoordinates(EngineAxes.Godot).Direction(left), "lacet Godot");
        Near(Vector3.Transform(new EngineCoordinates(EngineAxes.Unreal).Direction(forward), new EngineCoordinates(EngineAxes.Unreal).Rotation(yaw)),
            new EngineCoordinates(EngineAxes.Unreal).Direction(left), "lacet Unreal");
        Near(Vector3.Transform(new EngineCoordinates(EngineAxes.Unity).Direction(forward), new EngineCoordinates(EngineAxes.Unity).Rotation(yaw)),
            new EngineCoordinates(EngineAxes.Unity).Direction(left), "lacet Unity");
        Near(new EngineCoordinates(EngineAxes.Godot).Direction(left), new Vector3(-1f, 0f, 0f), "lacet : gauche ISO en Godot");
        Near(new EngineCoordinates(EngineAxes.Unreal).Direction(left), new Vector3(0f, -1f, 0f), "lacet : gauche ISO en Unreal");
        Near(new EngineCoordinates(EngineAxes.Unity).Direction(left), new Vector3(-1f, 0f, 0f), "lacet : gauche ISO en Unity");

        // Tangage +30° (axe Y ISO) et roulis -20° (axe X ISO) : la rotation commute avec la conversion de direction.
        Quaternion pitch = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 6f);
        Quaternion roll = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI * 20f / 180f);
        Vector3[] axes = [new(1f, 0f, 0f), new(0f, 1f, 0f), new(0f, 0f, 1f)];
        foreach (EngineAxes engine in new[] { EngineAxes.Godot, EngineAxes.Unreal, EngineAxes.Unity })
        {
            EngineCoordinates coordinates = new(engine);
            foreach ((string label, Quaternion isoRotation) in new[] { ("tangage", pitch), ("roulis", roll) })
            foreach (Vector3 axis in axes)
            {
                Vector3 converted = Vector3.Transform(coordinates.Direction(axis), coordinates.Rotation(isoRotation));
                Vector3 expected = coordinates.Direction(Vector3.Transform(axis, isoRotation));
                Near(converted, expected, $"{label} {engine} sur l'axe {axis}");
            }
        }
    }

    private static void VerifyGodotBitExact()
    {
        EngineCoordinates godot = new(EngineAxes.Godot);
        Random random = new(1905);
        for (int i = 0; i < 64; i++)
        {
            Quaternion iso = new(Next(random), Next(random), Next(random), Next(random));
            Quaternion expected = LegacyGodotRotation(iso);
            Quaternion actual = godot.Rotation(iso);
            Require(BitsEqual(actual, expected), $"Godot : rotation {i} différente de l'ancien calcul au bit près");
        }
    }

    private static void VerifyRoundTrip()
    {
        Vector3 iso = new(12.5f, -3.25f, 0.75f);
        foreach (EngineAxes engine in new[] { EngineAxes.Godot, EngineAxes.Unreal, EngineAxes.Unity })
        {
            EngineCoordinates coordinates = new(engine);
            Near(coordinates.ToIsoPosition(coordinates.Position(iso)), iso, $"aller-retour {engine}");
        }
    }

    // Calcul de CoordinateConverter.ToGodotRotation avant préréglage, recopié pour la comparaison au bit.
    private static Quaternion LegacyGodotRotation(Quaternion iso)
    {
        if (iso.LengthSquared() < 1e-12f)
            return Quaternion.Identity;

        Matrix4x4 r = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(iso));
        Matrix4x4 c = new(0, 0, -1, 0, -1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1);
        Matrix4x4.Invert(c, out Matrix4x4 cInverse);
        Matrix4x4 converted = cInverse * r * c;
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(converted));
    }

    private static float Next(Random random) => (float)(random.NextDouble() * 2.0 - 1.0);

    private static bool BitsEqual(Vector3 a, Vector3 b) =>
        BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X)
        && BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y)
        && BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z);

    private static bool BitsEqual(Quaternion a, Quaternion b) =>
        BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X)
        && BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y)
        && BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z)
        && BitConverter.SingleToInt32Bits(a.W) == BitConverter.SingleToInt32Bits(b.W);

    private static void Near(Vector3 actual, Vector3 expected, string label)
    {
        Require(MathF.Abs(actual.X - expected.X) <= Epsilon && MathF.Abs(actual.Y - expected.Y) <= Epsilon
            && MathF.Abs(actual.Z - expected.Z) <= Epsilon, $"{label} : obtenu {actual}, attendu {expected}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
