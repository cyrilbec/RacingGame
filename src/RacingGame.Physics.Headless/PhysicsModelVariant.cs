using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Variante du pilote (plan 108, prompt 06) : pose le bloc <c>physicsModel</c> d'un fichier de <c>variants/</c> sur le manifeste de la
/// voiture de référence, sans toucher au manifeste livré. Le même contrôle se lance deux fois, sans puis avec
/// <c>RG_PHYSICS_MODEL=&lt;fichier&gt;</c> : c'est l'A/B reproductible. La variable ne vaut que pour la voiture de référence ; une autre voiture
/// reste historique.
/// </summary>
internal static class PhysicsModelVariant
{
    internal const string Variable = "RG_PHYSICS_MODEL";

    /// <summary>Configuration de <paramref name="manifestPath"/> avec le bloc de la variable, ou null (variable absente, autre voiture).</summary>
    internal static VehicleConfiguration? Load(string manifestPath, string referenceVehicle)
    {
        string? block = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrEmpty(block) || Path.GetFileName(Path.GetDirectoryName(manifestPath)) != referenceVehicle) return null;
        JsonNode manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
        manifest["physicsModel"] = JsonNode.Parse(File.ReadAllText(block));
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(manifest.ToJsonString()));
        return VehicleConfigLoader.LoadPackage(stream).Physics;
    }
}
