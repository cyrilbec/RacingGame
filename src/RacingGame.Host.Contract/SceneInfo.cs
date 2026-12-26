using System.Numerics;

namespace RacingGame.Host;

/// <summary>Passage couvert, repère ISO, mètres (copie de la description du cœur).</summary>
public readonly record struct UnderpassInfo(float Station, Vector3 CenterMeters, Vector3 Forward, float LengthMeters, float WidthMeters,
    float CeilingMeters, float SkewMeters, float Ambient);

public readonly record struct PlantInfo(string Species, int Variant, Vector3 PositionMeters, float YawRad, float Scale);

public readonly record struct TracksideInfo(string Asset, Vector3 PositionMeters, float YawRad, float Scale, int Cell)
{
    /// <summary>Fichier source de placement, utilisé pour relier une instance à son identifiant dynamique.</summary>
    public string SourceFile { get; init; } = "";
    /// <summary>Indice stable dans le tableau <c>instances</c> du fichier source.</summary>
    public int SourceIndex { get; init; }
    /// <summary>Échelle sur les trois axes du modèle (<c>Scale</c> en est la première composante).</summary>
    public Vector3 ScaleXyz { get; init; }

    /// <summary>Teinte RGB multipliée à l'albédo.</summary>
    public Vector3 Tint { get; init; }
}

public readonly record struct RibbonInfo(int Kind, Vector3[] PointsMeters, float WidthMeters, float Opacity)
{
    /// <summary>Un couple (station, décalage latéral) en mètres par point, dans la route ; null si absent du contenu.</summary>
    public Vector2[]? Road { get; init; }

    /// <summary>Lignes de la bande (<c>wallfoot.json</c>), mètres ISO, toutes de même longueur ; <c>PointsMeters</c> en est la première. Null sinon.</summary>
    public Vector3[][]? RowsMeters { get; init; }

    /// <summary>Teinte de la bande, de 0 (gris) à 1 (sable ocre) ; 0 hors <c>wallfoot.json</c>.</summary>
    public float Tone { get; init; }
}

/// <summary>
/// Constantes de placement de l'herbe (copie de la description du cœur) : pavé, rayon, courbe de densité selon la distance, pente et
/// distance à la route, revêtement posé sur l'herbe. <c>CoverProbes</c> : points sondés autour d'une touffe, décalages horizontaux en mètres.
/// </summary>
public sealed record GrassInfo(float ChunkMeters, float RadiusMeters, float MarginMeters, float ShadowMeters, int PointsPerSide,
    int BladesPerTuft, int Step, float MinUpNormal, float MaxRoadEdgeMeters, float CoverBelowMeters, float CoverAboveMeters,
    float CoverMarginMeters, IReadOnlyList<Vector2> CoverProbes)
{
    /// <summary>
    /// Densité de touffes (0 à 1, paliers de distance inclus) selon la distance à la caméra : <see cref="SceneConstants.GrassDensitySamples"/>
    /// échantillons réguliers de 0 à <see cref="RadiusMeters"/> inclus. Le client interpole linéairement, multiplie par
    /// <see cref="PresentationConstants.GrassDensityBoost"/> et compare au rang de la touffe ; aucune autre loi de densité côté client.
    /// </summary>
    public IReadOnlyList<float> DensityByDistance { get; init; } = [];

    /// <summary>Ordre mélangé des <c>PointsPerSide²</c> points d'un pavé (indices de <see cref="IGameSession.GrassChunk"/>) : tout préfixe couvre le pavé uniformément.</summary>
    public IReadOnlyList<int> PointOrder { get; init; } = [];

    /// <summary>
    /// Variantes des zones d'herbe (pavés de <see cref="ChunkMeters"/>) qui partagent un même motif de touffes : <see cref="SceneConstants.GrassZoneVariantSide"/>²
    /// entrées, celle du pavé (x, z) à l'indice <c>(z mod côté) * côté + (x mod côté)</c>, modulo positif. Tirées par l'hôte ; le client les applique sans calcul.
    /// </summary>
    public IReadOnlyList<GrassZoneVariant> ZoneVariants { get; init; } = [];
}

