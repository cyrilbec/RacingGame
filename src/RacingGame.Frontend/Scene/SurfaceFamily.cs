using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Famille de matériaux hors route. Mêmes noms et même ordre que Godot <c>Track/SurfaceFamilies.cs</c>.</summary>
public enum SurfaceFamily { Beton = 0, Metal = 1, Pneus = 2, Grillage = 3, Tole = 4, Toile = 5, Crepi = 6, Vitrage = 7, Vehicule = 8, Coque = 9 }

/// <summary>Règles de classement des matériaux d'un circuit (<c>materials_look.json</c>, clé <c>families</c>) : la première expression qui trouve le nom l'emporte.</summary>
public sealed class SurfaceFamilyRules
{
    public static SurfaceFamilyRules Read(IContentStore store, string stageId) => throw new NotImplementedException();

    /// <summary>Famille du matériau, ou null si aucune règle ne le retient (comme <c>SurfaceFamilies.Classify</c>).</summary>
    public SurfaceFamily? Classify(string materialName) => throw new NotImplementedException();
}
