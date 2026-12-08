using System.Globalization;
using System.Text;

namespace RacingGame.Host;

/// <summary>Réglages graphiques fins : groupe, libellé, choix, moteur concerné et valeurs de préréglage tenues par l'hôte.</summary>
internal static class RenderSettingTable
{
    private sealed record Row(string Group, string Label, IReadOnlyList<OptionChoice> Choices);

    private const string Image = "render-image", Light = "render-light", World = "render-world";

    // Rang = valeur de HostRenderSetting ; les rangs 24 à 35 (plan 85) peuvent manquer.
    private static readonly IReadOnlyDictionary<int, Row> Rows = Build(
    [
        new(Image, "Échelle de rendu", Format("{0} %", 50, 59, 67, 77, 85, 100)),
        new(Light, "Qualité des ombres", Levels("Bas", "Moyen", "Haut", "Ultra")),
        new(Light, "Éclairage global", Levels("Coupé", "Bas", "Haut", "Ultra")),
        new(Light, "Qualité des reflets", Levels("Bas", "Moyen", "Haut", "Ultra")),
        new(World, "Distance de la végétation", Format("{0} % du préréglage", 50, 75, 100, 150, 200)),
        new(World, "Densité de l'herbe", Format("{0} % du préréglage", 0, 25, 50, 75, 100)),
        new(World, "Densité des particules", Format("{0} %", 25, 50, 100, 150)),
        new(Image, "Limite d'images", [new("0", "Aucune"), .. Format("{0} i/s", 30, 60, 90, 120, 144, 165, 240)]),
        new(Image, "Synchronisation verticale", Levels("Coupée", "Active")),
        new(Light, "Distance des ombres", Format("{0} m", 150, 200, 325, 500, 800)),
        new(Image, "Mise à l'échelle", Levels("Bilinéaire", "FSR 1", "FSR 2")),
        new(Image, "Anticrénelage", Levels("Aucun", "FXAA", "SMAA", "MSAA 2x", "MSAA 4x", "TAA")),
        new(Image, "Anticrénelage", [new("0", "Aucun"), new("1", "FXAA"), new("2", "TAA"), new("4", "TSR")]),
        new(Image, "DLSS (si présent)", Levels("Coupé", "Actif")),
        new(Image, "Génération d'images", [new("1", "Coupée"), new("2", "x2"), new("3", "x3"), new("4", "x4")]),
        new(Light, "Lancer de rayons matériel", Levels("Coupé", "Actif")),
        new(Light, "Ombres virtuelles", Levels("Coupées", "Actives")),
        new(Image, "Qualité des textures", Levels("Bas", "Moyen", "Haut", "Ultra")),
        new(Image, "Qualité du post-traitement", Levels("Bas", "Moyen", "Haut", "Ultra")),
        new(World, "Portée des gerbes", Format("{0} m", 40, 80, 120)),
        new(World, "Capacité des émetteurs", Format("{0} %", 50, 100, 200)),
        new(World, "Collision des grains et mottes", Levels("Aucune", "Simple", "Complète")),
        new(World, "Éclairage des poussières et débris", Levels("Coupé", "Actif")),
        new(World, "Fondu de proximité des particules", Levels("Coupé", "Actif")),
        new(Light, "Débruitage DLSS des rayons", Levels("Coupé", "Actif")),
        new(Light, "Éclairage des reflets", Levels("Cache de surface", "Reflets réels", "Éclairage réel complet")),
        new(Light, "Rebonds des reflets", Format("{0}", 1, 2, 4)),
        new(Light, "Reflets des vitrages", Levels("Coupés", "Actifs")),
        new(Image, "Étalonnage", Levels("Neutre", "Diffusion", "Film")),
        new(Image, "Effets d'objectif", Levels("Coupés", "Discrets", "Marqués")),
        new(Image, "Halo lumineux", Levels("Standard", "Convolution")),
        new(Image, "Profondeur de champ", Levels("Coupée", "Ralentis", "Ralentis et vue intérieure")),
        new(Light, "Qualité du brouillard volumétrique", Levels("Bas", "Moyen", "Haut", "Ultra")),
        new(Light, "Rayons de soleil", Levels("Coupés", "Actifs")),
        new(World, "Air chaud des échappements", Levels("Coupé", "Actif")),
        new(World, "Fumée volumétrique", Levels("Sprites", "Volumes")),
    ],
    [
        (HostRenderSetting.UnrealScannedSurfaces, new(World, "Matériaux scannés du sol", Levels("D'origine", "Scannés"))),
        (HostRenderSetting.UnrealTracksideScatter, new(World, "Cailloux et débris en bord de piste", Format("{0} %", 0, 50, 100, 150))),
        (HostRenderSetting.UnrealLeafTransmission, new(World, "Lumière à travers les feuilles", Levels("Coupée", "Active"))),
        (HostRenderSetting.GrassVariation, new(World, "Variation de l'herbe", Levels("Uniforme", "Variée"))),
        (HostRenderSetting.HeadlightShadows, new(Light, "Ombres des phares", Levels("Coupées", "Actives"))),
        (HostRenderSetting.OpponentLights, new(Light, "Lumières des adversaires", Format("{0}", 0, 4, 8, 16, 31))),
        (HostRenderSetting.TrackLights, new(Light, "Éclairage des circuits", Levels("Coupé", "Actif"))),
        (HostRenderSetting.PerfOverlay, new(Image, "Performances graphiques", Levels("Masquées", "Affichées"))),
        (HostRenderSetting.WallFoot, new(World, "Pied de mur", Levels("Coupé", "Activé"))),
        (HostRenderSetting.UnrealReflex, new(Image, "NVIDIA Reflex", Levels("Coupé", "Actif", "Actif + boost"))),
        (HostRenderSetting.UnrealDynamicResolution, new(Image, "Résolution dynamique", [new("0", "Coupée"), .. Format("{0} i/s", 60, 90, 120, 144, 180)])),
        (HostRenderSetting.UnrealMegaLights, new(Light, "MegaLights", Levels("Coupé", "Actif"))),
        (HostRenderSetting.UnrealHdr, new(Image, "Sortie HDR", [new("0", "Coupée"), .. Format("{0} nits", 400, 600, 1000, 2000)])),
        (HostRenderSetting.SkyRealtime, new(Light, "Ciel en temps réel", Levels("Coupé", "Actif"))),
    ]);

