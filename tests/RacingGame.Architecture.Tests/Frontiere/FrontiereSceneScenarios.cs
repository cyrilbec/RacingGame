using RacingGame.Harness;
using RacingGame.Tests.Support;
using System.Numerics;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Équivalence de la description de scène du cœur (<c>RacingGame.Frontend.Scene</c>) avec les règles de Godot. Les valeurs attendues sont
/// écrites en dur : relevées dans le contenu en appliquant à la main le code Godot cité en commentaire, jamais calculées par le code testé.
/// Figées au prompt 01 du plan 69 ; ne pas les modifier ensuite.
/// </summary>
internal static class FrontiereSceneScenarios
{
    private const float Tolerance = 0.001f;

    // Noms réels des matériaux des GLB de chaque circuit (JSON du GLB), classés à la main avec les expressions de materials_look.json
    // (clé families, première expression qui trouve le nom, Regex CultureInvariant) : SurfaceFamilies.Read / Classify (Godot ~38, ~209).
    private sealed record StageExpected(string Id, (string Name, SurfaceFamily? Family)[] Materials, float? Exposure, float? Ssao, float Contact,
        int UnderpassCount, Underpass? FirstUnderpass, int RibbonCount);

    private static readonly StageExpected[] Stages =
    [
        new("sebring",
            [("SEBRINGWINDOWS_REFLEC_1", SurfaceFamily.Vitrage), ("SEBRING_ARMCO_1", SurfaceFamily.Metal), ("PITTENTS_1", SurfaceFamily.Toile),
             ("SEBRING_TYREBARRIERFRONT_1", SurfaceFamily.Pneus), ("GRAVELYBANNER1", null)],
            0.95f, 1.2f, 0.6f, 0, null, 820),
        new("daytona",
            [("barr_twall_new_001_diff", SurfaceFamily.Beton), ("co_tire_002_diff", SurfaceFamily.Pneus), ("bldg_dayt_roof_comn_002_diff", SurfaceFamily.Tole),
             ("veh_na_firetruck_01_diff", SurfaceFamily.Vehicule), ("rgba051006ff", null)],
            0.95f, null, 0f, 0, null, 169),
    ];

    public static void VerifyAppearance()
    {
        IContentStore store = new FrozenLookStore(TestPaths.Content);
        foreach (StageExpected expected in Stages)
        {
            string id = expected.Id;
            SurfaceFamilyRules rules = SurfaceFamilyRules.Read(store, id);
            foreach ((string name, SurfaceFamily? family) in expected.Materials)
                Require(rules.Classify(name) == family, $"{id} : famille de {name}");

            StageLookSettings look = StageLookSettings.Read(store, id);
            Require(Equal(look.Exposure, expected.Exposure), $"{id} : exposure");
            Require(Equal(look.SsaoIntensity, expected.Ssao), $"{id} : ssaoIntensity");
            Require(MathF.Abs(look.ContactShadows - expected.Contact) < 1e-6f, $"{id} : contactShadows");
            Require(look.ShadowAtlasHaut is null, $"{id} : shadowAtlasHaut absent");

            Underpass[] passes = Underpass.Read(store, id);
            Require(passes.Length == expected.UnderpassCount, $"{id} : {passes.Length} passages au lieu de {expected.UnderpassCount}");
            if (expected.FirstUnderpass is { } first)
            {
                Underpass got = passes[0];
                Require(MathF.Abs(got.Station - first.Station) < 1e-4f, $"{id} : station du passage");
                Require(Vector3.Distance(got.CenterMeters, first.CenterMeters) < Tolerance, $"{id} : centre du passage");
                Require(Vector3.Distance(got.Forward, first.Forward) < 1e-4f, $"{id} : direction du passage");
                Require(got.LengthMeters == first.LengthMeters && got.WidthMeters == first.WidthMeters && got.CeilingMeters == first.CeilingMeters
                    && got.SkewMeters == first.SkewMeters && got.Ambient == first.Ambient, $"{id} : dimensions du passage");
            }

            Ribbon[] ribbons = RibbonLayout.Read(store, id);
            // Le compte ne porte que sur les types de ribbons.json (antérieurs à WallFoot) ; les bandes de wallfoot.json sont vérifiées à part.
            int legacy = 0;
            foreach (Ribbon ribbon in ribbons)
            {
                if (ribbon.Kind < RibbonKind.WallFoot) { legacy++; continue; }
                Vector3[][] rows = ribbon.RowsMeters ?? [];
                Require(rows.Length >= 2 && rows[0].Length >= 2, $"{id} : bande {ribbon.Kind} sans deux lignes de deux points");
                Require(rows.All(row => row.Length == rows[0].Length), $"{id} : bande {ribbon.Kind} aux lignes de longueurs différentes");
                Require(ribbon.PointsMeters.SequenceEqual(rows[0]), $"{id} : bande {ribbon.Kind} dont les points ne sont pas la première ligne");
            }
            Require(legacy == expected.RibbonCount, $"{id} : {legacy} rubans au lieu de {expected.RibbonCount}");
        }
    }

