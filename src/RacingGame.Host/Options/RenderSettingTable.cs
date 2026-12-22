using System.Globalization;
using System.Text;

namespace RacingGame.Host;

/// <summary>Réglages graphiques fins : groupe, libellé, choix, moteur concerné et valeurs de préréglage tenues par l'hôte.</summary>
internal static class RenderSettingTable
{
    private sealed record Row(string Group, string Label, IReadOnlyList<OptionChoice> Choices);

    private const string Image = "render-image", Light = "render-light", World = "render-world", Mirrors = "render-mirrors";

    private static readonly IReadOnlyList<OptionChoice> MirrorEffects = Levels("Coupé", "Actif", "Comme la vue principale");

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
        (HostRenderSetting.TracksideScatter, new(World, "Cailloux et débris en bord de piste", Format("{0} %", 0, 50, 100, 150))),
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
        (HostRenderSetting.UnrealViewDistanceQuality, new(World, "Qualité de la distance d'affichage", Levels("Bas", "Moyen", "Haut", "Ultra"))),
        (HostRenderSetting.UnrealAntiAliasingQuality, new(Image, "Qualité de l'anticrénelage", Levels("Bas", "Moyen", "Haut", "Ultra"))),
        (HostRenderSetting.UnrealEffectsQuality, new(World, "Qualité des effets (moteur)", Levels("Bas", "Moyen", "Haut", "Ultra"))),
        (HostRenderSetting.UnrealFoliageQuality, new(World, "Qualité du feuillage", Levels("Bas", "Moyen", "Haut", "Ultra"))),
        (HostRenderSetting.UnrealShadingQuality, new(Light, "Qualité de l'ombrage", Levels("Bas", "Moyen", "Haut", "Ultra"))),
        (HostRenderSetting.UnrealLandscapeQuality, new(World, "Qualité du terrain", Levels("Bas", "Moyen", "Haut", "Ultra"))),
        (HostRenderSetting.UnrealLumenDetail, new(Light, "Finesse de l'éclairage Lumen", Format("{0} %", 100, 200))),
        (HostRenderSetting.UnrealReflectionMethod, new(Light, "Méthode des reflets", Levels("Écran", "Lumen"))),
        (HostRenderSetting.UnrealCloudDetail, new(World, "Finesse des nuages", Format("{0} %", 50, 75, 100, 200))),
        (HostRenderSetting.UnrealCloudShadowDetail, new(Light, "Finesse des ombres de nuages", Format("{0} %", 50, 75, 100))),
        (HostRenderSetting.UnrealHeatMirage, new(World, "Mirage sur la piste", Levels("Coupé", "Actif"))),
        (HostRenderSetting.UnrealVignette, new(Image, "Assombrissement des bords", Levels("Coupé", "Actif"))),
        (HostRenderSetting.UnrealMotionBlurAmount, new(Image, "Intensité du flou de mouvement", [new("0", "Nulle"), .. Format("{0} %", 20, 50)])),
        (HostRenderSetting.UnrealRainRipples, new(World, "Ondulations de pluie", Levels("Coupées", "Simples", "Doubles"))),
        (HostRenderSetting.UnrealRoadRainEffects, new(World, "Impacts et ruissellement sur la route", Levels("Coupés", "Actifs"))),
        (HostRenderSetting.UnrealRainDrops, new(World, "Gouttes de pluie", Format("{0}", 4000, 8000, 16000, 32000))),
        (HostRenderSetting.UnrealMistPuffs, new(World, "Bouffées de brume", Format("{0}", 128, 256, 512))),
        (HostRenderSetting.UnrealMirrorQuality, new(Mirrors, "Taille de base des images", Levels("Bas (central seul)", "Moyen", "Haut", "Ultra", "Adaptée à la glace"))),
        (HostRenderSetting.UnrealMaterialQuality, new(World, "Détail des matériaux du sol", Levels("Bas", "Moyen", "Haut", "Ultra"))),
        (HostRenderSetting.GodotMirrorRefresh, new(Mirrors, "Rafraîchissement", Levels("À tour de rôle", "À chaque image"))),
        (HostRenderSetting.GodotMirrorResolution, new(Mirrors, "Résolution des images", Format("{0} %", 50, 75, 100, 125, 150))),
        (HostRenderSetting.GodotMirrorDistance, new(Mirrors, "Distance d'affichage", Format("{0} m", 300, 600, 1200, 2500, 4000))),
        (HostRenderSetting.GodotMirrorSsao, new(Mirrors, "Occlusion ambiante (SSAO)", MirrorEffects)),
        (HostRenderSetting.GodotMirrorSsil, new(Mirrors, "Lumière indirecte écran (SSIL)", MirrorEffects)),
        (HostRenderSetting.GodotMirrorSsr, new(Mirrors, "Reflets écran (SSR)", MirrorEffects)),
        (HostRenderSetting.GodotMirrorSdfgi, new(Mirrors, "Éclairage global (SDFGI)", MirrorEffects)),
        (HostRenderSetting.GodotMirrorGlow, new(Mirrors, "Halo lumineux", MirrorEffects)),
        (HostRenderSetting.GodotMirrorVolumetricFog, new(Mirrors, "Brouillard volumétrique", MirrorEffects)),
        (HostRenderSetting.UnrealMirrorRefresh, new(Mirrors, "Rafraîchissement", Levels("À tour de rôle", "À chaque image"))),
        (HostRenderSetting.UnrealMirrorResolution, new(Mirrors, "Résolution des images", Format("{0} %", 50, 75, 100, 125, 150))),
        (HostRenderSetting.UnrealMirrorDistance, new(Mirrors, "Distance d'affichage", Format("{0} m", 300, 600, 1200, 2500, 4000))),
        (HostRenderSetting.UnrealMirrorSsao, new(Mirrors, "Occlusion ambiante (SSAO)", MirrorEffects)),
        (HostRenderSetting.UnrealMirrorReflections, new(Mirrors, "Reflets de la scène", Levels("Coupés", "Reflets écran (SSR)", "Comme la vue principale", "Lumen"))),
        (HostRenderSetting.UnrealMirrorGlobalIllumination, new(Mirrors, "Éclairage global (Lumen)", MirrorEffects)),
        (HostRenderSetting.UnrealMirrorGlow, new(Mirrors, "Halo lumineux", MirrorEffects)),
        (HostRenderSetting.UnrealMirrorVolumetricFog, new(Mirrors, "Brouillard volumétrique", MirrorEffects)),
        (HostRenderSetting.GodotBodyReflectionRefresh, new(Light, "Reflet de la carrosserie : rafraîchissement",
            [new("0", "Figé après le premier rendu"), new("1", "À chaque image"), new("2", "Une image sur 2"), new("4", "Une image sur 4"),
             new("6", "Une image sur 6")])),
        (HostRenderSetting.GodotBodyReflectionDistance, new(Light, "Reflet de la carrosserie : portée", Format("{0} m", 100, 150, 200, 300, 500))),
        (HostRenderSetting.GodotBodyReflectionDetail, new(Light, "Reflet de la carrosserie : géométrie",
            [new("1", "Fine"), new("2", "Légèrement simplifiée"), new("4", "Simplifiée"), new("8", "Très simplifiée")])),
        (HostRenderSetting.GodotVegetationSector, new(World, "Découpage des arbres",
            [new("0", "Aucun (circuit entier)"), .. Format("Secteurs de {0} m", 128, 256, 512)])),
        (HostRenderSetting.GodotOcclusionCulling, new(World, "Masquage des objets cachés", Levels("Coupé", "Actif"))),
        (HostRenderSetting.UnrealSmokePersistence, new(World, "Fumée des pneus : persistance", Format("{0} s", 2, 3, 5, 7, 10))),
        (HostRenderSetting.UnrealSmokeShading, new(World, "Fumée des pneus : éclairage", Levels("Sans relief", "Relief", "Relief et contre-jour"))),
        (HostRenderSetting.UnrealSmokeMotion, new(World, "Fumée des pneus : mouvement", Levels("Simple", "Tourbillons et vent", "Tourbillons, vent et sillage"))),
        (HostRenderSetting.UnrealSmokeEmission, new(World, "Fumée des pneus : densité d'émission", Format("× {0}", 1, 2, 3, 4))),
        (HostRenderSetting.UnrealSmokeDetail, new(World, "Fumée des pneus : texture", Levels("Fixe", "Animée", "Animée et fluide"))),
        (HostRenderSetting.UnrealTreeWindDistance, new(World, "Distance du vent dans les arbres", Format("{0} m", 40, 60, 80, 100, 120, 150, 180))),
        (HostRenderSetting.UnrealTreeShadowWind, new(Light, "Ombres des arbres dans le vent", Levels("Figées", "Animées"))),
        (HostRenderSetting.UnrealInstanceUpdate, new(World, "Mise à jour de la pluie, de la brume et des oiseaux", Levels("Complète", "Allégée"))),
        (HostRenderSetting.GodotShadowAtlasSize, new(Light, "Taille de la carte d'ombres", Format("{0} px", 2048, 4096, 8192))),
        (HostRenderSetting.GodotDlss, new(Image, "NVIDIA DLSS", Levels("Coupé", "DLAA (natif)", "Qualité", "Équilibré", "Performance", "Ultra performance"))),
        (HostRenderSetting.GodotReflex, new(Image, "NVIDIA Reflex", Levels("Coupé", "Actif", "Actif + boost"))),
        (HostRenderSetting.GodotFrameGeneration, new(Image, "Génération d'images", [new("1", "Coupée"), new("2", "x2"), new("3", "x3"), new("4", "x4")])),
        (HostRenderSetting.UnrealSharpness, new(Image, "Netteté", [new("0", "Coupée"), .. Format("{0} %", 25, 50, 75, 100)])),
        // Valeurs de r.NGX.DLSS.Preset (plugin DLSS 8.9) : 6 = F, 10 à 13 = J à M ; les autres reviennent au défaut.
        (HostRenderSetting.UnrealDlssModel, new(Image, "Modèle DLSS", [new("0", "Choix de NVIDIA"), new("6", "F : ancien (CNN)"),
            new("10", "J : transformer"), new("11", "K : transformer"), new("12", "L : transformer 2, le plus net"),
            new("13", "M : transformer 2, plus léger")])),
        (HostRenderSetting.GodotSceneryDetail, new(World, "Décor : finesse des modèles", Format("{0} %", 12, 25, 50, 100))),
        (HostRenderSetting.GodotSceneryDistance, new(World, "Décor : distance des petits objets",
            [new("0", "Illimitée"), .. Format("{0} m", 100, 200, 400, 800)])),
        (HostRenderSetting.MirrorCadence, new(Mirrors, "Cadence des rétroviseurs",
            [new("1", "À chaque image"), new("2", "Une image sur 2"), new("3", "Une image sur 3")])),
        (HostRenderSetting.MirrorContent, new(Mirrors, "Contenu des rétroviseurs", [new("0", "Tout le décor"), new("1", "Piste, voitures et grands volumes")])),
        (HostRenderSetting.MirrorShadows, new(Mirrors, "Ombres dans les rétroviseurs", Levels("Coupées", "Actives"))),
        (HostRenderSetting.StaticShadows, new(Light, "Ombres des objets fixes", Levels("Temps réel", "Précalculées si fournies"))),
        (HostRenderSetting.SunShadowCascades, new(Light, "Cascades des ombres du soleil", Format("{0}", 1, 2, 4))),
        (HostRenderSetting.SunShadowDistance, new(Light, "Distance des ombres du soleil", Format("{0} m", 80, 150, 200, 325, 500))),
        (HostRenderSetting.SceneryLevel, new(World, "Niveau du décor de bord de piste", Levels("Minimal", "Réduit", "Complet"))),
        (HostRenderSetting.TracksideDistance, new(World, "Petits objets de bord de piste : distance", Format("{0} m", 30, 60, 100, 150))),
        (HostRenderSetting.TracksideShadows, new(Light, "Ombres du bord de piste", [new("0", "Coupées"), new("1", "Proches seulement"), new("2", "Toutes")])),
        (HostRenderSetting.TracksideFarLimit, new(World, "Objets de bord de piste : limite d'affichage",
            [new("150", "150 m"), new("250", "250 m"), new("400", "400 m"), new("600", "600 m"), new("0", "Sans limite")])),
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

