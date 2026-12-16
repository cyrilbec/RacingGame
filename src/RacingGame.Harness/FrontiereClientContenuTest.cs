using RacingGame.Physics;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Host;

namespace RacingGame.Harness;

/// <summary>
/// Contenu de test des sessions factices (jamais dans <c>content/</c>) : le dossier <c>content/</c> du dépôt, plus des véhicules
/// décrits par un fichier de <c>testdata/vehicules/</c>. Le véhicule <c>x</c> est le manifeste de la voiture du dépôt <see cref="BaseVehicle"/>,
/// fusionné avec <c>x.patch.json</c> ; ses autres fichiers (modèle, audio) sont ceux de la voiture de base. La voiture de base et ses dérivées
/// réactivent la peluche (désactivée par le manifeste livré), pour que les champs <c>Keychain</c> de la vue restent vérifiés.
/// </summary>
public sealed class TestVehicleContent : HostContent
{
    public const string BaseVehicle = "2024_porsche_992_gt3_r";
    private const string Root = "vehicles/";

    private readonly DirectoryHostContent _inner;
    private readonly string _testData;
    private readonly string[] _vehicles;

    public TestVehicleContent(string clientRoot, string userData)
    {
        _inner = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot);
        _testData = Path.Combine(Path.GetDirectoryName(clientRoot)!, "src", "RacingGame.Physics.Headless", "testdata", "vehicules");
        _vehicles = [.. Directory.GetFiles(_testData, "*.patch.json").Select(f => Path.GetFileName(f)[..^".patch.json".Length]).Order(StringComparer.Ordinal)];
    }

    public override HostEngine Engine => _inner.Engine;
    public override string UserDataDirectory => _inner.UserDataDirectory;

    /// <summary>Chemin du fichier de la voiture de base qui tient lieu de <paramref name="path"/> ; null hors des véhicules de test.</summary>
    private string? Redirect(string path, out string vehicle)
    {
        vehicle = "";
        if (!path.StartsWith(Root, StringComparison.Ordinal)) return null;
        int slash = path.IndexOf('/', Root.Length);
        string id = slash < 0 ? path[Root.Length..] : path[Root.Length..slash];
        if (!_vehicles.Contains(id)) return null;
        vehicle = id;
        return slash < 0 ? Root + BaseVehicle : Root + BaseVehicle + path[slash..];
    }

    public override bool Exists(string path) => Redirect(path, out _) is { } real ? _inner.Exists(real) : _inner.Exists(path);

    public override byte[] ReadBytes(string path)
    {
        if (Redirect(path, out string vehicle) is not { } real)
            return path == Root + BaseVehicle + "/vehicle.json" ? WithKeychain(JsonNode.Parse(_inner.ReadBytes(path))!) : _inner.ReadBytes(path);
        return path.EndsWith("/vehicle.json", StringComparison.Ordinal) ? Patched(vehicle, real) : _inner.ReadBytes(real);
    }

    public override IReadOnlyList<string> ListDirectories(string path)
    {
        IReadOnlyList<string> names = _inner.ListDirectories(path);
        return path.TrimEnd('/') + "/" == Root ? [.. names.Concat(_vehicles).Order(StringComparer.Ordinal)] : names;
    }

    public override bool TryGetDiskPath(string path, out string diskPath) =>
        _inner.TryGetDiskPath(Redirect(path, out _) ?? path, out diskPath);

    private byte[] Patched(string vehicle, string baseManifest)
    {
        JsonNode manifest = JsonNode.Parse(_inner.ReadBytes(baseManifest))!;
        JsonObject patch = JsonNode.Parse(File.ReadAllBytes(Path.Combine(_testData, vehicle + ".patch.json")))!.AsObject();
        patch.Remove("_commentaire");
        Merge(manifest.AsObject(), patch);
        return WithKeychain(manifest);
    }

    private static byte[] WithKeychain(JsonNode manifest)
    {
        manifest["visual"]!["keychain"]!["enabled"] = true;
        return JsonSerializer.SerializeToUtf8Bytes(manifest);
    }

    private static void Merge(JsonObject target, JsonObject patch)
    {
        foreach ((string key, JsonNode? value) in patch.ToArray())
        {
            patch.Remove(key);
            if (value is JsonObject child && target[key] is JsonObject existing) Merge(existing, child);
            else target[key] = value;
        }
    }
}