/// <summary>
/// Variante d'une zone d'herbe : quarts de tour du motif autour du centre du pavé (0 à 3, sens de rotation autour de la verticale du moteur),
/// lacet ajouté à chaque touffe autour de son pied (rad) et décalage ajouté au tirage de chaque touffe (dans [0, 1[, pris modulo 1).
/// </summary>
public readonly record struct GrassZoneVariant(int QuarterTurns, float YawRad, float DrawOffset);

/// <summary>
/// Zones d'herbe du circuit, calculées une fois par l'hôte au chargement (<see cref="StageInfo.GrassZones"/>) depuis les triangles d'herbe et de vibreur du
/// modèle visuel : une zone est un pavé de <see cref="GrassInfo.ChunkMeters"/> (cellule <c>floor(x / ChunkMeters)</c>, <c>floor(z / ChunkMeters)</c>)
/// échantillonné sur <see cref="Side"/>² points réguliers (bords compris, indice <c>j * Side + i</c>). Repère du modèle visuel (glTF : x et z horizontaux,
/// y vers le haut, mètres). Les points de toutes les zones sont rangés en atlas : la tuile de la zone d'indice <c>t</c> commence au texel
/// (<c>(t mod Columns) * Side</c>, <c>(t / Columns) * Side</c>) d'une image de <c>Columns * Side</c> × <c>Rows * Side</c> texels, ligne après ligne.
/// <see cref="Ground"/> : 4 valeurs par texel, hauteur (m), U, V du triangle d'herbe le plus haut qui contient le point (hors de l'herbe : du plus proche,
/// plan prolongé), distance signée au bord de l'herbe (m, positive dedans, bornée à la portée ; hors herbe et sans matériau : moins la portée).
/// <see cref="Edges"/> : 2 valeurs par texel, distance signée au vibreur posé sur l'herbe du point (m, positive dessous, bornée), indice du matériau de brins
/// dans <see cref="Materials"/> (-1 : aucun). Le client les pose telles quelles (textures RGBA32F et RG32F) : aucun calcul. Les tableaux peuvent dépasser
/// <c>Rows * Side</c> lignes de texels (tuiles de pavés écartés) : seules ces premières lignes servent, le client en prend la tranche sans copie.
/// </summary>
/// <param name="Side">Points par côté d'une zone (mailles + 1).</param>
/// <param name="Columns">Tuiles par ligne de l'atlas.</param>
/// <param name="Rows">Lignes de tuiles de l'atlas.</param>
/// <param name="Materials">Matériaux de brins (noms du modèle visuel, classés herbe par la description), dans l'ordre de leurs indices.</param>
/// <param name="Zones">Zones décrites, dans l'ordre de leurs tuiles.</param>
/// <param name="ZoneMaterials">Indices de matériaux présents par zone, plage <c>[FirstMaterial, FirstMaterial + MaterialCount[</c> de chaque zone.</param>
/// <param name="Ground">Atlas des points de sol, 4 valeurs par texel.</param>
/// <param name="Edges">Atlas des bords de vibreur et matériaux, 2 valeurs par texel.</param>
public sealed record GrassZonesInfo(int Side, int Columns, int Rows, IReadOnlyList<string> Materials, GrassZoneInfo[] Zones, int[] ZoneMaterials,
    float[] Ground, float[] Edges)
{
    /// <summary>Aucune zone (circuit sans herbe, modèle visuel absent ou illisible).</summary>
    public static GrassZonesInfo Empty { get; } = new(0, 0, 0, [], [], [], [], []);
}

/// <summary>Zone d'herbe : cellule du pavé, plage de ses matériaux dans <see cref="GrassZonesInfo.ZoneMaterials"/>, hauteurs extrêmes de ses points d'herbe (m).</summary>
public readonly record struct GrassZoneInfo(int CellX, int CellZ, int FirstMaterial, int MaterialCount, float LowMeters, float HighMeters);