    /// <summary>L'hôte applique lui-même la valeur (planning ou publication) : aucun <c>case</c> dans les clients.</summary>
    public static bool AppliedByHost(HostRenderSetting setting) => setting is HostRenderSetting.ParticleDensity
        or HostRenderSetting.SprayRange or HostRenderSetting.EmitterCapacity or HostRenderSetting.ParticleLighting
        or HostRenderSetting.OpponentLights or HostRenderSetting.MirrorCadence or HostRenderSetting.GodotBodyReflectionRefresh
        or HostRenderSetting.SceneryLevel;

    /// <summary>
    /// L'hôte décide la valeur (préréglage de <see cref="Effective"/>) : ce qu'il applique lui-même et les réglages de la campagne
    /// perf-affichage (plan 128) que les clients appliquent tels qu'il les publie (<c>rg_host_render_setting_effective</c>).
    /// </summary>
    public static bool IsDecidedByHost(HostRenderSetting setting) => AppliedByHost(setting) || setting is HostRenderSetting.ResolutionScale
        or HostRenderSetting.GodotUpscaler or HostRenderSetting.FrameRateLimit or HostRenderSetting.GodotMirrorResolution
        or HostRenderSetting.UnrealMirrorResolution or HostRenderSetting.GodotBodyReflectionRefresh or HostRenderSetting.MirrorContent
        or HostRenderSetting.MirrorShadows or HostRenderSetting.StaticShadows or HostRenderSetting.SunShadowCascades
        or HostRenderSetting.SunShadowDistance or HostRenderSetting.TracksideFarLimit;

