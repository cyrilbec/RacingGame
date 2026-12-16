using RacingGame.Physics;
using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

/// <summary>
/// Scénario « natif : » du prompt 14 du plan 71 : <c>rg_content_describe_vehicle</c> publie <c>keychain</c> (activé, modèle) et
/// <c>tireDeformation</c> (activé, chemins des quatre pneus relatifs au groupe de roue) ; le marqueur « Keychain » de <c>model.tscn</c> est dans
/// <c>nodes</c>. Valeurs écrites en dur, relevées dans les trois <c>vehicle.json</c> et <c>model.tscn</c>, jamais calculées par le code testé.
/// Fichier distinct de <c>FrontiereContratNatifScenarios.cs</c> (intouchable après le prompt 11) ; description JSON v1, champs ajoutés.
/// </summary>
public static unsafe partial class NativeHostScenarios
{
    private sealed record VehicleAddons(string Model, string[] Tires, string KeychainPath, Vector3 KeychainOrigin);

    private static readonly Dictionary<string, VehicleAddons> VehicleAddonsExpected = new()
    {
        ["porsche_992_gt3_cup"] = new("props/capybara_plush.glb",
            ["TireFrontLeft/tyre_dry_305_680_18_L", "TireFrontRight/tyre_dry_305_680_18_R", "TireRearLeft/tyre_dry_315_680_18_L", "TireRearRight/tyre_dry_315_680_18_R"],
            "Keychain", new Vector3(0.06f, 1.005f, -0.217f)),
        ["2024_porsche_992_gt3_r"] = new("props/capybara_plush.glb",
            ["GEO_TIRE_LF_12", "GEO_TIRE_RF_45", "GEO_TIRE_LR_23", "GEO_TIRE_RR_34"],
            "Asset/Keychain", new Vector3(0.0524f, 1.0245f, -0.3037f)),
        ["mercedes_amg_gt3"] = new("props/capybara_plush.glb",
            ["TireFrontLeft", "TireFrontRight", "TireRearLeft", "TireRearRight"],
            "Asset/Keychain", new Vector3(0f, 1.014f, -0.121f)),
    };

