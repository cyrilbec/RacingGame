using System.Numerics;

namespace RacingGame.Host;

// Vocabulaire générique et fermé de l'aspect d'une spéciale (plan 80) : un nouvel effet est un nouveau type ou une nouvelle valeur
// d'ici, traité par les deux clients. Champ absent du contenu : null (le client garde le réglage du modèle ou son défaut).

public enum GltfAlphaMode { Opaque, Mask, Blend }

public enum ShadowMode { Default, TwoSided, Off }

public enum SurfaceLayerKind { Streaks, SlabTint, WallBlocks, SoilDetail, RoadTone }

/// <summary>Style de l'herbe : <c>Varied</c> = touffes variées, sol d'herbe et bordure de terre.</summary>
public enum GroundStyle { Classic = 0, Varied = 2 }

public enum WaterKind { Sea, Pool, Fountain }

public enum NodeBehaviorKind { WindSway, KeepFullDetail }

/// <summary>Comportement animé d'un modèle de bord de piste (<c>behavior</c> de <c>trackside/assets.json</c>) : balancement d'un personnage ou drapeau au vent.</summary>
public enum TracksideBehaviorKind { None, PersonSway, FlagWave }

public enum EmitterKind { WaterJet }

public enum LightKind { Point }

/// <summary>Réglage glTF des matériaux nommés.</summary>
public sealed record MaterialOverride
{
    public IReadOnlyList<string> Match { get; init; } = [];
    public GltfAlphaMode? AlphaMode { get; init; }
    public float? AlphaCutoff { get; init; }
    public float? RoughnessFactor { get; init; }
    public float? SpecularFactor { get; init; }
    public bool? DoubleSided { get; init; }
    public ShadowMode? Shadows { get; init; }
    public bool? Anisotropic { get; init; }
    /// <summary>Facteur linéaire (r, v, b) de la couleur de base du matériau ; <c>null</c> : rien à appliquer.</summary>
    public Vector3? ColorFactor { get; init; }
}

/// <summary>
/// Calque de surface des matériaux nommés, actif à partir de <see cref="MinQuality"/>. Paramètres par type : <c>Streaks</c> {Strength} ;
/// <c>SlabTint</c> {Tint, Cells (u, v)} ; <c>WallBlocks</c> {AlbedoMax, JointSpacing, Top, Wear} ; <c>SoilDetail</c> {Tile, Relief,
/// Pebble, TintScale (facteur linéaire)} ; <c>RoadTone</c> {Color, Roughness}. Les paramètres des autres types sont nuls.
/// </summary>
public sealed record SurfaceLayer
{
    public SurfaceLayerKind Kind { get; init; }
    public IReadOnlyList<string> Match { get; init; } = [];
    public HostRenderQuality MinQuality { get; init; }
    public float? Strength { get; init; }
    public float? Tint { get; init; }
    public Vector2? Cells { get; init; }
    public float? AlbedoMax { get; init; }
    public float? JointSpacing { get; init; }
    public float? Top { get; init; }
    public float? Wear { get; init; }
    public float? Tile { get; init; }
    public float? Relief { get; init; }
    public float? Pebble { get; init; }
    public float? TintScale { get; init; }
    /// <summary>Matrice de couleur linéaire du calque <c>RoadTone</c> ; <c>null</c> : rien à appliquer.</summary>
    public ColorMatrix? Color { get; init; }
    public float? Roughness { get; init; }
}

/// <summary>Herbe : style, amplitude des plages de teinte (0 à 0,5), luminance maximale et rétroéclairage (0 : aucun).</summary>
public sealed record GroundLook(GroundStyle Style, float Tint, float MaxLuma, float Backlight);

/// <summary>
/// Matrice 3x3 de couleur linéaire, ligne par ligne, calculée par le cœur : <c>c' = max(M × c, 0)</c>, <c>c</c> étant la couleur de base
/// linéaire du matériau avant l'éclairage.
/// </summary>
public readonly record struct ColorMatrix(float M00, float M01, float M02, float M10, float M11, float M12, float M20, float M21, float M22);

/// <summary>Végétation : plancher de coupure alpha et matrices de couleur de l'herbe (sol herbeux et brins) et du feuillage ; <c>null</c> : rien à appliquer.</summary>
public sealed record VegetationLook(float? AlphaCutoffFloor, ColorMatrix? Grass = null, ColorMatrix? Foliage = null);

public sealed record WaterSurface
{
    public WaterKind Kind { get; init; }
    public IReadOnlyList<string> Match { get; init; } = [];
}

/// <summary>
/// Comportement de nœuds nommés. <c>WindSway</c> : noms de nœuds du GLB, <see cref="Amplitude"/> (m) et <see cref="Frequency"/> (rad/s)
/// toujours remplis (défauts du shader de drapeau). <c>KeepFullDetail</c> : <see cref="Nodes"/> porte des noms de matériaux.
/// </summary>
public sealed record NodeBehavior
{
    public NodeBehaviorKind Kind { get; init; }
    public IReadOnlyList<string> Nodes { get; init; } = [];
    public float? Amplitude { get; init; }
    public float? Frequency { get; init; }
}

/// <summary>Émetteur : position et inclinaison horizontale en ISO 8855, mètres.</summary>
public sealed record Emitter(EmitterKind Kind, Vector3 At, float Height, Vector3 Lean);

/// <summary>Lumière ponctuelle : position ISO (m), couleur RGB, portée (m), énergie.</summary>
public sealed record PunctualLight(LightKind Kind, Vector3 Position, Vector3 Color, float Range, float Energy, bool CastsShadows);

public sealed record StageLook
{
    public IReadOnlyList<MaterialOverride> Materials { get; init; } = [];
    public IReadOnlyList<SurfaceLayer> Layers { get; init; } = [];
    public GroundLook? Ground { get; init; }
    public VegetationLook? Vegetation { get; init; }
    public IReadOnlyList<WaterSurface> Water { get; init; } = [];
    public IReadOnlyList<NodeBehavior> Nodes { get; init; } = [];
    public IReadOnlyList<Emitter> Emitters { get; init; } = [];
    public IReadOnlyList<PunctualLight> Lights { get; init; } = [];
}
