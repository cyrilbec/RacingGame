using RacingGame.Physics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

public static partial class TireDeformationScenarios
{
    /// <summary><c>visual.tireDeformation</c> of the manifest: full block, unknown key, missing meshes, absent block, bounds.</summary>
    public static void Configuration(string porscheManifest)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(porscheManifest))!;
        VehicleTireDeformationConfiguration declared = Load(root.ToJsonString()).Visual.TireDeformation
            ?? throw new InvalidOperationException("le véhicule doit déclarer visual.tireDeformation");
        Require(declared.Enabled && declared.TireMeshes is { } meshes && new[] { meshes.FrontLeft, meshes.FrontRight, meshes.RearLeft, meshes.RearRight }
            .Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal).Count() == 4, "le véhicule doit nommer quatre pneus distincts");
        root["visual"]!.AsObject().Remove("tireDeformation");
        string absentText = root.ToJsonString();
        Require(Load(absentText).Visual.TireDeformation is null, "bloc absent : TireDeformation doit être null (fonction désactivée)");

        VehicleTireDeformationConfiguration full = Load(With(absentText, block => { })).Visual.TireDeformation!;
        Require(full.Enabled && full.TireMeshes?.FrontLeft == "GEO_TIRE_LF_12" && full.TireMeshes.RearRight == "GEO_TIRE_RR_12" &&
            full.RadialGain == 1f && full.LateralGain == 1f && full.LongitudinalGain == 1f && full.BulgeFactor == .6f &&
            full.InfluenceAngleDegrees == 70f && full.MaxDeflectionFraction == .45f && full.SmoothingSeconds == .015f,
            "le bloc minimal doit prendre les valeurs par défaut");
        TireDeformationVisualSettings settings = full.ToSettings();
        Require(settings.BulgeFactor == .6f && MathF.Abs(settings.InfluenceAngleRad - 70f * MathF.PI / 180f) < 1e-6f && settings.SmoothingSeconds == .015f,
            "ToSettings doit convertir l’angle en radians");

        VehicleTireDeformationConfiguration custom = Load(With(absentText, block =>
        {
            block["radialGain"] = 2; block["lateralGain"] = 0; block["longitudinalGain"] = 5; block["bulgeFactor"] = 3;
            block["influenceAngleDegrees"] = 120; block["maxDeflectionFraction"] = .9; block["smoothingSeconds"] = 0;
        })).Visual.TireDeformation!;
        Require(custom.RadialGain == 2f && custom.LateralGain == 0f && custom.LongitudinalGain == 5f && custom.BulgeFactor == 3f &&
            custom.InfluenceAngleDegrees == 120f && custom.MaxDeflectionFraction == .9f && custom.SmoothingSeconds == 0f, "les valeurs limites doivent être acceptées");
        Require(!Load(With(absentText, block => block["enabled"] = false)).Visual.TireDeformation!.Enabled, "enabled: false doit être lu");
        Require(Load(With(absentText, block => { block["enabled"] = false; block.Remove("tireMeshes"); })).Visual.TireDeformation is { Enabled: false },
            "enabled: false n’exige pas tireMeshes");

        try
        {
            Load(With(absentText, block => block["gainRadial"] = 1));
            throw new InvalidOperationException("une clé inconnue de visual.tireDeformation doit être refusée");
        }
        catch (System.Text.Json.JsonException)
        {
        }
        try
        {
            Load(With(absentText, block => block["tireMeshes"]!.AsObject()["middle"] = "GEO_TIRE"));
            throw new InvalidOperationException("une clé inconnue de tireMeshes doit être refusée");
        }
        catch (System.Text.Json.JsonException)
        {
        }
        Rejects(With(absentText, block => block.Remove("tireMeshes")), "tireMeshes");
        Rejects(With(absentText, block => block["tireMeshes"]!.AsObject().Remove("rearLeft")), "rearLeft");
        Rejects(With(absentText, block => block["tireMeshes"]!["frontRight"] = "Asset/../GEO"), "frontRight");
        Rejects(With(absentText, block => block["tireMeshes"]!["frontLeft"] = ""), "frontLeft");
        foreach ((string key, double value) in new (string, double)[]
                 { ("radialGain", -.1), ("radialGain", 5.1), ("lateralGain", -1), ("longitudinalGain", 6), ("bulgeFactor", -.5), ("bulgeFactor", 3.5),
                   ("influenceAngleDegrees", 9), ("influenceAngleDegrees", 121), ("maxDeflectionFraction", -.1), ("maxDeflectionFraction", .95),
                   ("smoothingSeconds", -.001), ("smoothingSeconds", .3) })
            Rejects(With(absentText, block => block[key] = value), key);
    }

    private static string With(string absentText, Action<JsonObject> change)
    {
        JsonNode root = JsonNode.Parse(absentText)!;
        JsonObject block = new()
        {
            ["tireMeshes"] = new JsonObject
            {
                ["frontLeft"] = "GEO_TIRE_LF_12", ["frontRight"] = "GEO_TIRE_RF_12", ["rearLeft"] = "GEO_TIRE_LR_12", ["rearRight"] = "GEO_TIRE_RR_12"
            }
        };
        root["visual"]!["tireDeformation"] = block;
        change(block);
        return root.ToJsonString();
    }

    private static void Rejects(string json, string field)
    {
        try
        {
            Load(json);
        }
        catch (InvalidDataException exception)
        {
            Require(exception.Message.Contains("visual.tireDeformation") && exception.Message.Contains(field),
                $"message d’erreur peu clair pour {field} : {exception.Message}");
            return;
        }
        throw new InvalidOperationException($"visual.tireDeformation : {field} invalide doit être rejeté");
    }

    private static VehiclePackageDefinition Load(string json)
    {
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(json));
        return VehicleConfigLoader.LoadPackage(stream);
    }
}