    /// <summary>« natif : description du véhicule : pneus déformés et porte-clés » : chaque voiture, JSON de l'export, description du Host et session.</summary>
    public static void VerifyVehicleDescriptionAddons()
    {
        var describeVehicle = (delegate* unmanaged[Cdecl]<byte*, byte*, Exports.RgBlob*, int>)&Exports.ContentDescribeVehicle;
        string root = GameHostScenarios.FindClientRoot();
        using Utf8 s = new();
        HostContent content = new DirectoryHostContent(root, Path.GetTempPath());
        string[] vehicles = [.. content.AsContentStore().ListDirectories("vehicles")];
        Require(VehicleAddonsExpected.Keys.All(vehicles.Contains), $"voitures à porte-clés absentes de vehicles/ : {string.Join(", ", VehicleAddonsExpected.Keys.Except(vehicles))}");
        foreach (string id in vehicles)
        {
            if (!VehicleAddonsExpected.TryGetValue(id, out VehicleAddons? want))
            {
                // Voiture sans porte-clés ni pneus déformés (monoplace) : les deux blocs sont publiés désactivés.
                VehicleSceneInfo bare = HostSceneDescriptions.Vehicle(content, id);
                Require(!bare.Keychain.Enabled && !bare.TireDeformation.Enabled, $"{id} : porte-clés et pneus déformés non déclarés, blocs désactivés attendus");
                using JsonDocument bareDoc = Describe(describeVehicle, s, root, id, out _);
                Require(!bareDoc.RootElement.GetProperty("keychain").GetProperty("enabled").GetBoolean()
                    && !bareDoc.RootElement.GetProperty("tireDeformation").GetProperty("enabled").GetBoolean(), $"{id} : JSON keychain et tireDeformation désactivés");
                Console.WriteLine($"    {id} : sans porte-clés ni pneus déformés (blocs désactivés)");
                continue;
            }
            string[] fields = ["frontLeft", "frontRight", "rearLeft", "rearRight"];
            using JsonDocument doc = Describe(describeVehicle, s, root, id, out _);
            JsonElement r = doc.RootElement;
            Require(r.GetProperty("version").GetInt32() == 1, $"{id} : version 1 attendue");

            JsonElement keychain = r.GetProperty("keychain");
            Require(!keychain.GetProperty("enabled").GetBoolean(), $"{id} : keychain.enabled (désactivé par le manifeste)");
            Require(!keychain.TryGetProperty("model", out JsonElement published) || published.ValueKind == JsonValueKind.Null, $"{id} : keychain.model publié désactivé");
            using (JsonDocument shipped = JsonDocument.Parse(content.ReadBytes($"vehicles/{id}/vehicle.json")))
                Require(shipped.RootElement.GetProperty("visual").GetProperty("keychain").GetProperty("model").GetString() == want!.Model, $"{id} : keychain.model du manifeste");

            JsonElement tires = r.GetProperty("tireDeformation");
            Require(tires.GetProperty("enabled").GetBoolean(), $"{id} : tireDeformation.enabled");
            JsonElement meshes = tires.GetProperty("tireMeshes");
            for (int i = 0; i < 4; i++)
                Require(meshes.GetProperty(fields[i]).GetString() == want.Tires[i], $"{id} : tireMeshes.{fields[i]} '{meshes.GetProperty(fields[i]).GetString()}'");

            // Pivot du marqueur « Keychain » : déjà dans nodes (transformation locale de model.tscn, repère Godot du parent, mètres).
            JsonElement marker = r.GetProperty("nodes").EnumerateArray().Single(n => n.GetProperty("path").GetString() == want.KeychainPath);
            Require(marker.GetProperty("placed").GetBoolean(), $"{id} : marqueur {want.KeychainPath} placé");
            RequireVec(marker.GetProperty("origin"), want.KeychainOrigin, $"{id} : marqueur {want.KeychainPath} origin");

            // Description du Host : mêmes valeurs que le JSON.
            VehicleSceneInfo scene = HostSceneDescriptions.Vehicle(content, id);
            Require(!scene.Keychain.Enabled && scene.Keychain.Model is null, $"{id} : VehicleSceneInfo.Keychain");
            Require(scene.TireDeformation.Enabled && scene.TireDeformation.TireMeshes!.SequenceEqual(want.Tires), $"{id} : VehicleSceneInfo.TireDeformation");
            Console.WriteLine($"    {id} : peluche {want.Model}, pneus {want.Tires[0]}.., marqueur {want.KeychainPath} {want.KeychainOrigin}");
        }

        // Session : la description publiée égale les blocs que Godot lit (VehicleVisualInfo.Keychain et TireDeformation).
        using UserScope scope = new();
        using Utf8 o = new();
        RgHostOptions options = Make(o, root, scope.Sub("user"), VehicleId, StageId);
        NativeHost host = NativeHost.Create(options.ToManaged());
        try
        {
            VehicleInfo vehicle = host.Host.Info.Vehicle;
            VehicleSceneInfo? scene = vehicle.Scene;
            KeychainInfo? keychain = vehicle.Visual.Keychain;
            TireDeformationInfo? tires = vehicle.Visual.TireDeformation;
            Require(scene is not null && tires is not null, "session : description et blocs visuels attendus");
            Require(!scene!.Keychain.Enabled && keychain is null, "session : peluche désactivée, ni description ni VehicleVisualInfo.Keychain");
            Require(scene!.TireDeformation.Enabled && scene.TireDeformation.TireMeshes!.SequenceEqual(tires!.TireMeshes), "session : tireMeshes égaux à VehicleVisualInfo.TireDeformation");
        }
        finally { host.Dispose(); }
    }
}
