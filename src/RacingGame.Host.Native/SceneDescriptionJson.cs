using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Racine JSON d'une spéciale (contrat-natif-scene.md) ; positions en mètres ISO, vecteurs en tableaux [x, y, z].</summary>
internal sealed record StageSceneJson(int Version, Dictionary<string, string> Families, LookJson Look, UnderpassJson[] Underpasses, GrassJson Grass,
    PlantJson[] Plants, TracksideJson[] Trackside, RibbonJson[] Ribbons, string[] ReplacedMaterials,
    string[] SoilMaterials, string[] GrassMaterials, string[] FoliageMaterials, RolesJson Roles, ValuesJson Values)
{
    /// <summary>Champs ajoutés (plan 72), version 1 inchangée : entrées de <c>materials.json</c> et de <c>road_materials.json</c>, feuillage par essence.</summary>
    public MultilayerJson[] MultilayerMaterials { get; init; } = [];
    public RoadMaterialJson[] RoadMaterials { get; init; } = [];
    public Dictionary<string, string> SpeciesFoliage { get; init; } = [];
    /// <summary>Champs ajoutés (plan 77), version 1 inchangée : scène visuelle, modèle de chaque objet de bord de piste, autres clés de <c>species.json</c>.</summary>
    public string VisualModel { get; init; } = "";
    public Dictionary<string, TracksideModelJson> TracksideModels { get; init; } = [];
    public Dictionary<string, SpeciesLookJson> SpeciesLooks { get; init; } = [];
    /// <summary>Champ ajouté (plan 83), version 1 inchangée : grille d'altitude au pied des murs, absente sans route lisible.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WallGroundJson? WallGround { get; init; }
    /// <summary>Champ ajouté (plan 89), version 1 inchangée : éclairage de nuit (<c>night_lights.json</c>), repère ISO.</summary>
    public NightLightsJson NightLights { get; init; } = new([], [], []);
    /// <summary>Champ ajouté (plan 64), version 1 inchangée : espèces d'oiseaux à charger, liste vide sans oiseaux.</summary>
    public BirdsJson Birds { get; init; } = new([]);
}

internal sealed record NightLightsJson(NightLightJson[] Lights, NightFixtureJson[] Fixtures, NightEmissiveJson[] EmissiveMaterials);

internal sealed record NightLightJson(string Group, string Kind, float[] Position, float[] Direction, float Candela, float OuterConeDeg, float ColorK, float RangeMeters, bool CastsShadows, float[] Color);

internal sealed record NightFixtureJson(string Group, float[] Position, float SizeXMeters, float SizeYMeters, float LuminanceNits, float ColorK, float[] Color);

internal sealed record NightEmissiveJson(string Match, float LuminanceNits, float ColorK, float LitFraction, string[] Assets, float[] Color);

internal sealed record LampAnchorJson(string Name, float[] Position);

internal sealed record HeadlightsJson(LampAnchorJson[] Anchors, float Candela, float InnerConeDeg, float OuterConeDeg, float PitchDownDeg, float ColorK, string[] Lens, float[] Color);

internal sealed record TailLampsJson(LampAnchorJson[] Anchors, string[] Lens, float LuminanceNits, float BrakeLuminanceNits, float[] Color);

internal sealed record RainLampJson(LampAnchorJson[] Anchors, string[] Lens, float LuminanceNits);

internal sealed record VehicleLampsJson(HeadlightsJson? Headlights, TailLampsJson? Tail, RainLampJson? Rain, float DashboardNightDim);

internal sealed record BirdsJson(BirdSpeciesJson[] Species);

internal sealed record BirdSpeciesJson(string Id, string Model, float ShoulderHalfWidthMeters, float ShoulderHeightMeters, float HalfSpanMeters,
    float NeckForwardMeters, float NeckHeightMeters, float HeadPitchDownDeg);

/// <summary><c>frame</c> : plan du sol des tampons ; <c>altitudes</c> : float32 petit-boutistes en base64, <c>index = z * width + x</c>.</summary>
internal sealed record WallGroundJson(string Frame, float OriginX, float OriginZ, float CellMeters, int Width, int Height, float UnknownMeters, string Altitudes);