    /// <summary>
    /// <c>look.render</c> : valeurs des quatre circuits gelés (un bloc par moteur, mêmes sept clés), lecture bornée
    /// (valeur hors bornes ramenée aux bornes, clé absente nulle, moteur absent absent du dictionnaire).
    /// </summary>
    public static void VerifyRenderLook()
    {
        IContentStore store = new FrozenLookStore(TestPaths.Content);
        RenderLookSettings unreal = new(0f, 2.5f, 0.80f, 0.40f, 1f, 0.65f, 0.12f);
        foreach (string id in new[] { "sebring", "long_beach", "daytona", "road_atlanta" })
        {
            // Long Beach : lumière de Godot calée sur la photo (plan 124, prompt 06) ; les autres circuits gardent les valeurs neutres.
            RenderLookSettings godot = new(0f, id == "long_beach" ? 0.5f : 1f, 1f, 0f, 1.06f, 1f, 0.15f);
            IReadOnlyDictionary<string, RenderLookSettings> render = StageLookSettings.Read(store, id).RenderByEngine;
            Require(render.Count == 2, $"{id} : un bloc par moteur");
            Require(render.TryGetValue("unreal", out RenderLookSettings u) && u == unreal, $"{id} : bloc unreal");
            Require(render.TryGetValue("godot", out RenderLookSettings g) && g == godot, $"{id} : bloc godot");
        }

        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-look-render-"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, StageCatalog.PackageDirectory("limites")));
            File.WriteAllText(Path.Combine(root, StageCatalog.PackageDirectory("limites"), "materials_look.json"),
                """{"version": 2, "look": {"render": {"unreal": {"exposureEv": 9, "skyLuminance": 0, "toneSlope": 5, "toneToe": -1, "contrast": 0, "shadowContrast": 9, "vignette": 3}, "godot": {"contrast": 1.5}}}}""");
            IReadOnlyDictionary<string, RenderLookSettings> bounded = StageLookSettings.Read(new DirectoryContentStore(root), "limites").RenderByEngine;
            Require(bounded.Count == 2, "limites : deux moteurs");
            Require(bounded["unreal"] == new RenderLookSettings(3f, 0.1f, 1.5f, 0f, 0.5f, 1.5f, 1f), "limites : valeurs ramenées aux bornes");
            Require(bounded["godot"] == new RenderLookSettings(null, null, null, null, 1.5f, null, null), "limites : clés absentes nulles");
            Require(!bounded.ContainsKey("unity"), "limites : moteur absent");
            Require(StageLookSettings.Read(new DirectoryContentStore(root), "inconnu").RenderByEngine.Count == 0, "sans fichier : aucun réglage");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    /// <summary>
    /// Matrices de couleur (plan 124, contrat-couleur.md) : cas de référence du contrat, bornes, clés absentes ; sur le contenu des quatre
    /// circuits (sans valeur recopiée), chaque calque <c>RoadTone</c> publie la matrice de <see cref="ColorTone.Matrix"/> pour ses clés relues
    /// dans le JSON, et <c>Grass</c> et <c>Foliage</c> sont publiés si et seulement si leur bloc d'auteur est à valeurs utiles.
    /// </summary>
    public static void VerifyColorMatrices()
    {
        Require(ColorTone.Matrix(null, null, null) is null && ColorTone.Matrix(1f, 1f, (1f, 1f, 1f)) is null, "matrice : clés absentes ou par défaut -> null");
        RequireMatrix(ColorTone.Matrix(0.78f, null, null), [0.57891f, 0, 0, 0, 0.57891f, 0, 0, 0, 0.57891f], "albedo 0,78");
        RequireMatrix(ColorTone.Matrix(0.72f, null, null), [0.48544f, 0, 0, 0, 0.48544f, 0, 0, 0, 0.48544f], "albedo 0,72");
        RequireMatrix(ColorTone.Matrix(0.9f, 0.5f, null), [0.48086f, 0.28362f, 0.02863f, 0.08431f, 0.68017f, 0.02863f, 0.08431f, 0.28362f, 0.42519f], "gain 0,9 saturation 0,5");
        RequireMatrix(ColorTone.Matrix(null, null, (0.9f, 1f, 1.1f)), [0.79311f, 0, 0, 0, 1f, 0, 0, 0, 1.23329f], "teinte 0,9 ; 1 ; 1,1");
        Require(MathF.Abs(ColorTone.Linear(0.78f) - 0.57891f) < 1e-4f, "tintScale 0,78 -> 0,57891");

        ColorMatrix applied = ColorTone.Matrix(0.9f, 0.5f, null)!.Value;
        (float r, float g, float b) = (0.10f, 0.20f, 0.04f);
        float[] got = [applied.M00 * r + applied.M01 * g + applied.M02 * b, applied.M10 * r + applied.M11 * g + applied.M12 * b,
            applied.M20 * r + applied.M21 * g + applied.M22 * b];
        float[] expectedColor = [0.10596f, 0.14561f, 0.08216f];
        for (int i = 0; i < 3; i++) Require(MathF.Abs(got[i] - expectedColor[i]) < 1e-4f, $"matrice appliquée à (0,10 ; 0,20 ; 0,04) : composante {i}");

        // Bornes : gain 0,3 à 1,5 ; saturation 0 à 1,5 ; teinte 0,5 à 1,5.
        Require(ColorTone.Matrix(9f, 1f, null) is { } high && MathF.Abs(high.M00 - MathF.Pow(1.5f, 2.2f)) < 1e-4f, "gain borné à 1,5");
        Require(ColorTone.Matrix(0f, 1f, null) is { } low && MathF.Abs(low.M11 - MathF.Pow(0.3f, 2.2f)) < 1e-4f, "gain borné à 0,3");
        Require(ColorTone.Matrix(null, 9f, null) is { } sat && MathF.Abs(sat.M00 - (1.5f + (1f - 1.5f) * 0.2126f)) < 1e-4f, "saturation bornée à 1,5");
        Require(ColorTone.Matrix(null, -3f, null) is { } grey && MathF.Abs(grey.M01 - 0.7152f) < 1e-4f && MathF.Abs(grey.M00 - 0.2126f) < 1e-4f, "saturation bornée à 0");
        Require(ColorTone.Matrix(null, null, (9f, 0f, 1f)) is { } tinted && MathF.Abs(tinted.M00 - MathF.Pow(1.5f, 2.2f)) < 1e-4f
            && MathF.Abs(tinted.M11 - MathF.Pow(0.5f, 2.2f)) < 1e-4f, "teinte bornée à 0,5 et 1,5");

        // Lecture du vocabulaire : bornes, clés absentes, blocs de végétation.
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-look-color-"));
        try
        {
            string file = Path.Combine(root, StageCatalog.PackageDirectory("limites"), "materials_look.json");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, """
                {"version": 2,
                 "layers": [{"kind": "RoadTone", "match": ["a"], "albedo": 9, "saturation": 9, "tint": [9, 0, 1]},
                            {"kind": "RoadTone", "match": ["b"], "roughness": 0.5},
                            {"kind": "SoilDetail", "match": ["c"], "tintScale": 0.78}],
                 "vegetation": {"grass": {"gain": 0.9, "saturation": 0.5}, "foliage": {"tint": [0.9, 1, 1.1]}}}
                """);
            StageVocabulary vocabulary = StageVocabulary.Read(new DirectoryContentStore(root), "limites", [], []);
            RequireMatrix(vocabulary.Layers[0].Color, MatrixValues(ColorTone.Matrix(1.5f, 1.5f, (1.5f, 0.5f, 1f))), "limites : calque aux bornes");
            Require(vocabulary.Layers[1].Color is null, "limites : calque sans clé de couleur -> null");
            Require(vocabulary.Layers[2].TintScale is { } scale && MathF.Abs(scale - 0.57891f) < 1e-4f, "limites : tintScale publié en facteur linéaire");
            RequireMatrix(vocabulary.Grass, [0.48086f, 0.28362f, 0.02863f, 0.08431f, 0.68017f, 0.02863f, 0.08431f, 0.28362f, 0.42519f], "limites : herbe");
            RequireMatrix(vocabulary.Foliage, [0.79311f, 0, 0, 0, 1f, 0, 0, 0, 1.23329f], "limites : feuillage");

            File.WriteAllText(file, """{"version": 2, "vegetation": {"alphaCutoffFloor": 0.25}}""");
            StageVocabulary plain = StageVocabulary.Read(new DirectoryContentStore(root), "limites", [], []);
            Require(plain.Grass is null && plain.Foliage is null && plain.AlphaCutoffFloor == 0.25f, "limites : herbe et feuillage absents -> null");
        }
        finally
        {
            Directory.Delete(root, true);
        }

        // Quatre circuits : les clés relues dans le JSON redonnent la matrice publiée.
        IContentStore store = Store();
        foreach (string id in new[] { "sebring", "long_beach", "daytona", "road_atlanta" })
        {
            using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(
                File.ReadAllBytes(Path.Combine(TestPaths.Content, StageCatalog.PackageDirectory(id), "materials_look.json")));
            System.Text.Json.JsonElement json = document.RootElement;
            RacingGame.Host.StageSceneInfo scene = RacingGame.Host.SessionInfoBuilder.StageScene(store, id) ?? throw new InvalidOperationException($"{id} : description illisible");
            RacingGame.Host.SurfaceLayer[] published = [.. scene.Look!.Layers.Where(l => l.Kind == RacingGame.Host.SurfaceLayerKind.RoadTone)];
            System.Text.Json.JsonElement[] authored = json.TryGetProperty("layers", out System.Text.Json.JsonElement layers)
                ? [.. layers.EnumerateArray().Where(l => l.GetProperty("kind").GetString() == "RoadTone")] : [];
            Require(published.Length == authored.Length, $"{id} : {published.Length} calques RoadTone publiés pour {authored.Length} écrits");
            for (int i = 0; i < authored.Length; i++)
                RequireMatrix(Convert(published[i].Color), MatrixValues(ColorTone.Matrix(Key(authored[i], "albedo"), Key(authored[i], "saturation"), Triple(authored[i]))),
                    $"{id} : calque RoadTone {i}");
            System.Text.Json.JsonElement vegetation = default;
            bool hasVegetation = json.TryGetProperty("vegetation", out vegetation);
            foreach ((string name, RacingGame.Host.ColorMatrix? matrix) in new[] { ("grass", scene.Look.Vegetation?.Grass), ("foliage", scene.Look.Vegetation?.Foliage) })
            {
                bool block = hasVegetation && vegetation.TryGetProperty(name, out System.Text.Json.JsonElement authoredBlock)
                    && ColorTone.Matrix(Key(authoredBlock, "gain"), Key(authoredBlock, "saturation"), Triple(authoredBlock)) is not null;
                Require(block == matrix.HasValue, $"{id} : vegetation.{name} publié seulement avec son bloc d'auteur");
            }
        }

        static float? Key(System.Text.Json.JsonElement e, string key) => e.TryGetProperty(key, out System.Text.Json.JsonElement v) ? v.GetSingle() : null;
        static (float, float, float)? Triple(System.Text.Json.JsonElement e) =>
            e.TryGetProperty("tint", out System.Text.Json.JsonElement t) ? (t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : null;
        static ColorMatrix? Convert(RacingGame.Host.ColorMatrix? m) => m is { } c ? new ColorMatrix(c.M00, c.M01, c.M02, c.M10, c.M11, c.M12, c.M20, c.M21, c.M22) : null;
    }

    private static float[]? MatrixValues(ColorMatrix? m) => m is { } c ? [c.M00, c.M01, c.M02, c.M10, c.M11, c.M12, c.M20, c.M21, c.M22] : null;

    private static void RequireMatrix(ColorMatrix? actual, float[]? expected, string what)
    {
        if (expected is null) { Require(actual is null, $"matrice {what} : null attendu"); return; }
        Require(actual is not null, $"matrice {what} : absente");
        float[] values = MatrixValues(actual)!;
        for (int i = 0; i < 9; i++) Require(MathF.Abs(values[i] - expected[i]) < 1e-4f, $"matrice {what} : terme {i} = {values[i]} au lieu de {expected[i]}");
    }

    // Hachage : entrées fixes, valeurs calculées à la main avec GrassBlades.Hash ~454 (LCG 1103515245, masque 0xFFFFFF) en arithmétique 32 bits.
    private static readonly (int X, int Z, int Salt, uint Hash)[] Hashes =
    [
        (0, 0, 0, 0u), (1, 2, 3, 16064359u), (-5, 7, 1, 3728457u), (100, -100, 4, 7600898u), (12345, -6789, 2, 13602107u), (-1, -1, -1, 6223173u),
    ];

    // HashChunk ~454 de RoadScatter : octets i -> (i * 37 + 11) & 0xFF, 2 stations de largeur 4, 2 cellules latérales ; FNV-1a 64 bits, 1099511628211.
    private static readonly (int First, int End, ulong Hash)[] ChunkHashes =
    [
        (0, 8, 4785450659604973381UL), (2, 7, 8129291856818672433UL), (3, 3, 14695981039346656037UL),
    ];

    public static void VerifyPlacement()
    {
        foreach ((int x, int z, int salt, uint hash) in Hashes)
        {
            Require(ScatterHash.Hash(x, z, salt) == hash, $"Hash({x},{z},{salt}) au lieu de {hash}");
            Require(ScatterHash.Unit(x, z, salt) == hash / 16777216f, $"Unit({x},{z},{salt})");
        }
        byte[] rgb = new byte[48];
        for (int i = 0; i < rgb.Length; i++) rgb[i] = (byte)((i * 37 + 11) & 0xFF);
        foreach ((int first, int end, ulong hash) in ChunkHashes)
            Require(ScatterHash.HashChunk(rgb, first, end, 2, 4) == hash, $"HashChunk({first},{end})");

        // GrassBlades.cs ~19-24 : constantes de l'herbe.
        GrassLayout grass = GrassLayout.Default;
        Require(grass.ChunkMeters == 6f && grass.RadiusMeters == 50f && grass.EdgeStartMeters == 28f && grass.EdgeEndMeters == 45f && grass.MarginMeters == 3f && grass.ShadowMeters == 5f
            && grass.FullDensityMeters == 9f && grass.SparseDensityMeters == 25f && grass.FarDensity == 0.15f && grass.EdgeDensity == 0.06f
            && grass.PointsPerSide == 48 && grass.BladesPerTuft == 8 && grass.Step == 16, "GrassLayout.Default");

        IContentStore store = Store();
        // vegetation.json de sebring : 6606 arbres, tous modèles présents ; premier : laurel_oak v1, Godot (-763.92, -1.38, 298.94) -> ISO (-298.94, 763.92, -1.38).
        PlantInstance[] plants = VegetationLayout.Read(store, "sebring");
        Require(plants.Length == 6606, $"{plants.Length} plantes au lieu de 6606");
        Require(plants[0].Species == "laurel_oak" && plants[0].Variant == 1, "première plante : espèce et variante");
        Require(Vector3.Distance(plants[0].PositionMeters, new Vector3(-298.94f, 763.92f, -1.38f)) < Tolerance, "première plante : position");

        // TracksideField.TryAttach ~51 : trackside.json (56 489) + dressing.json (934), aucun horizon.json ; tous les modèles existent ; LOD 30 et 90 (~20).
        // Les petits objets wf_* du pied de mur (wallfoot.json, plan 94) ne sont pas comptés : leur nombre suit le semis.
        TracksideInstance[] trackside = [.. TracksideLayout.Read(store, "sebring").Where(t => !t.Asset.StartsWith("wf_", StringComparison.Ordinal))];
        Require(trackside.Length == 57423, $"{trackside.Length} éléments de bord de piste au lieu de 57423");
        Require(TracksideLayout.NearLodMeters == 30f && TracksideLayout.FarLodMeters == 90f, "LOD du bord de piste");
    }

    // Vehicle model.tscn, repère Godot -> ISO (x = -z, y = -x, z = y) : relevés à la main sur le fichier (nœuds DriverEye et SteeringWheel,
    // position ou 3 dernières valeurs du Transform3D) ; noms de roue : VehicleModelNormalizer.gd WHEEL_NAMES (~17).
    private static readonly Dictionary<string, (Vector3 Eye, Vector3 Steering)> Vehicles = new()
    {
        ["2024_porsche_992_gt3_r"] = (new Vector3(-0.32f, 0.285f, 0.93f), new Vector3(0.186f, 0.292f, 0.7f)),
        ["indycar_2026_road"] = (new Vector3(0.17f, 0f, 0.80f), new Vector3(0.574792f, 0f, 0.556851f)),
        ["mercedes_amg_gt3"] = (new Vector3(-0.55f, 0.4f, 0.93f), new Vector3(-0.2057f, 0.3984f, 0.7098f)),
        ["porsche_992_gt3_cup"] = (new Vector3(-0.2295f, 0.3229f, 0.9578f), new Vector3(0.2516f, 0.341f, 0.7517f)),
    };

    private static readonly string[] WheelNames = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];

    public static void VerifyVehicle()
    {
        IContentStore store = Store();
        IReadOnlyList<string> folders = store.ListDirectories("vehicles");
        Require(folders.Count == Vehicles.Count, $"{folders.Count} voitures au lieu de {Vehicles.Count}");
        foreach (string id in folders)
        {
            Require(Vehicles.TryGetValue(id, out (Vector3 Eye, Vector3 Steering) expected), $"voiture inattendue : {id}");
            VehicleSceneDescription scene = VehicleSceneDescription.Describe(store, id);
            Require(Vector3.Distance(scene.DriverEyeMeters, expected.Eye) < Tolerance, $"{id} : DriverEye");
            Require(Vector3.Distance(scene.SteeringPivotMeters, expected.Steering) < Tolerance, $"{id} : pivot du volant");
            Require(scene.WheelNodes.SequenceEqual(WheelNames), $"{id} : nœuds de roue");
        }
    }

    private static IContentStore Store() => new DirectoryContentStore(TestPaths.Content);

    private static bool Equal(float? actual, float? expected) =>
        actual is null ? expected is null : expected is not null && MathF.Abs(actual.Value - expected.Value) < 1e-6f;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
