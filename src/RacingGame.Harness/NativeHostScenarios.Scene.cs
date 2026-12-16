using RacingGame.Physics;
using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

public static unsafe partial class NativeHostScenarios
{
    private static JsonDocument Describe(delegate* unmanaged[Cdecl]<byte*, byte*, Exports.RgBlob*, int> export, Utf8 s, string root, string id, out byte[] raw)
    {
        Exports.RgBlob blob = default;
        int code = export(s.Of(root), s.Of(id), &blob);
        Require(code == 0 && blob.Data != null && blob.Length > 0, $"description '{id}' : code {code} {LastError()}");
        raw = new ReadOnlySpan<byte>(blob.Data, blob.Length).ToArray();
        var free = (delegate* unmanaged[Cdecl]<Exports.RgBlob*, void>)&Exports.ContentFree;
        free(&blob);
        Require(blob.Data == null && blob.Length == 0, "rg_content_free : blob remis à zéro attendu");
        free(&blob);
        free(null);
        return JsonDocument.Parse(raw);
    }

    private static void RequireVec(JsonElement array, Vector3 expected, string name)
    {
        Require(array.GetArrayLength() == 3, $"{name} : 3 composantes attendues");
        RequireBits(array[0].GetSingle(), expected.X, name + ".x");
        RequireBits(array[1].GetSingle(), expected.Y, name + ".y");
        RequireBits(array[2].GetSingle(), expected.Z, name + ".z");
    }