internal sealed record TracksideModelJson(string File, float? Lod0EndMeters, float? Lod1EndMeters,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Behavior);

internal sealed record SpeciesLookJson(string? Normal, bool FixedCardNormals, float? AlphaMipScale, string? BloomTexture = null, float[]? BloomColor = null);

internal sealed record MultilayerJson(string Material, JsonElement Entry);

internal sealed record RoadMaterialJson(string Material, string Kind);

internal sealed record RolesJson(string[] Road, string[] SoilLook, string[] HiddenNodes);

internal sealed record TuningJson(string Material, Dictionary<string, float[]> Values);

internal sealed record ValuesJson(TuningJson[] Multilayer);

/// <summary>Réglages d'image et, depuis l'API 20, vocabulaire générique de la spéciale (énumérations : noms du contrat).</summary>
internal sealed record LookJson(float? Exposure, float? SsaoIntensity, float ContactShadows, int? ShadowAtlasHaut)
{
    /// <summary>Réglages d'image par moteur (<c>look.render</c>), valeurs absentes omises.</summary>
    public Dictionary<string, RenderLookJson> Render { get; init; } = [];
    public MaterialOverrideJson[] Materials { get; init; } = [];
    public SurfaceLayerJson[] Layers { get; init; } = [];
    public GroundLookJson? Ground { get; init; }
    public VegetationLookJson? Vegetation { get; init; }
    public WaterSurfaceJson[] Water { get; init; } = [];
    public NodeBehaviorJson[] Nodes { get; init; } = [];
    public EmitterJson[] Emitters { get; init; } = [];
    public PunctualLightJson[] Lights { get; init; } = [];
}

internal sealed record RenderLookJson(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? ExposureEv,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? SkyLuminance,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? ToneSlope,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? ToneToe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Contrast,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? ShadowContrast,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Vignette,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Saturation,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Warmth,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? SunIntensity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? AmbientIntensity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? FogDensity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Glow);

internal sealed record MaterialOverrideJson(string[] Match, string? AlphaMode, float? AlphaCutoff, float? RoughnessFactor, float? SpecularFactor,
    bool? DoubleSided, string? Shadows, bool? Anisotropic)
{
    /// <summary>Facteur linéaire de la couleur de base (r, v, b) ; clé omise si <c>null</c>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[]? ColorFactor { get; init; }
}

internal sealed record SurfaceLayerJson(string Kind, string[] Match, string MinQuality, float? Strength, float? Tint, float[]? Cells,
    float? AlbedoMax, float? JointSpacing, float? Top, float? Wear, float? Tile, float? Relief, float? Pebble, float? TintScale,
    float? Roughness)
{
    /// <summary>Matrice de couleur linéaire (neuf nombres, ligne par ligne) du calque <c>RoadTone</c> ; clé omise si <c>null</c>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[]? Color { get; init; }
}

internal sealed record GroundLookJson(string Style, float Tint, float MaxLuma, float Backlight);

internal sealed record VegetationLookJson(float? AlphaCutoffFloor)
{
    /// <summary>Matrices de couleur linéaire (neuf nombres, ligne par ligne) de l'herbe et du feuillage ; clé omise si <c>null</c>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[]? Grass { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float[]? Foliage { get; init; }
}

internal sealed record WaterSurfaceJson(string Kind, string[] Match);

internal sealed record NodeBehaviorJson(string Kind, string[] Nodes, float? Amplitude, float? Frequency);

internal sealed record EmitterJson(string Kind, float[] At, float Height, float[] Lean);

internal sealed record PunctualLightJson(string Kind, float[] Position, float[] Color, float Range, float Energy, bool CastsShadows);

internal sealed record UnderpassJson(float Station, float[] Center, float[] Forward, float Length, float Width, float Ceiling, float Skew, float Ambient);