/// <summary>Entrée multicouche de <c>materials.json</c> (objet JSON brut) ; les clients n'ouvrent pas ce fichier.</summary>
public readonly record struct MultilayerMaterialInfo(string Material, string EntryJson);

/// <summary>Matériau de route de <c>road_materials.json</c> : espèce <c>road</c> ou <c>kerb</c>.</summary>
public readonly record struct RoadMaterialInfo(string Material, string Kind);

/// <summary>Espèce d'oiseau d'une spéciale : <c>Model</c> relatif au dossier de contenu, paramètres de forme du modèle (mètres, degrés).</summary>
public readonly record struct BirdSpeciesInfo(string Id, string Model, float ShoulderHalfWidthMeters, float ShoulderHeightMeters, float HalfSpanMeters,
    float NeckForwardMeters, float NeckHeightMeters, float HeadPitchDownDeg);

/// <summary>Oiseaux de la spéciale ; l'indice dans <c>Species</c> est <see cref="BirdInstanceView.Species"/>. Liste vide : le client ne charge rien.</summary>
public sealed record BirdSceneInfo(IReadOnlyList<BirdSpeciesInfo> Species);

/// <summary>Description statique de la spéciale, remplie une fois à la composition.</summary>
/// <summary>Autres clés de <c>species.json</c> d'une essence : carte de normales du feuillage, normales fixes des cartes, gain d'alpha par mipmap.</summary>
public readonly record struct SpeciesLookInfo(string? Normal, bool FixedCardNormals, float? AlphaMipScale, string? BloomTexture = null, float[]? BloomColor = null);

/// <summary>Modèle d'un objet de bord de piste : fichier relatif au contenu, fin du LOD0 et du LOD1 (mètres ; nuls : valeurs par défaut du client), comportement animé.</summary>
public readonly record struct TracksideModelInfo(string File, float? Lod0EndMeters, float? Lod1EndMeters, TracksideBehaviorKind Behavior = TracksideBehaviorKind.None);

/// <summary>
/// Réglages d'image d'un moteur pour une spéciale (<c>look.render.&lt;moteur&gt;</c>), dans l'unité de ce moteur : compensation d'exposition (EV),
/// facteur d'éclat du ciel, pente et pied de la courbe de tons, contraste d'étalonnage, contraste des ombres, vignettage (0 à 1),
/// puis saturation, chaleur (-1 froid à 1 chaud) et facteurs du soleil, de l'ambiance, de la brume et du halo. Nul : valeur par défaut du client.
/// </summary>
public readonly record struct RenderLookInfo(float? ExposureEv, float? SkyLuminance, float? ToneSlope, float? ToneToe, float? Contrast,
    float? ShadowContrast, float? Vignette, float? Saturation = null, float? Warmth = null, float? SunIntensity = null,
    float? AmbientIntensity = null, float? FogDensity = null, float? Glow = null);

