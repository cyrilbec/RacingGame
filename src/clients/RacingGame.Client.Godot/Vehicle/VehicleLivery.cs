using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Livrée choisie (<c>VehicleSceneInfo.Liveries</c>, publiée par l'hôte) : remplace la texture de base du matériau désigné sur cette instance du
/// modèle, sans toucher aux ressources partagées du modèle importé. La livrée par défaut est celle du modèle : rien n'est chargé.
/// </summary>
internal static class VehicleLivery
{
    /// <summary>Surcharge, surface par surface, les matériaux de <paramref name="model"/> dont le nom est celui de la livrée. Renvoie le nombre de surfaces changées.</summary>
    public static int Apply(Node3D model, VehicleLiveriesSceneInfo? liveries)
    {
        if (liveries is null || liveries.Selected == liveries.Default) return 0;
        LiverySceneInfo item = default;
        bool found = false;
        foreach (LiverySceneInfo candidate in liveries.Items)
            if (candidate.Id == liveries.Selected) { item = candidate; found = true; break; }
        if (!found) return 0;
        string path = GodotContentStore.ResPath(item.Texture);
        if (!ResourceLoader.Exists(path) || ResourceLoader.Load<Texture2D>(path) is not { } texture)
        {
            GD.PushWarning($"Livrée '{liveries.Selected}' : texture '{path}' introuvable, livrée du modèle conservée.");
            return 0;
        }

        Dictionary<Material, BaseMaterial3D> copies = [];
        int changed = 0;
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (instance.GetActiveMaterial(surface) is not BaseMaterial3D source || source.ResourceName != liveries.Material) continue;
                if (!copies.TryGetValue(source, out BaseMaterial3D? copy))
                {
                    copy = (BaseMaterial3D)source.Duplicate();
                    copy.AlbedoTexture = texture;
                    copies[source] = copy;
                }
                instance.SetSurfaceOverrideMaterial(surface, copy);
                changed++;
            }
        }

        if (changed == 0) GD.PushWarning($"Livrée '{liveries.Selected}' : aucun matériau '{liveries.Material}' dans le modèle.");
        return changed;
    }
}