internal sealed record GrassJson(float ChunkMeters, float RadiusMeters, float MarginMeters, float ShadowMeters, int PointsPerSide,
    int BladesPerTuft, int Step, float MinUpNormal, float MaxRoadEdgeMeters, float CoverBelowMeters, float CoverAboveMeters,
    float CoverMarginMeters, float[][] CoverProbes, int[] PointOrder, float[] DensityByDistance)
{
    /// <summary>Ajout, version inchangée : <c>GrassInfo.ZoneVariants</c>, chaque entrée <c>[quarts de tour, lacet (rad), décalage de tirage]</c>.</summary>
    public float[][] ZoneVariants { get; init; } = [];
}

internal sealed record PlantJson(string Species, int Variant, float[] Position, float YawRad, float Scale);

internal sealed record TracksideJson(string Asset, float[] Position, float YawRad, float Scale, int Cell, float[] ScaleXyz, float[] Tint)
{
    /// <summary>Champs ajoutés (plan 111), version 1 inchangée : fichier source et rang de l'instance, que les liaisons <c>replace</c> des objets mobiles citent.</summary>
    public string SourceFile { get; init; } = "";
    public int SourceIndex { get; init; }
}

/// <summary>Champs <c>meshWidth</c> (largeur du maillage, joints élargis) et <c>lift</c> (hauteur au-dessus du sol), ajoutés au plan 71 (prompt 07) : version 1 inchangée.</summary>
internal sealed record RibbonJson(int Kind, float[][] Points, float Width, float Opacity, float[][]? Road, float MeshWidth, float Lift)
{
    /// <summary>Champs <c>rows</c> (lignes de <c>wallfoot.json</c>, nul sinon) et <c>tone</c>, ajoutés au plan 94 (prompt 02) : version 1 inchangée.</summary>
    public float[][][]? Rows { get; init; }
    public float Tone { get; init; }
}

/// <summary>
/// Racine JSON d'un véhicule. <c>driverEye</c> et <c>steeringPivot</c> : mètres ISO. <c>targetDimensions</c> (largeur, hauteur, longueur) et
/// <c>nodes</c> : valeurs de <c>model.tscn</c> sans changement de repère (repère Godot du parent, mètres, axes = images de X, Y, Z).
/// </summary>
internal sealed record VehicleSceneJson(int Version, float[] DriverEye, float[] SteeringPivot, string[] WheelNodes, string[] Groups,
    Dictionary<string, string[]> PaintRoles, float FlakeAmount, float[] FlipColor, float FlipAmount, float Clearcoat,
    float[] TargetDimensions, string SteeringWheelGroup, VehicleNodeJson[] Nodes, KeychainJson Keychain, TireDeformationJson TireDeformation)
{
    /// <summary>Champ ajouté (plan 77), version 1 inchangée : modèle glTF de la voiture, relatif au contenu.</summary>
    public string VisualModel { get; init; } = "";
    /// <summary>Chemins des pièces de l'habitacle (<c>visual.nodes.cabin</c>), relatifs à la racine du modèle.</summary>
    public string[] CabinNodes { get; init; } = [];
    /// <summary>Champ ajouté (plan 89), version 1 inchangée : bloc <c>lamps</c> de <c>vehicle.json</c>, nul sans feux.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VehicleLampsJson? Lamps { get; init; }
    /// <summary>Champ ajouté (livrées), version 1 inchangée : bloc <c>visual.liveries</c> résolu pour la partie, nul sans livrées.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VehicleLiveriesJson? Liveries { get; init; }
}

/// <summary>Livrées : <c>material</c> glTF dont la texture de base est remplacée, livrée <c>default</c> et <c>selected</c>, catalogue <c>items</c> (images relatives au contenu).</summary>
internal sealed record VehicleLiveriesJson(string Material, string Default, string Selected, LiveryJson[] Items);

internal sealed record LiveryJson(string Id, string Texture);

/// <summary>Champ ajouté (plan 71, prompt 14), version 1 inchangée : <c>model</c> relatif au dossier de la voiture, nul sans peluche.</summary>
internal sealed record KeychainJson(bool Enabled, string? Model);