public sealed record StageSceneInfo
{
    /// <summary>Réglages d'image par identifiant de moteur (<c>"godot"</c>, <c>"unreal"</c>) ; un moteur absent garde ses valeurs par défaut.</summary>
    public IReadOnlyDictionary<string, RenderLookInfo> RenderLooks { get; init; } = new Dictionary<string, RenderLookInfo>();
    /// <summary>Scène visuelle (GLB) de la spéciale, chemin relatif au contenu.</summary>
    public string VisualModel { get; init; } = "";
    /// <summary>Modèle de chaque objet de bord de piste posé, par identifiant d'objet.</summary>
    public IReadOnlyDictionary<string, TracksideModelInfo> TracksideModels { get; init; } = new Dictionary<string, TracksideModelInfo>();
    /// <summary>Autres clés de <c>species.json</c> par essence ; <see cref="SpeciesFoliage"/> porte la texture de feuillage.</summary>
    public IReadOnlyDictionary<string, SpeciesLookInfo> SpeciesLooks { get; init; } = new Dictionary<string, SpeciesLookInfo>();
    public required IReadOnlyDictionary<string, int> SurfaceFamilies { get; init; }
    public required float? Exposure { get; init; }
    public required float? SsaoIntensity { get; init; }
    public required float ContactShadows { get; init; }
    public required int? ShadowAtlasHaut { get; init; }
    public required IReadOnlyList<UnderpassInfo> Underpasses { get; init; }
    public required GrassInfo Grass { get; init; }
    public required IReadOnlyList<PlantInfo> Plants { get; init; }
    public required IReadOnlyList<TracksideInfo> Trackside { get; init; }
    /// <summary>Espèces d'oiseaux à charger (plan 64).</summary>
    public BirdSceneInfo Birds { get; init; } = new([]);
    public required IReadOnlyList<RibbonInfo> Ribbons { get; init; }
    /// <summary>Noms des matériaux de carte remplacés par les arbres 3D (clé <c>replacesMaterials</c> de <c>vegetation.json</c>).</summary>
    public required IReadOnlyList<string> ReplacedMaterials { get; init; }
    /// <summary>Matériaux du GLB de la spéciale classés par nom : sol (sable, gravier), herbe, feuillage (même classement que Godot).</summary>
    public IReadOnlyList<string> SoilMaterials { get; init; } = [];
    public IReadOnlyList<string> GrassMaterials { get; init; } = [];
    public IReadOnlyList<string> FoliageMaterials { get; init; } = [];
    /// <summary>Multicouches de <c>materials.json</c>, matériaux de route de <c>road_materials.json</c>, feuillage par essence de <c>species.json</c>.</summary>
    public IReadOnlyList<MultilayerMaterialInfo> MultilayerMaterials { get; init; } = [];
    public IReadOnlyList<RoadMaterialInfo> RoadMaterials { get; init; } = [];
    public IReadOnlyDictionary<string, string> SpeciesFoliage { get; init; } = new Dictionary<string, string>();
    /// <summary>Aspect de la spéciale dans le vocabulaire générique (<c>materials_look.json</c> v2).</summary>
    public StageLook Look { get; init; } = new();
    /// <summary>Rôles hors vocabulaire (noms du GLB) : route, sol, nœuds cachés.</summary>
    public StageRolesInfo Roles { get; init; } = new();
    /// <summary>Valeurs hors vocabulaire : multicouches et réglages des arbres du préréglage Haut.</summary>
    public StageValuesInfo Values { get; init; } = new();
    /// <summary>Altitude de la chaussée au pied des murs ; null sans route lisible.</summary>
    public WallGroundInfo? WallGround { get; init; }
    /// <summary>Éclairage de nuit de la spéciale (<c>night_lights.json</c>), repère ISO ; vide sans fichier.</summary>
    public NightLightsInfo NightLights { get; init; } = NightLightsInfo.Empty;
}

/// <summary>Grille d'altitude (m) de la chaussée voisine, plan du sol des tampons, rangée selon Z (<c>index = z * Width + x</c>) ; rectangle d'échantillonnage (OriginX, OriginZ, 1 / (Width * CellMeters), 1 / (Height * CellMeters)).</summary>
/// <summary>Source réelle de nuit : groupe, genre, position et direction ISO (mètres), intensité (cd), cône extérieur, couleur (K), couleur RVB linéaire 0 à 1 (<c>Color</c>, calculée par le cœur depuis la température, seule conversion du jeu), portée, ombres.</summary>
public readonly record struct NightLightInfo(string Group, string Kind, Vector3 PositionMeters, Vector3 Direction, float Candela, float OuterConeDeg,
    float ColorK, float RangeMeters, bool CastsShadows, Vector3 Color);

/// <summary>Appareil visible (émissif seul) : position ISO, dimensions (m), luminance (nits), couleur (K).</summary>
public readonly record struct NightFixtureInfo(string Group, Vector3 PositionMeters, float SizeXMeters, float SizeYMeters, float LuminanceNits, float ColorK, Vector3 Color);

