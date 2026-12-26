using RacingGame.Frontend.Content;
using RacingGame.Frontend.Wildlife;

namespace RacingGame.Frontend.Scene;

/// <summary>Description statique d'une spéciale, lue une fois dans le contenu.</summary>
public sealed class StageSceneDescription
{
    public required IReadOnlyDictionary<string, SurfaceFamily> Families { get; init; }
    public required StageLookSettings Look { get; init; }
    public required IReadOnlyList<Underpass> Underpasses { get; init; }
    public required GrassLayout Grass { get; init; }
    public required IReadOnlyList<PlantInstance> Plants { get; init; }
    public required IReadOnlyList<TracksideInstance> Trackside { get; init; }
    public required IReadOnlyList<Ribbon> Ribbons { get; init; }

    /// <summary>Espèces d'oiseaux de la spéciale (<c>wildlife.json</c>) ; vide sans fichier.</summary>
    public IReadOnlyList<BirdSpecies> Birds { get; init; } = [];

    /// <summary>Matériaux de carte remplacés par les arbres 3D (<c>replacesMaterials</c> de <c>vegetation.json</c>).</summary>
    public required IReadOnlyList<string> ReplacedMaterials { get; init; }

    /// <summary>Texture de feuillage de chaque essence du registre commun <c>vegetation/species.json</c>.</summary>
    public IReadOnlyDictionary<string, string> SpeciesFoliage { get; init; } = new Dictionary<string, string>();

    /// <summary>Autres clés de <c>species.json</c> par essence (<see cref="SpeciesLook"/>).</summary>
    public IReadOnlyDictionary<string, SpeciesLook> SpeciesLooks { get; init; } = new Dictionary<string, SpeciesLook>();

    /// <summary>Scène visuelle de la spéciale, relative au contenu (<c>stage.json</c>, clé <c>visual</c>).</summary>
    public string VisualModel { get; init; } = "";

    /// <summary>Modèle de chaque objet de bord de piste posé (<c>trackside/assets.json</c>).</summary>
    public IReadOnlyDictionary<string, TracksideModel> TracksideModels { get; init; } = new Dictionary<string, TracksideModel>();

    /// <summary>Matériaux du GLB de la spéciale classés par nom en sol, herbe et feuillage (<see cref="MaterialClasses"/>).</summary>
    public MaterialClasses MaterialClasses { get; init; } = MaterialClasses.Empty;

    /// <summary>Aspect dans le vocabulaire générique (<c>materials_look.json</c> v2).</summary>
    public StageVocabulary Vocabulary { get; init; } = StageVocabulary.Empty;

    /// <summary>Rôles par nom (<see cref="StageRoles"/>).</summary>
    public StageRoles Roles { get; init; } = StageRoles.Empty;

    /// <summary>Valeurs de contenu (<see cref="StageValues"/>).</summary>
    public StageValues Values { get; init; } = StageValues.Empty;

    /// <summary>Altitude de la chaussée au pied des murs (<see cref="WallGroundGrid"/>) ; null sans route lisible.</summary>
    public WallGroundGrid? WallGround { get; init; }
    /// <summary>Éclairage de nuit (<c>night_lights.json</c>, plan 89) ; vide sans fichier.</summary>
    public NightLights NightLights { get; init; } = NightLights.Empty;

    /// <summary>Scène visuelle déclarée par <c>stage.json</c> (<c>visual</c>, p. ex. <c>sebring.glb</c>) ; à défaut <c>&lt;id&gt;.glb</c>.</summary>
    private static string VisualGlb(IContentStore store, string stageId, string dir)
    {
        try
        {
            return StageCatalog.VisualPath(stageId, StageCatalog.ReadPackage(store, stageId));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            return $"{dir}/{stageId}.glb";
        }
    }