    private static Dictionary<int, Row> Build(Row[] dense, (HostRenderSetting Setting, Row Row)[] sparse)
    {
        Dictionary<int, Row> rows = [];
        for (int i = 0; i < dense.Length; i++) rows[i] = dense[i];
        foreach ((HostRenderSetting setting, Row row) in sparse) rows[(int)setting] = row;
        return rows;
    }

    /// <summary>Effets sans équivalent hors de Godot.</summary>
    public static IReadOnlyList<HostRenderEffect> GodotOnlyEffects { get; } =
    [
        HostRenderEffect.AlphaHash, HostRenderEffect.Sdfgi, HostRenderEffect.RoadProbes, HostRenderEffect.SurfaceFamilies,
        HostRenderEffect.FarShadows, HostRenderEffect.Ssil, HostRenderEffect.WindImpostors, HostRenderEffect.Seasons,
    ];

    public static string Group(HostRenderSetting setting) => Rows[(int)setting].Group;

    public static string Label(HostRenderSetting setting) => Rows[(int)setting].Label;

    /// <summary>Choix proposés (identifiant = valeur en texte invariant), sans « Préréglage ».</summary>
    public static IReadOnlyList<OptionChoice> Choices(HostRenderSetting setting) => Rows[(int)setting].Choices;

    /// <summary><c>render.set.&lt;snake&gt;</c>, même découpage que les constantes C générées.</summary>
    public static string OptionId(HostRenderSetting setting)
    {
        string name = setting.ToString();
        StringBuilder id = new("render.set.");
        for (int i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i])) id.Append('_');
            id.Append(char.ToLowerInvariant(name[i]));
        }
        return id.ToString();
    }

    /// <summary>Le préfixe du nom réserve le réglage à un moteur.</summary>
    public static bool AppliesTo(HostRenderSetting setting, HostEngine engine)
    {
        string name = setting.ToString();
        if (name.StartsWith(nameof(HostEngine.Godot), StringComparison.Ordinal)) return engine == HostEngine.Godot;
        if (name.StartsWith(nameof(HostEngine.Unreal), StringComparison.Ordinal)) return engine == HostEngine.Unreal;
        return true;
    }

    public static bool IsAllowed(HostRenderSetting setting, int value) =>
        Enum.IsDefined(setting) && Rows[(int)setting].Choices.Any(c => c.Id == value.ToString(CultureInfo.InvariantCulture));

    public static bool AppliedByHost(HostRenderSetting setting) => setting is HostRenderSetting.ParticleDensity
        or HostRenderSetting.SprayRange or HostRenderSetting.EmitterCapacity or HostRenderSetting.ParticleLighting
        or HostRenderSetting.OpponentLights;

    /// <summary>
    /// Le choix enregistré, sinon la valeur du préréglage pour les réglages appliqués par l'hôte ; les autres restent à
    /// <see cref="HostRenderSettingValues.Auto"/> (préréglage tenu par le client).
    /// </summary>
    public static int Effective(HostRenderSetting setting, HostRenderQuality quality, int stored, HostEngine engine = HostEngine.Godot)
    {
        if (stored != HostRenderSettingValues.Auto) return stored;
        return setting switch
        {
            HostRenderSetting.ParticleDensity => quality switch
            {
                HostRenderQuality.Low => 25, HostRenderQuality.Medium => 50, HostRenderQuality.Ultra => 150, _ => 100,
            },
            HostRenderSetting.EmitterCapacity => quality switch { HostRenderQuality.Low => 50, HostRenderQuality.Ultra => 200, _ => 100 },
            HostRenderSetting.SprayRange => 80,
            HostRenderSetting.ParticleLighting => 1,
            // Valeurs de départ non mesurées (plan 89, revues au prompt 12).
            HostRenderSetting.OpponentLights => engine == HostEngine.Unreal ? 16 : 8,
            _ => HostRenderSettingValues.Auto,
        };
    }

    private static OptionChoice[] Format(string format, params int[] values) =>
        [.. values.Select(v => new OptionChoice(v.ToString(CultureInfo.InvariantCulture), string.Format(CultureInfo.InvariantCulture, format, v)))];

    // Valeurs 0, 1, 2... dans l'ordre des libellés.
    private static OptionChoice[] Levels(params string[] labels) =>
        [.. labels.Select((label, i) => new OptionChoice(i.ToString(CultureInfo.InvariantCulture), label))];
}