/// <summary>Champ ajouté (plan 71, prompt 14) : <c>tireMeshes</c> relatifs au groupe de roue, nul sans déformation.</summary>
internal sealed record TireDeformationJson(bool Enabled, TireMeshesJson? TireMeshes);

internal sealed record TireMeshesJson(string? FrontLeft, string? FrontRight, string? RearLeft, string? RearRight);

internal sealed record VehicleNodeJson(string Path, bool Placed, float[] X, float[] Y, float[] Z, float[] Origin);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = false)]
[JsonSerializable(typeof(StageSceneJson))]
[JsonSerializable(typeof(VehicleSceneJson))]
internal sealed partial class SceneJsonContext : JsonSerializerContext;

/// <summary>Conversion des descriptions de l'hôte en JSON UTF-8 sans BOM.</summary>
internal static class SceneDescriptionJson
{
    public const int Version = 1;

    private static float[] V(Vector3 v) => [v.X, v.Y, v.Z];

    public static byte[] Stage(StageSceneInfo s, Func<int, string> familyName) => JsonSerializer.SerializeToUtf8Bytes(new StageSceneJson(Version,
        s.SurfaceFamilies.ToDictionary(p => p.Key, p => familyName(p.Value)),
        Look(s),
        [.. s.Underpasses.Select(u => new UnderpassJson(u.Station, V(u.CenterMeters), V(u.Forward), u.LengthMeters, u.WidthMeters, u.CeilingMeters,
            u.SkewMeters, u.Ambient))],
        new GrassJson(s.Grass.ChunkMeters, s.Grass.RadiusMeters, s.Grass.MarginMeters, s.Grass.ShadowMeters,
            s.Grass.PointsPerSide, s.Grass.BladesPerTuft, s.Grass.Step, s.Grass.MinUpNormal, s.Grass.MaxRoadEdgeMeters, s.Grass.CoverBelowMeters,
            s.Grass.CoverAboveMeters, s.Grass.CoverMarginMeters, [.. s.Grass.CoverProbes.Select(p => new[] { p.X, p.Y })],
            [.. s.Grass.PointOrder], [.. s.Grass.DensityByDistance])
        {
            ZoneVariants = [.. s.Grass.ZoneVariants.Select(v => new[] { v.QuarterTurns, v.YawRad, v.DrawOffset })],
        },
        [.. s.Plants.Select(p => new PlantJson(p.Species, p.Variant, V(p.PositionMeters), p.YawRad, p.Scale))],
        [.. s.Trackside.Select(t => new TracksideJson(t.Asset, V(t.PositionMeters), t.YawRad, t.Scale, t.Cell, V(t.ScaleXyz), V(t.Tint))
            { SourceFile = t.SourceFile, SourceIndex = t.SourceIndex })],
        [.. s.Ribbons.Select(r => new RibbonJson(r.Kind, [.. r.PointsMeters.Select(V)], r.WidthMeters, r.Opacity,
            r.Road is null ? null : [.. r.Road.Select(p => new[] { p.X, p.Y })],
            r.Kind == 0 ? MathF.Max(r.WidthMeters, SceneConstants.MinJointMeshMeters) : r.WidthMeters, SceneConstants.RibbonLiftMeters)
        {
            Rows = r.RowsMeters?.Select(row => row.Select(V).ToArray()).ToArray(),
            Tone = r.Tone,
        })],
        [.. s.ReplacedMaterials], [.. s.SoilMaterials], [.. s.GrassMaterials], [.. s.FoliageMaterials], Roles(s.Roles), Values(s.Values))
        {
            MultilayerMaterials = [.. s.MultilayerMaterials.Select(m => new MultilayerJson(m.Material, JsonDocument.Parse(m.EntryJson).RootElement.Clone()))],
            RoadMaterials = [.. s.RoadMaterials.Select(m => new RoadMaterialJson(m.Material, m.Kind))],
            SpeciesFoliage = s.SpeciesFoliage.ToDictionary(p => p.Key, p => p.Value),
            VisualModel = s.VisualModel,
            Birds = new BirdsJson([.. s.Birds.Species.Select(b => new BirdSpeciesJson(b.Id, b.Model, b.ShoulderHalfWidthMeters, b.ShoulderHeightMeters,
                b.HalfSpanMeters, b.NeckForwardMeters, b.NeckHeightMeters, b.HeadPitchDownDeg))]),
            TracksideModels = s.TracksideModels.ToDictionary(p => p.Key, p => new TracksideModelJson(p.Value.File, p.Value.Lod0EndMeters, p.Value.Lod1EndMeters, p.Value.Behavior == TracksideBehaviorKind.None ? null : p.Value.Behavior.ToString())),
            SpeciesLooks = s.SpeciesLooks.ToDictionary(p => p.Key, p => new SpeciesLookJson(p.Value.Normal, p.Value.FixedCardNormals, p.Value.AlphaMipScale, p.Value.BloomTexture, p.Value.BloomColor)),
            NightLights = new NightLightsJson(
                [.. s.NightLights.Lights.Select(n => new NightLightJson(n.Group, n.Kind, V(n.PositionMeters), V(n.Direction), n.Candela, n.OuterConeDeg, n.ColorK, n.RangeMeters, n.CastsShadows, V(n.Color)))],
                [.. s.NightLights.Fixtures.Select(n => new NightFixtureJson(n.Group, V(n.PositionMeters), n.SizeXMeters, n.SizeYMeters, n.LuminanceNits, n.ColorK, V(n.Color)))],
                [.. s.NightLights.EmissiveMaterials.Select(n => new NightEmissiveJson(n.Match, n.LuminanceNits, n.ColorK, n.LitFraction, [.. n.Assets], V(n.Color)))]),
            WallGround = s.WallGround is { } g ? new WallGroundJson("sol-tampons", g.OriginX, g.OriginZ, g.CellMeters, g.Width, g.Height, g.UnknownMeters, Altitudes(g.AltitudesMeters)) : null,
        },
        SceneJsonContext.Default.StageSceneJson);

