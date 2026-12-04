using Godot;

namespace RacingGame.Client.Godot.Vehicle;

internal static class VehiclePackageLoader
{
    /// <summary>Loads the model scene named by <c>SessionInfo.Vehicle.Visual.Model</c> (relative to the package folder of <paramref name="manifestPath"/>).</summary>
    public static PackedScene LoadScene(string manifestPath, string visualModel)
    {
        string modelPath = manifestPath.GetBaseDir().PathJoin(visualModel);
        if (ResourceLoader.Load(modelPath, nameof(PackedScene)) is not PackedScene model || !model.CanInstantiate())
            throw new InvalidDataException($"Cannot instantiate the vehicle model '{modelPath}'.");
        return model;
    }

    /// <summary>Baked ambient occlusion (<c>ao.res</c> next to the manifest), or null when absent (neutral occlusion).</summary>
    public static VehicleAoBake? LoadAo(string manifestPath)
    {
        string path = manifestPath.GetBaseDir().PathJoin("ao.res");
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<VehicleAoBake>(path) : null;
    }

    /// <summary>Reads <c>visual.materials</c> and <c>visual.paint</c> of the manifest (purely visual; null = no material converted). The client only sees the package, never the physics.</summary>
    public static (VehicleMaterialRoles Roles, VehiclePaintSettings Paint)? ReadSurfaceSettings(string manifestPath)
    {
        try
        {
            using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(global::Godot.FileAccess.GetFileAsString(manifestPath));
            if (!document.RootElement.TryGetProperty("visual", out System.Text.Json.JsonElement visual)
                || !visual.TryGetProperty("materials", out System.Text.Json.JsonElement materials)) return null;
            Dictionary<string, string[]> names = [];
            foreach (System.Text.Json.JsonProperty role in materials.EnumerateObject())
                names[role.Name] = [.. role.Value.EnumerateArray().Select(item => item.GetString() ?? "")];
            VehiclePaintSettings paint = VehiclePaintSettings.Default;
            if (visual.TryGetProperty("paint", out System.Text.Json.JsonElement block))
            {
                Vector3 flip = Vector3.One;
                if (block.TryGetProperty("flipColor", out System.Text.Json.JsonElement color) && color.GetArrayLength() == 3)
                    flip = new Vector3(color[0].GetSingle(), color[1].GetSingle(), color[2].GetSingle());
                paint = new VehiclePaintSettings(
                    block.TryGetProperty("flakeAmount", out System.Text.Json.JsonElement flake) ? flake.GetSingle() : paint.FlakeAmount, flip,
                    block.TryGetProperty("flipAmount", out System.Text.Json.JsonElement amount) ? amount.GetSingle() : 0f,
                    block.TryGetProperty("clearcoat", out System.Text.Json.JsonElement coat) ? coat.GetSingle() : 1f);
            }
            return (new VehicleMaterialRoles(names), paint);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"Vehicle surface settings of '{manifestPath}' ignored: {exception.Message}");
            return null;
        }
    }
}
