using RacingGame.Harness;
using RacingGame.Tests.Support;
using System.Numerics;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Données de <c>model.tscn</c> que le client Unreal lisait lui-même (<c>RacingTscn</c>) et que la description de véhicule porte désormais :
/// dimensions cibles, chemin du groupe de volant, transformations locales complètes des nœuds (marqueurs de balai et leurs « Axis », moteur de
/// balai, pivots de roue, œil, volant). Valeurs écrites en dur, relevées dans les trois <c>model.tscn</c> en appliquant à la main la règle de
/// lecture (<c>Transform3D</c> écrit ligne par ligne : les images des axes sont les colonnes), jamais calculées par le code testé. Ajoutées au
/// prompt 07 du plan 69 ; les scénarios de <c>FrontiereSceneScenarios</c> restent intacts.
/// </summary>
internal static class FrontiereSceneVehiculeScenarios
{
    private const float Tolerance = 1e-5f;

    private static readonly Vector3 UnitX = new(1, 0, 0), UnitY = new(0, 1, 0), UnitZ = new(0, 0, 1);

    /// <summary>Nœud attendu : axes identité si omis.</summary>
    private sealed record Expected(string Path, Vector3 Origin, Vector3? X = null, Vector3? Y = null, Vector3? Z = null, bool Placed = true);

    private sealed record VehicleExpected(Vector3 Dimensions, string SteeringGroup, Expected[] Nodes);

    // Rotation de la fenêtre et du volant : Transform3D(1,0,0, 0,c,s, 0,-s,c, o) -> X (1,0,0), Y (0,c,-s), Z (0,s,c).
    private static (Vector3 X, Vector3 Y, Vector3 Z) Tilt(float c, float s) => (UnitX, new Vector3(0, c, -s), new Vector3(0, s, c));

    private static Expected Tilted(string path, float c, float s, Vector3 origin) =>
        new(path, origin, Tilt(c, s).X, Tilt(c, s).Y, Tilt(c, s).Z);

    private static Expected At(string path, float x, float y, float z) => new(path, new Vector3(x, y, z));