    /// <summary>
    /// Le choix enregistré, sinon la valeur du préréglage pour les réglages que l'hôte décide (<see cref="IsDecidedByHost"/>) ;
    /// les autres restent à <see cref="HostRenderSettingValues.Auto"/> (préréglage tenu par le client). Un réglage propre à
    /// l'autre moteur reste à <see cref="HostRenderSettingValues.Auto"/>.
    /// </summary>
    public static int Effective(HostRenderSetting setting, HostRenderQuality quality, int stored, HostEngine engine = HostEngine.Godot)
    {
        if (stored != HostRenderSettingValues.Auto) return stored;
        return IsDecidedByHost(setting) && AppliesTo(setting, engine) ? Preset(setting, quality, engine) : HostRenderSettingValues.Auto;
    }

    /// <summary>Table unique des préréglages décidés par l'hôte (Bas, Moyen, Haut, Ultra), par moteur quand il diffère.</summary>
    private static int Preset(HostRenderSetting setting, HostRenderQuality quality, HostEngine engine)
    {
        int level = (int)quality;
        int From(int low, int medium, int high, int ultra) => level switch { 0 => low, 1 => medium, 2 => high, _ => ultra };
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
            // Valeurs de départ du plan 128 (contrat-reglages.md), revues par la dernière mesure de chaque plan.
            HostRenderSetting.ResolutionScale => engine == HostEngine.Unreal ? From(50, 59, 67, 100) : From(50, 59, 67, 77),
            HostRenderSetting.GodotUpscaler => From(1, 2, 2, 2),
            HostRenderSetting.FrameRateLimit => From(60, 90, 120, 0),
            HostRenderSetting.GodotMirrorResolution or HostRenderSetting.UnrealMirrorResolution => From(50, 75, 75, 100),
            HostRenderSetting.GodotBodyReflectionRefresh => From(0, 6, 6, 2),
            HostRenderSetting.MirrorCadence => From(3, 2, 2, 1),
            HostRenderSetting.MirrorContent => From(1, 1, 1, 0),
            HostRenderSetting.MirrorShadows => From(0, 0, 0, 1),
            HostRenderSetting.StaticShadows => From(1, 1, 1, 0),
            HostRenderSetting.SunShadowCascades => From(2, 2, 2, 4),
            HostRenderSetting.SunShadowDistance => From(80, 150, 150, 325),
            // Complet pour toutes les qualités : le niveau ne change rien tant qu'il n'est pas choisi (SceneryLevels).
            HostRenderSetting.SceneryLevel => SceneryLevels.Complete,
            // Limite d'affichage du bord de piste (m), deux moteurs : 400 m (un pneu y fait environ 2 px sur 3440 px de large), sans limite en Ultra.
            HostRenderSetting.TracksideFarLimit => From(400, 400, 400, 0),
            _ => HostRenderSettingValues.Auto,
        };
    }

    /// <summary>
    /// Libellé de la valeur que « Auto » applique à cette qualité ; <c>null</c> si l'hôte ne la connaît pas. Affichage seul :
    /// copie des préréglages des clients (RacingRenderQuality.cpp, RacingLookOptics.cpp, RacingPerf.cpp pour Unreal), à
    /// reprendre quand ils changent. Les défauts des rétroviseurs viennent des réglages de leur rendu. Les défauts propres à Godot copient ceux de son client (RenderQualitySettings, VehicleMirrors).
    /// </summary>
    public static string? PresetLabel(HostRenderSetting setting, HostRenderQuality quality, HostEngine engine)
    {
        string id = PresetValue(setting, quality, engine).ToString(CultureInfo.InvariantCulture);
        return Rows[(int)setting].Choices.FirstOrDefault(c => c.Id == id)?.Label;
    }

    /// <summary>Valeur que « Auto » applique à cette qualité, <see cref="HostRenderSettingValues.Auto"/> si l'hôte ne la connaît pas.</summary>
    public static int PresetValue(HostRenderSetting setting, HostRenderQuality quality, HostEngine engine) =>
        IsDecidedByHost(setting) ? Effective(setting, quality, HostRenderSettingValues.Auto, engine)
        : engine == HostEngine.Unreal ? UnrealPreset(setting, quality) : setting switch
        {
            HostRenderSetting.GodotBodyReflectionDistance => quality == HostRenderQuality.Ultra ? 200 : 150,
            HostRenderSetting.GodotBodyReflectionDetail => quality == HostRenderQuality.Ultra ? 2 : 4,
            HostRenderSetting.GodotVegetationSector => 256,
            HostRenderSetting.GodotOcclusionCulling or HostRenderSetting.GodotReflex or HostRenderSetting.GodotFrameGeneration => 1,
            HostRenderSetting.GodotShadowAtlasSize => quality == HostRenderQuality.Ultra ? 8192 : 4096,
            HostRenderSetting.GodotMirrorDistance => 4000,
            HostRenderSetting.GodotDlss => 0,
            HostRenderSetting.GodotSceneryDetail => 100,
            HostRenderSetting.GodotSceneryDistance => 0,
            // Bord de piste sous Godot (TracksideField) : tous les petits objets de pied de mur ; distance Auto = paliers de détail d'origine.
            HostRenderSetting.TracksideScatter => 100,
            HostRenderSetting.TracksideShadows => 2,
            HostRenderSetting.GodotMirrorRefresh or HostRenderSetting.GodotMirrorSsao or HostRenderSetting.GodotMirrorSsil
                or HostRenderSetting.GodotMirrorSsr or HostRenderSetting.GodotMirrorSdfgi or HostRenderSetting.GodotMirrorGlow
                or HostRenderSetting.GodotMirrorVolumetricFog => 0,
            _ => HostRenderSettingValues.Auto,
        };

    private static int UnrealPreset(HostRenderSetting setting, HostRenderQuality quality)
    {
        int level = (int)quality;
        int From(int low, int medium, int high, int ultra) => level switch { 0 => low, 1 => medium, 2 => high, _ => ultra };
        return setting switch
        {
            // Scalabilité moteur : le niveau suit la qualité.
            HostRenderSetting.ShadowQuality or HostRenderSetting.GlobalIllumination or HostRenderSetting.ReflectionQuality
                or HostRenderSetting.UnrealTextureQuality or HostRenderSetting.UnrealPostProcessQuality
                or HostRenderSetting.VolumetricFogQuality or HostRenderSetting.UnrealViewDistanceQuality
                or HostRenderSetting.UnrealAntiAliasingQuality or HostRenderSetting.UnrealEffectsQuality
                or HostRenderSetting.UnrealFoliageQuality or HostRenderSetting.UnrealShadingQuality
                or HostRenderSetting.UnrealLandscapeQuality
                or HostRenderSetting.UnrealMaterialQuality => level,
            HostRenderSetting.UnrealMirrorQuality => 4,
            HostRenderSetting.UnrealMirrorDistance => 600,
            HostRenderSetting.UnrealMirrorRefresh or HostRenderSetting.UnrealMirrorSsao or HostRenderSetting.UnrealMirrorReflections
                or HostRenderSetting.UnrealMirrorGlobalIllumination or HostRenderSetting.UnrealMirrorGlow
                or HostRenderSetting.UnrealMirrorVolumetricFog => 0,
            HostRenderSetting.UnrealLumenDetail => 100,
            HostRenderSetting.UnrealReflectionMethod => From(0, 1, 1, 1),
            HostRenderSetting.UnrealCloudDetail => From(50, 75, 100, 100),
            HostRenderSetting.UnrealCloudShadowDetail => From(50, 75, 100, 100),
            HostRenderSetting.UnrealHeatMirage or HostRenderSetting.UnrealVignette
                or HostRenderSetting.UnrealRoadRainEffects => From(0, 0, 1, 1),
            HostRenderSetting.UnrealMotionBlurAmount => From(0, 0, 0, 20),
            HostRenderSetting.UnrealRainRipples => From(0, 1, 1, 2),
            HostRenderSetting.UnrealRainDrops => From(4000, 8000, 16000, 32000),
            HostRenderSetting.UnrealMistPuffs => From(128, 256, 512, 512),
            HostRenderSetting.VegetationDistance or HostRenderSetting.GrassDensity => 100,
            HostRenderSetting.PerfOverlay or HostRenderSetting.UnrealHdr => 0,
            HostRenderSetting.UnrealAntiAliasing => 4,
            HostRenderSetting.UnrealFrameGeneration or HostRenderSetting.UnrealDlss or HostRenderSetting.ColorLut
                or HostRenderSetting.ParticleSoftFade or HostRenderSetting.HeadlightShadows or HostRenderSetting.TrackLights
                or HostRenderSetting.WallFoot or HostRenderSetting.UnrealReflex or HostRenderSetting.SkyRealtime => 1,
            HostRenderSetting.ParticleCollision => 2,
            HostRenderSetting.UnrealHardwareRayTracing or HostRenderSetting.UnrealRayReconstruction
                or HostRenderSetting.UnrealTranslucentReflections or HostRenderSetting.UnrealBloomMethod
                or HostRenderSetting.ExhaustHaze
                or HostRenderSetting.UnrealMegaLights => From(0, 0, 1, 1),
            HostRenderSetting.UnrealVolumetricParticles => 0,
            HostRenderSetting.UnrealReflectionLighting => From(0, 0, 1, 1),
            HostRenderSetting.UnrealReflectionBounces => From(1, 1, 2, 2),
            HostRenderSetting.UnrealTreeWindDistance => From(60, 80, 80, 100),
            HostRenderSetting.UnrealTreeShadowWind or HostRenderSetting.UnrealSharpness or HostRenderSetting.UnrealDlssModel => 0,
            HostRenderSetting.UnrealInstanceUpdate => 1,
            HostRenderSetting.LensEffects => From(0, 1, 1, 2),
            HostRenderSetting.DepthOfField => From(0, 1, 2, 2),
            HostRenderSetting.LightShafts or HostRenderSetting.UnrealScannedSurfaces
                or HostRenderSetting.UnrealLeafTransmission or HostRenderSetting.GrassVariation => From(0, 1, 1, 1),
            HostRenderSetting.TracksideScatter => level * 50,
            // Copie dans RacingTrackside.cpp (6000 cm codés en dur jusqu'au plan du niveau du décor).
            HostRenderSetting.TracksideDistance => 60,
            HostRenderSetting.TracksideShadows => 2,
            // Copie dans RacingTireSmoke.cpp (TireSmokePreset).
            HostRenderSetting.UnrealSmokePersistence => From(2, 3, 5, 7),
            HostRenderSetting.UnrealSmokeShading or HostRenderSetting.UnrealSmokeMotion => From(0, 1, 2, 2),
            HostRenderSetting.UnrealSmokeEmission => From(1, 1, 2, 3),
            HostRenderSetting.UnrealSmokeDetail => From(0, 1, 1, 2),
            HostRenderSetting.UnrealDynamicResolution => From(180, 120, 60, 0),
            _ => HostRenderSettingValues.Auto,
        };
    }

    private static OptionChoice[] Format(string format, params int[] values) =>
        [.. values.Select(v => new OptionChoice(v.ToString(CultureInfo.InvariantCulture), string.Format(CultureInfo.InvariantCulture, format, v)))];

    // Valeurs 0, 1, 2... dans l'ordre des libellés.
    private static OptionChoice[] Levels(params string[] labels) =>
        [.. labels.Select((label, i) => new OptionChoice(i.ToString(CultureInfo.InvariantCulture), label))];
}