    /// <summary>Exports de description : JSON de Sebring et de la Porsche 992 Cup relus et comparés aux descriptions du cœur, libération, erreurs, œil et pivot du bloc visuel.</summary>
    public static void VerifySceneDescription()
    {
        var describeStage = (delegate* unmanaged[Cdecl]<byte*, byte*, Exports.RgBlob*, int>)&Exports.ContentDescribeStage;
        var describeVehicle = (delegate* unmanaged[Cdecl]<byte*, byte*, Exports.RgBlob*, int>)&Exports.ContentDescribeVehicle;
        string root = GameHostScenarios.FindClientRoot();
        using Utf8 s = new();
        HostContent content = new DirectoryHostContent(root, Path.GetTempPath());
        IContentStore store = content.AsContentStore();

        // Spéciale : Sebring.
        StageSceneDescription stage = StageSceneDescription.Describe(store, "sebring");
        using (JsonDocument doc = Describe(describeStage, s, root, "sebring", out byte[] raw))
        {
            Require(raw.Length < 2 || raw[0] != 0xEF, "JSON sans BOM attendu");
            JsonElement r = doc.RootElement;
            Require(r.GetProperty("version").GetInt32() == 1, "version 1 attendue");
            JsonElement families = r.GetProperty("families");
            Require(families.EnumerateObject().Count() == stage.Families.Count, "nombre de familles");
            foreach ((string material, SurfaceFamily family) in stage.Families)
                Require(families.GetProperty(material).GetString() == family.ToString().ToLowerInvariant(), $"famille de {material}");
            JsonElement look = r.GetProperty("look");
            Require(look.GetProperty("contactShadows").GetSingle() == stage.Look.ContactShadows, "look.contactShadows");
            JsonElement render = look.GetProperty("render");
            Require(render.EnumerateObject().Count() == stage.Look.RenderByEngine.Count && stage.Look.RenderByEngine.Count == 2, "look.render : un bloc par moteur");
            foreach ((string engine, RenderLookSettings expected) in stage.Look.RenderByEngine)
            {
                JsonElement block = render.GetProperty(engine);
                RequireBits(block.GetProperty("exposureEv").GetSingle(), expected.ExposureEv!.Value, $"look.render.{engine}.exposureEv");
                RequireBits(block.GetProperty("skyLuminance").GetSingle(), expected.SkyLuminance!.Value, $"look.render.{engine}.skyLuminance");
                RequireBits(block.GetProperty("toneSlope").GetSingle(), expected.ToneSlope!.Value, $"look.render.{engine}.toneSlope");
                RequireBits(block.GetProperty("toneToe").GetSingle(), expected.ToneToe!.Value, $"look.render.{engine}.toneToe");
                RequireBits(block.GetProperty("contrast").GetSingle(), expected.Contrast!.Value, $"look.render.{engine}.contrast");
                RequireBits(block.GetProperty("shadowContrast").GetSingle(), expected.ShadowContrast!.Value, $"look.render.{engine}.shadowContrast");
                RequireBits(block.GetProperty("vignette").GetSingle(), expected.Vignette!.Value, $"look.render.{engine}.vignette");
            }
            Require(render.GetProperty("unreal").GetProperty("skyLuminance").GetSingle() == 2.5f, "look.render.unreal.skyLuminance = 2,5");
            Require(r.GetProperty("underpasses").GetArrayLength() == stage.Underpasses.Count, "passages couverts");
            for (int i = 0; i < stage.Underpasses.Count; i++)
            {
                JsonElement u = r.GetProperty("underpasses")[i];
                RequireVec(u.GetProperty("center"), stage.Underpasses[i].CenterMeters, $"underpass {i} center");
                RequireBits(u.GetProperty("station").GetSingle(), stage.Underpasses[i].Station, $"underpass {i} station");
            }
            JsonElement grass = r.GetProperty("grass");
            RequireBits(grass.GetProperty("chunkMeters").GetSingle(), stage.Grass.ChunkMeters, "grass.chunkMeters");
            RequireBits(grass.GetProperty("radiusMeters").GetSingle(), stage.Grass.RadiusMeters, "grass.radiusMeters");
            Require(grass.GetProperty("densityByDistance").GetArrayLength() == SceneConstants.GrassDensitySamples, "grass.densityByDistance");
            Require(grass.GetProperty("coverProbes").GetArrayLength() == stage.Grass.CoverProbes().Length, "grass.coverProbes");
            Require(r.GetProperty("plants").GetArrayLength() == stage.Plants.Count && stage.Plants.Count > 0, "plantes");
            JsonElement plants = r.GetProperty("plants");
            foreach (int i in new[] { 0, stage.Plants.Count / 2, stage.Plants.Count - 1 })
            {
                PlantInstance p = stage.Plants[i];
                Require(plants[i].GetProperty("species").GetString() == p.Species && plants[i].GetProperty("variant").GetInt32() == p.Variant, $"plante {i}");
                RequireVec(plants[i].GetProperty("position"), p.PositionMeters, $"plante {i}");
                RequireBits(plants[i].GetProperty("yawRad").GetSingle(), p.YawRad, $"plante {i} yaw");
            }
            JsonElement trackside = r.GetProperty("trackside");
            Require(trackside.GetArrayLength() == stage.Trackside.Count && stage.Trackside.Count > 0, "bord de piste");
            foreach (int i in new[] { 0, stage.Trackside.Count / 2, stage.Trackside.Count - 1 })
            {
                TracksideInstance t = stage.Trackside[i];
                Require(trackside[i].GetProperty("asset").GetString() == t.Asset && trackside[i].GetProperty("cell").GetInt32() == t.Cell, $"bord de piste {i}");
                RequireVec(trackside[i].GetProperty("position"), t.PositionMeters, $"bord de piste {i}");
                RequireVec(trackside[i].GetProperty("scaleXyz"), t.ScaleXyz, $"bord de piste {i} échelle");
                RequireVec(trackside[i].GetProperty("tint"), t.Tint, $"bord de piste {i} teinte");
            }
            JsonElement ribbons = r.GetProperty("ribbons");
            Require(ribbons.GetArrayLength() == stage.Ribbons.Count, "rubans");
            for (int i = 0; i < stage.Ribbons.Count; i++)
            {
                Require(ribbons[i].GetProperty("kind").GetInt32() == (int)stage.Ribbons[i].Kind, $"ruban {i} kind");
                Require(ribbons[i].GetProperty("points").GetArrayLength() == stage.Ribbons[i].PointsMeters.Length, $"ruban {i} points");
                Require((stage.Ribbons[i].Road is null) == (ribbons[i].GetProperty("road").ValueKind == JsonValueKind.Null), $"ruban {i} road");
            }
            Require(r.GetProperty("replacedMaterials").GetArrayLength() == stage.ReplacedMaterials.Count, "matériaux remplacés");
            // Classement par nom (sol, herbe, feuillage) : JSON égal à la description, sans doublon, herbe et feuillage non vides à Sebring.
            foreach ((string key, IReadOnlyList<string> want) in new[] { ("soilMaterials", stage.MaterialClasses.Soil), ("grassMaterials", stage.MaterialClasses.Grass), ("foliageMaterials", stage.MaterialClasses.Foliage) })
            {
                string[] got = [.. r.GetProperty(key).EnumerateArray().Select(e => e.GetString() ?? "")];
                Require(got.SequenceEqual(want) && got.Distinct().Count() == got.Length, $"classement {key}");
            }
            Require(stage.MaterialClasses.Grass.Count > 0 && stage.MaterialClasses.Foliage.Count > 0, "herbe et feuillage de Sebring classés");
            Console.WriteLine($"    classement : {stage.MaterialClasses.Soil.Count} sol, {stage.MaterialClasses.Grass.Count} herbe, {stage.MaterialClasses.Foliage.Count} feuillage");
            Console.WriteLine($"    spéciale sebring : {raw.Length} octets, {families.EnumerateObject().Count()} familles, {stage.Plants.Count} plantes, " +
                $"{stage.Trackside.Count} objets de bord de piste, {stage.Ribbons.Count} rubans");
        }

        // Véhicule : Porsche 992 Cup.
        VehicleSceneDescription vehicle = VehicleSceneDescription.Describe(store, VehicleId);
        using (JsonDocument doc = Describe(describeVehicle, s, root, VehicleId, out byte[] raw))
        {
            JsonElement r = doc.RootElement;
            Require(r.GetProperty("version").GetInt32() == 1, "version 1 attendue (véhicule)");
            RequireVec(r.GetProperty("driverEye"), vehicle.DriverEyeMeters, "driverEye");
            RequireVec(r.GetProperty("steeringPivot"), vehicle.SteeringPivotMeters, "steeringPivot");
            Require(r.GetProperty("wheelNodes").GetArrayLength() == vehicle.WheelNodes.Count, "nœuds de roue");
            Require(r.GetProperty("groups").GetArrayLength() == vehicle.Groups.Count, "groupes");
            JsonElement roles = r.GetProperty("paintRoles");
            Require(roles.EnumerateObject().Count() == vehicle.PaintRoles.Count, "rôles de matériaux");
            foreach ((string role, string[] names) in vehicle.PaintRoles)
                Require(roles.GetProperty(role).EnumerateArray().Select(e => e.GetString()).SequenceEqual(names), $"rôle {role}");
            // Ajouts du prompt 07 : dimensions cibles, groupe de volant, nœuds de model.tscn sans changement de repère.
            RequireVec(r.GetProperty("targetDimensions"), vehicle.TargetDimensionsMeters, "targetDimensions");
            Require(r.GetProperty("steeringWheelGroup").GetString() == vehicle.SteeringWheelGroupPath, "groupe de volant");
            JsonElement nodes = r.GetProperty("nodes");
            Require(nodes.GetArrayLength() == vehicle.Nodes.Count && vehicle.Nodes.Count > 0, "nombre de nœuds");
            for (int i = 0; i < vehicle.Nodes.Count; i++)
            {
                JsonElement n = nodes[i];
                RacingGame.Frontend.Scene.VehicleNode want = vehicle.Nodes[i];
                Require(n.GetProperty("path").GetString() == want.Path && n.GetProperty("placed").GetBoolean() == want.Placed, $"nœud {i} {want.Path}");
                RequireVec(n.GetProperty("x"), want.AxisX, $"nœud {want.Path} x");
                RequireVec(n.GetProperty("y"), want.AxisY, $"nœud {want.Path} y");
                RequireVec(n.GetProperty("z"), want.AxisZ, $"nœud {want.Path} z");
                RequireVec(n.GetProperty("origin"), want.Origin, $"nœud {want.Path} origin");
            }
            Console.WriteLine($"    véhicule {VehicleId} : {raw.Length} octets, {vehicle.PaintRoles.Count} rôles de matériaux");
        }

        // Erreurs : arguments nuls, identifiant inconnu ; la sortie reste vide.
        Exports.RgBlob none = default;
        Require(describeStage(null, s.Of("sebring"), &none) == -1 && describeStage(s.Of(root), null, &none) == -1 && describeStage(s.Of(root), s.Of("sebring"), null) == -1,
            "arguments nuls : -1 attendu");
        Require(describeVehicle(s.Of(root), s.Of("n_existe_pas"), &none) < 0 && none.Data == null && none.Length == 0, "véhicule inconnu : erreur et blob vide attendus");
        Require(LastError().Length > 0, "rg_last_error vide après erreur");

        // Bloc visuel : œil et pivot en mètres, axes du moteur.
        VehicleSceneInfo scene = HostSceneDescriptions.Vehicle(content, VehicleId);
        foreach ((HostEngine engine, EngineAxes axes) in new[] { (HostEngine.Godot, EngineAxes.Godot), (HostEngine.Unreal, EngineAxes.Unreal), (HostEngine.Unity, EngineAxes.Unity) })
        {
            EngineCoordinates c = new(axes);
            using UserScope scope = new();
            using Utf8 o = new();
            RgHostOptions options = Make(o, root, scope.Sub("user"), VehicleId, StageId);
            options.Engine = (byte)engine;
            NativeHost host = NativeHost.Create(options.ToManaged());
            try
            {
                // Chemin réel : rg_host_vehicle_visual rend les valeurs que l'hôte a mises dans le repère du moteur.
                RgVehicleVisualInfo* info = host.VehicleVisual(0);
                Vector3 eye = c.Direction(scene.DriverEyeMeters), pivot = c.Direction(scene.SteeringPivotMeters);
                for (int i = 0; i < 3; i++)
                {
                    RequireBits(info->DriverEyeM[i], eye[i], $"driver_eye_m[{i}] {axes}");
                    RequireBits(info->SteeringPivotM[i], pivot[i], $"steering_pivot_m[{i}] {axes}");
                }
                using VehicleVisualBlock empty = VehicleVisualBlock.Build(host.Host.Info.Vehicle.Visual, host.Host.Info.Vehicle.Dynamics);
                Require(empty.Info->DriverEyeM[0] == 0 && empty.Info->SteeringPivotM[2] == 0, "sans description : zéros attendus");
            }
            finally { host.Dispose(); }
        }
        Console.WriteLine($"    bloc visuel : œil ({scene.DriverEyeMeters.X:F3}, {scene.DriverEyeMeters.Y:F3}, {scene.DriverEyeMeters.Z:F3}) m ISO, trois repères moteur égaux au bit près");
    }
}