/// <summary>Matériau émissif : expression de nom (noms du GLB), luminance (nits), couleur (K), part de fenêtres allumées, et noms d'asset des matériaux qu'elle retient.</summary>
public readonly record struct NightEmissiveInfo(string Match, float LuminanceNits, float ColorK, float LitFraction, IReadOnlyList<string> Assets, Vector3 Color);

public sealed record NightLightsInfo(IReadOnlyList<NightLightInfo> Lights, IReadOnlyList<NightFixtureInfo> Fixtures, IReadOnlyList<NightEmissiveInfo> EmissiveMaterials)
{
    public static NightLightsInfo Empty { get; } = new([], [], []);
}

/// <summary>Ancre de feu : nœud de <c>model.tscn</c> et position ISO (mètres).</summary>
public readonly record struct LampAnchorInfo(string Name, Vector3 PositionMeters);

public sealed record HeadlightsInfo(IReadOnlyList<LampAnchorInfo> Anchors, float Candela, float InnerConeDeg, float OuterConeDeg, float PitchDownDeg, float ColorK, IReadOnlyList<string> Lens, Vector3 Color);

public sealed record TailLampsInfo(IReadOnlyList<LampAnchorInfo> Anchors, IReadOnlyList<string> Lens, float LuminanceNits, float BrakeLuminanceNits, Vector3 Color);

public sealed record RainLampInfo(IReadOnlyList<LampAnchorInfo> Anchors, IReadOnlyList<string> Lens, float LuminanceNits);

/// <summary>Bloc <c>lamps</c> de <c>vehicle.json</c> (contrat-feux-voitures.md).</summary>
public sealed record VehicleLampsInfo(HeadlightsInfo? Headlights, TailLampsInfo? Tail, RainLampInfo? Rain, float DashboardNightDim);

public sealed record WallGroundInfo(float OriginX, float OriginZ, float CellMeters, int Width, int Height, float UnknownMeters, float[] AltitudesMeters);

/// <summary>Rôles hors vocabulaire d'une spéciale (noms du GLB) ; listes vides par défaut.</summary>
public sealed record StageRolesInfo
{
    public IReadOnlyList<string> Road { get; init; } = [];
    public IReadOnlyList<string> SoilLook { get; init; } = [];
    public IReadOnlyList<string> HiddenNodes { get; init; } = [];
}

/// <summary>Valeurs nommées d'un matériau (scalaire : 1 élément ; booléen : 0 ou 1 ; <c>layerTile</c> : 4).</summary>
public sealed record MaterialTuningInfo(string Material, IReadOnlyDictionary<string, float[]> Values);

/// <summary>Réglages des arbres du préréglage Haut ; défauts : valeur absente.</summary>
public sealed record VegetationHighInfo(IReadOnlyList<float>? LodMeters, int? ShadowLod);

/// <summary>Valeurs hors vocabulaire d'une spéciale ; valeur absente : liste vide ou null.</summary>
public sealed record StageValuesInfo
{
    public IReadOnlyList<MaterialTuningInfo> Multilayer { get; init; } = [];
    /// <summary>Préréglage Haut seul : fin des niveaux LOD0, LOD1 et LOD2 des arbres (m) et dernier niveau qui projette une ombre ; absent : réglages du préréglage.</summary>
    public VegetationHighInfo? VegetationHigh { get; init; }
}

/// <summary>Nœud de <c>model.tscn</c> (copie de <c>VehicleNode</c>) : transformation locale telle qu'écrite dans le fichier, repère Godot du parent, mètres.</summary>
public sealed record VehicleNodeInfo(string Path, bool Placed, Vector3 AxisX, Vector3 AxisY, Vector3 AxisZ, Vector3 Origin);