    private static string Altitudes(float[] values)
    {
        byte[] bytes = new byte[values.Length * sizeof(float)];
        for (int i = 0; i < values.Length; i++) System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * sizeof(float)), values[i]);
        return Convert.ToBase64String(bytes);
    }

    private static LookJson Look(StageSceneInfo s) => new(s.Exposure, s.SsaoIntensity, s.ContactShadows, s.ShadowAtlasHaut)
    {
        Render = s.RenderLooks.ToDictionary(p => p.Key, p => new RenderLookJson(p.Value.ExposureEv, p.Value.SkyLuminance, p.Value.ToneSlope,
            p.Value.ToneToe, p.Value.Contrast, p.Value.ShadowContrast, p.Value.Vignette, p.Value.Saturation, p.Value.Warmth,
            p.Value.SunIntensity, p.Value.AmbientIntensity, p.Value.FogDensity, p.Value.Glow)),
        Materials = [.. s.Look.Materials.Select(m => new MaterialOverrideJson([.. m.Match], m.AlphaMode?.ToString(), m.AlphaCutoff,
            m.RoughnessFactor, m.SpecularFactor, m.DoubleSided, m.Shadows?.ToString(), m.Anisotropic)
        { ColorFactor = m.ColorFactor is { } f ? [f.X, f.Y, f.Z] : null })],
        Layers = [.. s.Look.Layers.Select(l => new SurfaceLayerJson(l.Kind.ToString(), [.. l.Match], l.MinQuality.ToString(), l.Strength, l.Tint,
            l.Cells is { } c ? [c.X, c.Y] : null, l.AlbedoMax, l.JointSpacing, l.Top, l.Wear, l.Tile, l.Relief, l.Pebble, l.TintScale,
            l.Roughness) { Color = l.Color is { } color ? Nine(color) : null })],
        Ground = s.Look.Ground is { } g ? new GroundLookJson(g.Style.ToString(), g.Tint, g.MaxLuma, g.Backlight) : null,
        Vegetation = s.Look.Vegetation is { } v ? new VegetationLookJson(v.AlphaCutoffFloor)
        {
            Grass = v.Grass is { } grass ? Nine(grass) : null, Foliage = v.Foliage is { } foliage ? Nine(foliage) : null,
        } : null,
        Water = [.. s.Look.Water.Select(w => new WaterSurfaceJson(w.Kind.ToString(), [.. w.Match]))],
        Nodes = [.. s.Look.Nodes.Select(n => new NodeBehaviorJson(n.Kind.ToString(), [.. n.Nodes], n.Amplitude, n.Frequency))],
        Emitters = [.. s.Look.Emitters.Select(e => new EmitterJson(e.Kind.ToString(), V(e.At), e.Height, V(e.Lean)))],
        Lights = [.. s.Look.Lights.Select(l => new PunctualLightJson(l.Kind.ToString(), V(l.Position), V(l.Color), l.Range, l.Energy, l.CastsShadows))],
    };

    private static float[] Nine(ColorMatrix m) => [m.M00, m.M01, m.M02, m.M10, m.M11, m.M12, m.M20, m.M21, m.M22];

    private static RolesJson Roles(StageRolesInfo r) => new([.. r.Road], [.. r.SoilLook], [.. r.HiddenNodes]);

    private static TuningJson[] Tunings(IReadOnlyList<MaterialTuningInfo> t) =>
        [.. t.Select(x => new TuningJson(x.Material, x.Values.ToDictionary(p => p.Key, p => p.Value)))];

    private static ValuesJson Values(StageValuesInfo v) => new(Tunings(v.Multilayer));

    public static byte[] Vehicle(VehicleSceneInfo v) => JsonSerializer.SerializeToUtf8Bytes(new VehicleSceneJson(Version, V(v.DriverEyeMeters),
        V(v.SteeringPivotMeters), [.. v.WheelNodes], [.. v.Groups], v.PaintRoles.ToDictionary(p => p.Key, p => p.Value), v.FlakeAmount,
        V(v.FlipColor), v.FlipAmount, v.Clearcoat, V(v.TargetDimensionsMeters), v.SteeringWheelGroupPath,
        [.. v.Nodes.Select(n => new VehicleNodeJson(n.Path, n.Placed, V(n.AxisX), V(n.AxisY), V(n.AxisZ), V(n.Origin)))],
        new KeychainJson(v.Keychain.Enabled, v.Keychain.Model),
        new TireDeformationJson(v.TireDeformation.Enabled, v.TireDeformation.TireMeshes is { Count: 4 } m ? new TireMeshesJson(m[0], m[1], m[2], m[3]) : null))
        {
            VisualModel = v.VisualModel, CabinNodes = [.. v.CabinNodes], Lamps = Lamps(v.Lamps),
            Liveries = v.Liveries is { } l ? new VehicleLiveriesJson(l.Material, l.Default, l.Selected, [.. l.Items.Select(i => new LiveryJson(i.Id, i.Texture))]) : null,
        },
        SceneJsonContext.Default.VehicleSceneJson);

    private static LampAnchorJson[] Anchors(IReadOnlyList<LampAnchorInfo> a) => [.. a.Select(x => new LampAnchorJson(x.Name, V(x.PositionMeters)))];

    private static VehicleLampsJson? Lamps(VehicleLampsInfo? l) => l is null ? null : new VehicleLampsJson(
        l.Headlights is { } h ? new HeadlightsJson(Anchors(h.Anchors), h.Candela, h.InnerConeDeg, h.OuterConeDeg, h.PitchDownDeg, h.ColorK, [.. h.Lens], V(h.Color)) : null,
        l.Tail is { } t ? new TailLampsJson(Anchors(t.Anchors), [.. t.Lens], t.LuminanceNits, t.BrakeLuminanceNits, V(t.Color)) : null,
        l.Rain is { } r ? new RainLampJson(Anchors(r.Anchors), [.. r.Lens], r.LuminanceNits) : null, l.DashboardNightDim);
}