    private static readonly Dictionary<string, VehicleExpected> Vehicles = new()
    {
        ["porsche_992_gt3_cup"] = new(new Vector3(2.028f, 1.417f, 4.592f), "Asset/COCKPIT_HR/STEER_HR",
        [
            new("Asset", Vector3.Zero, Placed: false),
            Tilted("Asset/WiperPivot", 0.883f, 0.468f, new Vector3(0, 0.78f, -1.065f)),
            At("Asset/WiperMotor", 0, 0.709f, -1.028f),
            At("Keychain", 0.06f, 1.005f, -0.217f),
            At("WheelFrontLeft", -0.7933f, 0.3552f, -1.2467f), At("WheelFrontRight", 0.7933f, 0.3552f, -1.2467f),
            At("WheelRearLeft", -0.7752f, 0.3536f, 1.2124f), At("WheelRearRight", 0.7752f, 0.3536f, 1.2124f),
            At("BrakeLightLeft", -0.5995f, 0.7139f, 1.974f), At("BrakeLightRight", 0.5995f, 0.7139f, 1.974f), At("HeadlightLeft", -0.66f, 0.66f, -1.93f), At("HeadlightRight", 0.66f, 0.66f, -1.93f),
            At("DriverEye", -0.3229f, 0.9578f, 0.2295f), At("HoodCamera", 0, 0.8f, -1.65f),
            Tilted("SteeringWheel", 0.9699f, 0.2436f, new Vector3(-0.341f, 0.7517f, -0.2516f)),
        ]),
        ["2024_porsche_992_gt3_r"] = new(new Vector3(2.050f, 1.214f, 4.619f), "Asset/COCKPIT_HR_185/STEER_HR_190",
        [
            new("Asset", Vector3.Zero, Placed: false),
            Tilted("Asset/WiperPivot", 0.883f, 0.468f, new Vector3(0.008f, 0.78f, -1.14f)),
            At("Asset/WiperMotor", 0.008f, 0.709f, -1.103f),
            At("Asset/Keychain", 0.0524f, 1.0245f, -0.3037f),
            At("WheelFrontLeft", -0.80816f, 0.32984f, -1.26065f), At("WheelFrontRight", 0.81907f, 0.32984f, -1.26069f),
            At("WheelRearLeft", -0.80178f, 0.34352f, 1.17737f), At("WheelRearRight", 0.79834f, 0.34363f, 1.17742f),
            At("BrakeLightLeft", -0.61f, 0.67f, 2.03f), At("BrakeLightRight", 0.61f, 0.67f, 2.03f), At("HeadlightLeft", -0.66f, 0.64f, -1.95f), At("HeadlightRight", 0.66f, 0.64f, -1.95f), At("RainLight", 0f, 0.62f, 2.03f),
            At("DriverEye", -0.285f, 0.93f, 0.32f), At("HoodCamera", 0, 0.78f, -1.7f),
            Tilted("SteeringWheel", 0.991f, 0.133f, new Vector3(-0.292f, 0.7f, -0.186f)),
        ]),
        // Monoplace : ni essuie-glace, ni porte-clés, ni feux déclarés dans model.tscn.
        ["indycar_2026_road"] = new(new Vector3(2.044815f, 1.173363f, 5.232371f), "Asset/COCKPIT_HR/STEER_HR",
        [
            new("Asset", Vector3.Zero, Placed: false),
            At("WheelFrontLeft", -0.8385f, 0.355448f, -1.325643f), At("WheelFrontRight", 0.8385f, 0.355448f, -1.325643f),
            At("WheelRearLeft", -0.7935f, 0.364582f, 1.703393f), At("WheelRearRight", 0.7935f, 0.364582f, 1.703393f),
            At("DriverEye", 0f, 0.8f, -0.17f), At("HoodCamera", 0, 0.74f, -1.52f),
            Tilted("SteeringWheel", 0.984808f, 0.173648f, new Vector3(0f, 0.556851f, -0.574792f)),
        ]),
        // Deux essuie-glaces : chaque marqueur porte un enfant « Axis » orienté (colonnes relevées à la main).
        ["mercedes_amg_gt3"] = new(new Vector3(2.049f, 1.238f, 4.645f), "Asset/Cockpit/SteeringWheel",
        [
            new("Asset", Vector3.Zero, Placed: false),
            Tilted("Asset/Body/WiperPivot", 0.855f, 0.519f, new Vector3(-0.6749f, 0.7339f, -0.6713f)),
            new("Asset/Body/WiperPivot/Axis", Vector3.Zero, new Vector3(0.9465f, 0.3153f, -0.0692f), new Vector3(-0.3228f, 0.9245f, -0.2028f),
                new Vector3(0, 0.2143f, 0.9768f)),
            Tilted("Asset/Body/WiperPivot2", 0.855f, 0.519f, new Vector3(0.2359f, 0.7615f, -0.706f)),
            new("Asset/Body/WiperPivot2/Axis", Vector3.Zero, new Vector3(0.9977f, -0.0646f, 0.0218f), new Vector3(0.0682f, 0.9454f, -0.3186f),
                new Vector3(0, 0.3194f, 0.9476f)),
            At("Asset/Body/WiperMotor", -0.22f, 0.7f, -0.7f),
            At("Asset/Keychain", 0, 1.014f, -0.121f),
            At("Asset/Cockpit/LapTimer", -0.285f, 0.77f, -0.157f),
            At("WheelFrontLeft", -0.8595f, 0.34f, -1.3508f), At("WheelFrontRight", 0.8596f, 0.34f, -1.3508f),
            At("WheelRearLeft", -0.865f, 0.3561f, 1.2792f), At("WheelRearRight", 0.865f, 0.3562f, 1.2792f),
            At("BrakeLightLeft", -0.587f, 0.7f, 2.087f), At("BrakeLightRight", 0.577f, 0.7f, 2.087f),
            At("HeadlightLeft", -0.724f, 0.575f, -1.862f), At("HeadlightRight", 0.724f, 0.575f, -1.862f),
            At("Exhaust", 0, 0.28f, 2.26f),
            At("DriverEye", -0.4f, 0.93f, 0.55f), At("HoodCamera", 0, 0.78f, -1.5f),
            At("SteeringWheel", -0.3984f, 0.7098f, 0.2057f),
        ]),
    };

    public static void Verify()
    {
        IContentStore store = new DirectoryContentStore(TestPaths.Content);
        foreach (string id in store.ListDirectories("vehicles"))
        {
            Require(Vehicles.TryGetValue(id, out VehicleExpected? expected), $"voiture inattendue : {id}");
            VehicleSceneDescription scene = VehicleSceneDescription.Describe(store, id);
            Require(Near(scene.TargetDimensionsMeters, expected!.Dimensions), $"{id} : dimensions cibles {scene.TargetDimensionsMeters}");
            Require(scene.SteeringWheelGroupPath == expected.SteeringGroup, $"{id} : groupe de volant '{scene.SteeringWheelGroupPath}'");
            Require(scene.Nodes.Count == expected.Nodes.Length, $"{id} : {scene.Nodes.Count} nœuds au lieu de {expected.Nodes.Length}");
            for (int i = 0; i < expected.Nodes.Length; i++)
            {
                Expected want = expected.Nodes[i];
                VehicleNode got = scene.Nodes[i];
                string where = $"{id} : nœud {i} {want.Path}";
                Require(got.Path == want.Path, $"{where} : chemin '{got.Path}'");
                Require(got.Placed == want.Placed, $"{where} : placé {got.Placed}");
                Require(Near(got.Origin, want.Origin), $"{where} : origine {got.Origin}");
                Require(Near(got.AxisX, want.X ?? UnitX) && Near(got.AxisY, want.Y ?? UnitY) && Near(got.AxisZ, want.Z ?? UnitZ),
                    $"{where} : axes ({got.AxisX}, {got.AxisY}, {got.AxisZ})");
            }
            Console.WriteLine($"    {id} : {scene.Nodes.Count} nœuds, dimensions {scene.TargetDimensionsMeters}, volant {scene.SteeringWheelGroupPath}");
        }
    }

    private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < Tolerance;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