/// <summary>Peluche (<c>visual.keychain</c>) : activée et modèle relatif au dossier de la voiture ; sans peluche, <c>Enabled</c> faux et modèle nul. Le marqueur « Keychain » de <c>model.tscn</c> est dans <see cref="VehicleSceneInfo.Nodes"/>.</summary>
public readonly record struct KeychainSceneInfo(bool Enabled, string? Model);

/// <summary>Déformation des pneus (<c>visual.tireDeformation</c>) : activée et nœud de chaque pneu (avant gauche, avant droit, arrière gauche, arrière droit), relatif au groupe de roue ; gains et seuils restent côté hôte.</summary>
public readonly record struct TireDeformationSceneInfo(bool Enabled, IReadOnlyList<string?>? TireMeshes);

/// <summary>Description statique du véhicule, remplie une fois à la composition.</summary>
/// <summary>Une livrée : identifiant et image, chemin relatif au contenu.</summary>
public readonly record struct LiverySceneInfo(string Id, string Texture);

/// <summary>
/// Livrées d'un véhicule (<c>visual.liveries</c>) : <paramref name="Material"/> est le matériau glTF dont la texture de base est remplacée par
/// celle de la livrée <paramref name="Selected"/> ; <paramref name="Items"/> est le catalogue complet.
/// </summary>
public sealed record VehicleLiveriesSceneInfo(string Material, string Default, string Selected, IReadOnlyList<LiverySceneInfo> Items);

public sealed record VehicleSceneInfo
{
    /// <summary>Modèle glTF de la voiture, chemin relatif au contenu ; vide si la scène n'en nomme pas.</summary>
    public string VisualModel { get; init; } = "";
    /// <summary>Chemins des pièces de l'habitacle (relatifs à la racine du modèle) ; vide si le manifeste n'en nomme pas.</summary>
    public IReadOnlyList<string> CabinNodes { get; init; } = [];
    /// <summary>Scène du modèle, relative au dossier du véhicule (outils de cuisson).</summary>
    public string ModelScene { get; init; } = "";
    /// <summary>Rayons des roues arrière et avant dans le modèle importé (m).</summary>
    public float ImportedWheelRadiusMeters { get; init; }
    public float ImportedFrontWheelRadiusMeters { get; init; }
    /// <summary>Largeur, hauteur, longueur cibles de <c>model.tscn</c>, mètres ; nul si absentes.</summary>
    public required Vector3 TargetDimensionsMeters { get; init; }
    /// <summary>Chemin du groupe de volant sous la racine du modèle ; vide si absent.</summary>
    public required string SteeringWheelGroupPath { get; init; }
    /// <summary>Nœuds de <c>model.tscn</c> hors racine, dans l'ordre du fichier.</summary>
    public required IReadOnlyList<VehicleNodeInfo> Nodes { get; init; }
    public required Vector3 DriverEyeMeters { get; init; }
    public required Vector3 SteeringPivotMeters { get; init; }
    public required IReadOnlyList<string> WheelNodes { get; init; }
    public required IReadOnlyList<string> Groups { get; init; }
    /// <summary>Rôle de matériau (paint, carbon, metal, trim...) vers noms exacts des matériaux.</summary>
    public required IReadOnlyDictionary<string, string[]> PaintRoles { get; init; }
    public required float FlakeAmount { get; init; }
    public required Vector3 FlipColor { get; init; }
    public required float FlipAmount { get; init; }
    public required float Clearcoat { get; init; }
    /// <summary>Complément du plan 71 (prompt 14), champs ajoutés : désactivés si le manifeste ne les porte pas.</summary>
    public KeychainSceneInfo Keychain { get; init; } = new(false, null);
    public TireDeformationSceneInfo TireDeformation { get; init; } = new(false, null);
    /// <summary>Feux de nuit ; nul sans bloc <c>lamps</c> (aucun feu de nuit).</summary>
    public VehicleLampsInfo? Lamps { get; init; }
    /// <summary>Livrées et livrée choisie ; nul sans bloc <c>visual.liveries</c> (le modèle garde sa texture).</summary>
    public VehicleLiveriesSceneInfo? Liveries { get; init; }
}