    /// <summary>
    /// Aspect seul (<see cref="Look"/>, <see cref="Vocabulary"/>, <see cref="Values"/>, <see cref="Roles"/>, <see cref="Families"/>,
    /// <see cref="Underpasses"/>), sans relire le reste du contenu : aperçu d'un <c>materials_look.json</c> en cours de réglage.
    /// </summary>
    /// <exception cref="NotSupportedException">Autre version ou hors vocabulaire.</exception>
    internal static StageSceneDescription DescribeLook(IContentStore store, string stageId, GlbInfo? model)
    {
        SurfaceFamilyRules rules = SurfaceFamilyRules.Read(store, stageId);
        string[] materials = model is null ? [] : [.. model.MaterialNames().Distinct()];
        Dictionary<string, SurfaceFamily> families = [];
        foreach (string material in materials)
            if (rules.Classify(material) is { } family) families[material] = family;
        return new StageSceneDescription
        {
            Families = families,
            Look = StageLookSettings.Read(store, stageId),
            Underpasses = Underpass.Read(store, stageId),
            Grass = GrassLayout.Default, Plants = [], Trackside = [], Ribbons = [], ReplacedMaterials = [],
            Roles = model is null ? StageRoles.Empty : StageRoles.Read(store, stageId, model),
            Vocabulary = StageVocabulary.Read(store, stageId, materials, model is null ? [] : [.. model.MeshNodeNames()]),
            Values = StageValues.Read(store, stageId),
        };
    }

    /// <summary>Partie JSON du GLB de la spéciale ; null si absent ou illisible.</summary>
    internal static GlbInfo? ReadModel(IContentStore store, string stageId) =>
        GlbInfo.Read(store, VisualGlb(store, stageId, StageCatalog.PackageDirectory(stageId)));

    /// <summary>Lit tout le contenu de la spéciale. Familles : matériaux du GLB de la spéciale (<c>&lt;id&gt;.glb</c>) classés par les règles.</summary>
    /// <exception cref="NotSupportedException"><c>materials_look.json</c> d'une autre version ou hors vocabulaire.</exception>
    public static StageSceneDescription Describe(IContentStore store, string stageId)
    {
        SurfaceFamilyRules rules = SurfaceFamilyRules.Read(store, stageId);
        Dictionary<string, SurfaceFamily> families = [];
        string dir = StageCatalog.PackageDirectory(stageId);
        MaterialClasses classes = MaterialClasses.Empty;
        StageRoles roles = StageRoles.Empty;
        GlbInfo? model = GlbInfo.Read(store, VisualGlb(store, stageId, dir));
        StageVocabulary vocabulary = StageVocabulary.Read(store, stageId,
            model is null ? [] : [.. model.MaterialNames().Distinct()], model is null ? [] : [.. model.MeshNodeNames()]);
        if (model is { } glb)
        {
            string[] names = [.. glb.MaterialNames()];
            foreach (string material in names)
                if (rules.Classify(material) is { } family) families[material] = family;
            classes = MaterialClasses.Read(store, stageId, names);
            roles = StageRoles.Read(store, stageId, glb);
        }
        TracksideInstance[] trackside = TracksideLayout.Read(store, stageId);
        return new StageSceneDescription
        {
            VisualModel = VisualGlb(store, stageId, dir),
            TracksideModels = TracksideLayout.ReadModels(store, trackside.Select(t => t.Asset)),
            SpeciesLooks = VegetationLayout.ReadSpeciesLooks(store),
            Families = families,
            Look = StageLookSettings.Read(store, stageId),
            Underpasses = Underpass.Read(store, stageId),
            Grass = GrassLayout.Default,
            Plants = VegetationLayout.Read(store, stageId),
            Trackside = trackside,
            Ribbons = RibbonLayout.Read(store, stageId),
            Birds = WildlifeData.TryLoad(store, stageId)?.Species ?? [],
            ReplacedMaterials = VegetationLayout.ReadReplacedMaterials(store, stageId),
            MaterialClasses = classes,
            SpeciesFoliage = VegetationLayout.ReadSpeciesFoliage(store),
            Roles = roles,
            Vocabulary = vocabulary,
            Values = StageValues.Read(store, stageId),
            WallGround = WallGroundGrid.Read(store, stageId),
            NightLights = NightLights.Read(store, stageId, model is null ? [] : [.. model.MaterialNames().Distinct()]),
        };
    }
}
