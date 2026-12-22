using RacingGame.Physics;
using System.Text;
using System.Text.RegularExpressions;
using RacingGame.Host;

namespace RacingGame.Host.Tests;

/// <summary>
/// Plan 82 : garde-fou des réglages graphiques fins. Le catalogue publie chaque réglage et chaque effet selon le moteur ; chaque
/// client traite un <c>case</c> par réglage qui le concerne et que l'hôte n'applique pas lui-même.
/// </summary>
internal static class RenduReglagesScenarios
{
    private static readonly string[] RenderGroups = ["render-image", "render-light", "render-world", "render-mirrors"];

    // ---- catalogue par moteur ----

    public static void VerifyCatalog()
    {
        List<string> errors = [];
        foreach (HostEngine engine in new[] { HostEngine.Godot, HostEngine.Unreal })
        {
            string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-rendu-"));
            string dir = Directory.CreateDirectory(Path.Combine(root, engine.ToString())).FullName;
            try
            {
                CheckCatalog(engine, dir, errors);
            }
            finally
            {
                try { Directory.Delete(root, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        Require(errors.Count == 0, string.Join(" ; ", errors));
    }

    private static void CheckCatalog(HostEngine engine, string dir, List<string> errors)
    {
        DirectoryHostContent content = new(GameHostScenarios.FindClientRoot(), dir, engine);
        OptionCatalog catalog = OptionCatalog.Open(content);
        foreach (string group in RenderGroups)
            if (!catalog.Groups.Contains(group)) errors.Add($"{engine} : groupe {group} absent");

        foreach (HostRenderSetting setting in Enum.GetValues<HostRenderSetting>())
        {
            string id = RenderSettingTable.OptionId(setting);
            OptionDescriptor? d = catalog.Descriptors.FirstOrDefault(x => x.Id == id);
            if (d is null) { errors.Add($"{engine} : {id} absent du catalogue"); continue; }
            if (d.Kind != OptionKind.Choice || d.Apply != OptionApply.NextStart || d.Group != RenderSettingTable.Group(setting))
                errors.Add($"{engine} : {id} descripteur {d.Kind}/{d.Apply}/{d.Group}, attendu Choice/NextStart/{RenderSettingTable.Group(setting)}");
            OptionState state = catalog.GetState(id);
            if (state.Visible != RenderSettingTable.AppliesTo(setting, engine)) errors.Add($"{engine} : {id} Visible = {state.Visible}");
            string[] expected = ["auto", .. RenderSettingTable.Choices(setting).Select(c => c.Id)];
            if (!state.Choices.Select(c => c.Id).SequenceEqual(expected)) errors.Add($"{engine} : {id} choix différents de la table");
        }

        foreach (HostRenderEffect effect in Enum.GetValues<HostRenderEffect>())
        {
            string id = "render.fx." + effect.ToString().ToLowerInvariant();
            if (!catalog.Descriptors.Any(x => x.Id == id)) { errors.Add($"{engine} : {id} absent du catalogue"); continue; }
            bool visible = !RenderSettingTable.GodotOnlyEffects.Contains(effect) || engine == HostEngine.Godot;
            if (catalog.GetState(id).Visible != visible) errors.Add($"{engine} : {id} Visible attendu {visible}");
        }

        string scale = RenderSettingTable.OptionId(HostRenderSetting.ResolutionScale);
        if (!catalog.Descriptors.Any(x => x.Id == scale)) return;
        if (catalog.Set(scale, OptionValue.Of("85")).Status == OptionSetStatus.Rejected
            || HostSettings.Open(dir).RenderSetting(HostRenderSetting.ResolutionScale) != 85) errors.Add($"{engine} : Set 85 non relu");
        catalog.Set(scale, OptionValue.Of("auto"));
        if (HostSettings.Open(dir).RenderSetting(HostRenderSetting.ResolutionScale) != HostRenderSettingValues.Auto)
            errors.Add($"{engine} : Set auto non relu (-1 attendu)");

        HostRenderSetting mirrorRefresh = engine == HostEngine.Godot ? HostRenderSetting.GodotMirrorRefresh : HostRenderSetting.UnrealMirrorRefresh;
        HostRenderSetting mirrorFog = engine == HostEngine.Godot ? HostRenderSetting.GodotMirrorVolumetricFog : HostRenderSetting.UnrealMirrorVolumetricFog;
        catalog.Set("render.quality", OptionValue.Of(nameof(HostRenderQuality.Ultra)));
        string refresh = RenderSettingTable.OptionId(mirrorRefresh);
        string fog = RenderSettingTable.OptionId(mirrorFog);
        if (catalog.GetState(refresh).Choices[0].Label != "Auto (Ultra) : À tour de rôle"
            || catalog.GetState(fog).Choices[0].Label != "Auto (Ultra) : Coupé")
            errors.Add($"{engine} : l'Ultra doit garder les défauts légers des rétroviseurs");
        if (catalog.Set(fog, OptionValue.Of("1")).Status == OptionSetStatus.Rejected
            || HostSettings.Open(dir).RenderSetting(mirrorFog) != 1)
            errors.Add($"{engine} : activation du brouillard volumétrique des rétroviseurs non relue");

        if (engine == HostEngine.Unreal)
        {
            string resolution = RenderSettingTable.OptionId(HostRenderSetting.UnrealMirrorResolution);
            string distance = RenderSettingTable.OptionId(HostRenderSetting.UnrealMirrorDistance);
            string size = RenderSettingTable.OptionId(HostRenderSetting.UnrealMirrorQuality);
            if (catalog.GetState(resolution).Choices[0].Label != "Auto (Ultra) : 100 %"
                || catalog.GetState(distance).Choices[0].Label != "Auto (Ultra) : 600 m"
                || catalog.GetState(size).Choices[0].Label != "Auto (Ultra) : Adaptée à la glace")
                errors.Add("Unreal : Auto doit adapter la taille à la glace, à 100 % et à 600 m");
        }
    }

    /// <summary>Plan 93 : « Performances graphiques » masquées par défaut, réglables par <c>render.set.perf_overlay</c>.</summary>
    public static void VerifyPerfOverlay()
    {
        List<string> errors = [];
        foreach (HostEngine engine in new[] { HostEngine.Godot, HostEngine.Unreal })
        {
            string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-perf-"));
            string dir = Directory.CreateDirectory(Path.Combine(root, engine.ToString())).FullName;
            try
            {
                DirectoryHostContent content = new(GameHostScenarios.FindClientRoot(), dir, engine);
                OptionCatalog catalog = OptionCatalog.Open(content);
                const string id = "render.set.perf_overlay";
                OptionDescriptor? d = catalog.Descriptors.FirstOrDefault(x => x.Id == id);
                if (d is null) { errors.Add($"{engine} : {id} absent du catalogue"); continue; }
                if (d.Group != "render-image") errors.Add($"{engine} : {id} groupe {d.Group}, attendu render-image");
                if (!catalog.GetState(id).Visible) errors.Add($"{engine} : {id} non visible");
                if (HostSettings.Open(dir).RenderSetting(HostRenderSetting.PerfOverlay) != HostRenderSettingValues.Auto)
                    errors.Add($"{engine} : défaut différent de Auto (masqué)");
                catalog.Set(id, OptionValue.Of("1"));
                if (HostSettings.Open(dir).RenderSetting(HostRenderSetting.PerfOverlay) != 1) errors.Add($"{engine} : Set 1 non relu");
                catalog.Set(id, OptionValue.Of("0"));
                if (HostSettings.Open(dir).RenderSetting(HostRenderSetting.PerfOverlay) != 0) errors.Add($"{engine} : Set 0 non relu");
            }
            finally
            {
                try { Directory.Delete(root, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        Require(errors.Count == 0, string.Join(" ; ", errors));
    }

    // ---- préréglages décidés par l'hôte (plan 128) ----

    /// <summary>Valeurs de contrat-reglages.md (Bas, Moyen, Haut, Ultra) ; Unreal reprend Godot sauf indication.</summary>
    private static readonly (HostRenderSetting Setting, int[] Godot, int[]? Unreal)[] Decided =
    [
        (HostRenderSetting.ResolutionScale, [50, 59, 67, 77], [50, 59, 67, 100]),
        (HostRenderSetting.GodotUpscaler, [1, 2, 2, 2], null),
        (HostRenderSetting.FrameRateLimit, [60, 90, 120, 0], [60, 90, 120, 0]),
        (HostRenderSetting.GodotMirrorResolution, [50, 75, 75, 100], null),
        (HostRenderSetting.UnrealMirrorResolution, [50, 75, 75, 100], [50, 75, 75, 100]),
        (HostRenderSetting.GodotBodyReflectionRefresh, [0, 6, 6, 2], null),
        (HostRenderSetting.MirrorCadence, [3, 2, 2, 1], [3, 2, 2, 1]),
        (HostRenderSetting.MirrorContent, [1, 1, 1, 0], [1, 1, 1, 0]),
        (HostRenderSetting.MirrorShadows, [0, 0, 0, 1], [0, 0, 0, 1]),
        (HostRenderSetting.StaticShadows, [1, 1, 1, 0], [1, 1, 1, 0]),
        (HostRenderSetting.SunShadowCascades, [2, 2, 2, 4], [2, 2, 2, 4]),
        (HostRenderSetting.SunShadowDistance, [80, 150, 150, 325], [80, 150, 150, 325]),
    ];

    /// <summary>Plan 128 : l'hôte décide le préréglage de chaque réglage migré, par qualité et par moteur ; un choix enregistré prime.</summary>
    public static void VerifyDecidedPresets()
    {
        List<string> errors = [];
        foreach ((HostRenderSetting setting, int[] godot, int[]? unreal) in Decided)
        {
            foreach (HostEngine engine in new[] { HostEngine.Godot, HostEngine.Unreal })
            {
                int[]? expected = engine == HostEngine.Godot ? (RenderSettingTable.AppliesTo(setting, engine) ? godot : null)
                    : RenderSettingTable.AppliesTo(setting, engine) ? unreal ?? godot : null;
                for (int q = 0; q < 4; q++)
                {
                    HostRenderQuality quality = (HostRenderQuality)q;
                    int value = RenderSettingTable.Effective(setting, quality, HostRenderSettingValues.Auto, engine);
                    int want = expected?[q] ?? HostRenderSettingValues.Auto;
                    if (value != want) errors.Add($"{setting} {engine} {quality} : {value} (attendu {want})");
                    if (RenderSettingTable.PresetValue(setting, quality, engine) != want) errors.Add($"{setting} {engine} {quality} : PresetValue différent d'Effective");
                    if (expected is not null && value == HostRenderSettingValues.Auto) errors.Add($"{setting} {engine} {quality} : Auto rendu pour un réglage migré");
                    if (expected is not null && !RenderSettingTable.IsAllowed(setting, value)) errors.Add($"{setting} {engine} {quality} : {value} absent des choix");
                    if (RenderSettingTable.Effective(setting, quality, 85, engine) != 85) errors.Add($"{setting} {engine} {quality} : le choix enregistré ne prime pas");
                }
                if (expected is not null && !RenderSettingTable.IsDecidedByHost(setting))
                    errors.Add($"{setting} : IsDecidedByHost faux");
            }
        }
        // GodotBodyReflectionRefresh propose 0, 1, 2, 4, 6.
        if (!RenderSettingTable.Choices(HostRenderSetting.GodotBodyReflectionRefresh).Select(c => c.Id).SequenceEqual(["0", "1", "2", "4", "6"]))
            errors.Add("GodotBodyReflectionRefresh : choix attendus 0, 1, 2, 4, 6");

        // EffectiveRenderSetting : même valeur par HostSettings ; sous Godot, GodotShadowDistance choisi prime sur SunShadowDistance.
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-decide-"));
        try
        {
            foreach (HostEngine engine in new[] { HostEngine.Godot, HostEngine.Unreal })
            {
                string dir = Directory.CreateDirectory(Path.Combine(root, engine.ToString())).FullName;
                HostSettings settings = HostSettings.Open(dir, engine);
                settings.SetRenderQuality(HostRenderQuality.High);
                int scale = settings.EffectiveRenderSetting(HostRenderSetting.ResolutionScale);
                if (scale != 67) errors.Add($"{engine} : ResolutionScale Haut {scale} (attendu 67)");
                settings.SetRenderSetting(HostRenderSetting.ResolutionScale, 85);
                if (settings.EffectiveRenderSetting(HostRenderSetting.ResolutionScale) != 85) errors.Add($"{engine} : choix 85 non rendu");
                if (settings.EffectiveRenderSetting(HostRenderSetting.SunShadowDistance) != 150) errors.Add($"{engine} : SunShadowDistance Haut != 150");
                settings.SetRenderSetting(HostRenderSetting.GodotShadowDistance, 500);
                int distance = settings.EffectiveRenderSetting(HostRenderSetting.SunShadowDistance);
                int wantDistance = engine == HostEngine.Godot ? 500 : 150;
                if (distance != wantDistance) errors.Add($"{engine} : SunShadowDistance avec GodotShadowDistance 500 : {distance} (attendu {wantDistance})");
                settings.SetRenderSetting(HostRenderSetting.SunShadowDistance, 200);
                distance = settings.EffectiveRenderSetting(HostRenderSetting.SunShadowDistance);
                wantDistance = engine == HostEngine.Godot ? 500 : 200;
                if (distance != wantDistance) errors.Add($"{engine} : SunShadowDistance 200 et GodotShadowDistance 500 : {distance} (attendu {wantDistance})");
                if (engine == HostEngine.Unreal && settings.EffectiveRenderSetting(HostRenderSetting.GodotUpscaler) != HostRenderSettingValues.Auto)
                    errors.Add("Unreal : GodotUpscaler doit rester Auto (hors moteur)");
            }
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        Require(errors.Count == 0, string.Join(" ; ", errors));
    }

    /// <summary>Niveau du décor : Complet par défaut (aucun changement), Minimal et Réduit donnent la formule du cœur, le réglage fin prime.</summary>
    public static void VerifySceneryLevel()
    {
        HostRenderSetting[] fine = [.. SceneryLevels.Settings];
        (HostRenderSetting Setting, int Minimal, int Reduced)[] expected =
        [
            (HostRenderSetting.VegetationDistance, 50, 75), (HostRenderSetting.GrassDensity, 25, 50),
            (HostRenderSetting.GodotSceneryDetail, 12, 25), (HostRenderSetting.GodotSceneryDistance, 100, 400),
            (HostRenderSetting.TracksideScatter, 0, 50), (HostRenderSetting.TracksideDistance, 30, 60),
            (HostRenderSetting.TracksideShadows, 0, 1), (HostRenderSetting.TracksideFarLimit, 150, 250),
        ];
        List<string> errors = [];
        if (!fine.OrderBy(s => s).SequenceEqual(expected.Select(e => e.Setting).OrderBy(s => s))) errors.Add("réglages pilotés différents");
        foreach ((HostRenderSetting setting, int minimal, int reduced) in expected)
        {
            if (SceneryLevels.Value(SceneryLevels.Minimal, setting) != minimal) errors.Add($"{setting} Minimal != {minimal}");
            if (SceneryLevels.Value(SceneryLevels.Reduced, setting) != reduced) errors.Add($"{setting} Réduit != {reduced}");
            if (SceneryLevels.Value(SceneryLevels.Complete, setting) != HostRenderSettingValues.Auto) errors.Add($"{setting} Complet != Auto");
            foreach (int v in new[] { minimal, reduced })
                if (!RenderSettingTable.IsAllowed(setting, v)) errors.Add($"{setting} : {v} hors des choix");
        }
        if (SceneryLevels.Value(SceneryLevels.Minimal, HostRenderSetting.ParticleDensity) != HostRenderSettingValues.Auto) errors.Add("réglage non piloté");
        if (RenderSettingTable.Label(HostRenderSetting.SceneryLevel).Length == 0 || RenderSettingTable.Label(HostRenderSetting.TracksideDistance).Length == 0)
            errors.Add("libellés absents");
        if (!Enum.GetValues<HostRenderSetting>().Select(s => ((int)s, s)).Contains((122, HostRenderSetting.SceneryLevel))
            || !Enum.GetValues<HostRenderSetting>().Select(s => ((int)s, s)).Contains((123, HostRenderSetting.TracksideDistance))) errors.Add("rangs 122 et 123");
        if (!RenderSettingTable.Choices(HostRenderSetting.SceneryLevel).Select(c => c.Id).SequenceEqual(["0", "1", "2"])) errors.Add("choix du niveau");
        if (!RenderSettingTable.Choices(HostRenderSetting.TracksideDistance).Select(c => c.Id).SequenceEqual(["30", "60", "100", "150"])) errors.Add("choix de la distance");
        if (!RenderSettingTable.AppliesTo(HostRenderSetting.SceneryLevel, HostEngine.Godot) || !RenderSettingTable.AppliesTo(HostRenderSetting.SceneryLevel, HostEngine.Unreal))
            errors.Add("SceneryLevel : les deux moteurs");
        foreach (HostRenderSetting shared in new[] { HostRenderSetting.TracksideDistance, HostRenderSetting.TracksideScatter, HostRenderSetting.TracksideShadows, HostRenderSetting.TracksideFarLimit })
            if (!RenderSettingTable.AppliesTo(shared, HostEngine.Godot) || !RenderSettingTable.AppliesTo(shared, HostEngine.Unreal))
                errors.Add($"{shared} : les deux moteurs");
        // Limite d'affichage du bord de piste : décidée par l'hôte, 400 m sauf Ultra (sans limite), pour les deux moteurs.
        foreach (HostEngine engine in new[] { HostEngine.Godot, HostEngine.Unreal })
            foreach (HostRenderQuality quality in Enum.GetValues<HostRenderQuality>())
                if (RenderSettingTable.Effective(HostRenderSetting.TracksideFarLimit, quality, HostRenderSettingValues.Auto, engine)
                    != (quality == HostRenderQuality.Ultra ? 0 : 400)) errors.Add($"TracksideFarLimit {engine} {quality}");
        if (!Enum.GetValues<HostRenderSetting>().Select(s => ((int)s, s)).Contains((125, HostRenderSetting.TracksideFarLimit))) errors.Add("rang 125");
        if (!Enum.GetValues<HostRenderSetting>().Select(s => ((int)s, s)).Contains((39, HostRenderSetting.TracksideScatter))) errors.Add("rang 39");

        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-scenery-"));
        try
        {
            foreach (HostEngine engine in new[] { HostEngine.Godot, HostEngine.Unreal })
            {
                string dir = Directory.CreateDirectory(Path.Combine(root, engine.ToString())).FullName;
                HostSettings settings = HostSettings.Open(dir, engine);
                foreach (HostRenderQuality quality in Enum.GetValues<HostRenderQuality>())
                {
                    settings.SetRenderQuality(quality);
                    if (settings.RenderSetting(HostRenderSetting.SceneryLevel) != HostRenderSettingValues.Auto) errors.Add($"{engine} {quality} : niveau enregistré par défaut");
                    if (settings.EffectiveRenderSetting(HostRenderSetting.SceneryLevel) != SceneryLevels.Complete) errors.Add($"{engine} {quality} : niveau par défaut != Complet");
                    foreach (HostRenderSetting s in fine)
                        if (settings.EffectiveRenderSetting(s) != RenderSettingTable.Effective(s, quality, HostRenderSettingValues.Auto, engine))
                            errors.Add($"{engine} {quality} {s} : défaut modifié");
                }
                settings.SetRenderQuality(HostRenderQuality.High);
                foreach ((int level, int column) in new[] { (SceneryLevels.Minimal, 0), (SceneryLevels.Reduced, 1) })
                {
                    settings.SetRenderSetting(HostRenderSetting.SceneryLevel, level);
                    foreach ((HostRenderSetting s, int minimal, int reduced) in expected)
                    {
                        int want = RenderSettingTable.AppliesTo(s, engine) ? (column == 0 ? minimal : reduced) : HostRenderSettingValues.Auto;
                        int got = settings.EffectiveRenderSetting(s);
                        if (got != want) errors.Add($"{engine} niveau {level} {s} : {got} (attendu {want})");
                        if (settings.RenderSetting(s) != HostRenderSettingValues.Auto) errors.Add($"{engine} {s} : RenderSetting doit rester brut");
                    }
                }
                // Le choix du réglage fin prime sur le niveau.
                settings.SetRenderSetting(HostRenderSetting.SceneryLevel, SceneryLevels.Minimal);
                settings.SetRenderSetting(HostRenderSetting.VegetationDistance, 150);
                if (settings.EffectiveRenderSetting(HostRenderSetting.VegetationDistance) != 150) errors.Add($"{engine} : choix fin 150 écrasé par le niveau");
                if (settings.EffectiveRenderSetting(HostRenderSetting.GrassDensity) != 25) errors.Add($"{engine} : GrassDensity Minimal != 25");
            }

            // Anciens noms (UnrealTracksideScatter, UnrealTracksideDistance) : relus, puis remplacés au premier choix.
            string legacyDir = Directory.CreateDirectory(Path.Combine(root, "ancien")).FullName;
            File.WriteAllText(Path.Combine(legacyDir, "render-settings.json"),
                """{"version":1,"settings":{"UnrealTracksideScatter":50,"UnrealTracksideDistance":100}}""");
            HostSettings legacySettings = HostSettings.Open(legacyDir, HostEngine.Unreal);
            if (legacySettings.RenderSetting(HostRenderSetting.TracksideScatter) != 50) errors.Add("ancien nom UnrealTracksideScatter non relu");
            if (legacySettings.RenderSetting(HostRenderSetting.TracksideDistance) != 100) errors.Add("ancien nom UnrealTracksideDistance non relu");
            legacySettings.SetRenderSetting(HostRenderSetting.TracksideDistance, 30);
            string written = File.ReadAllText(Path.Combine(legacyDir, "render-settings.json"));
            if (written.Contains("UnrealTracksideDistance", StringComparison.Ordinal) || legacySettings.RenderSetting(HostRenderSetting.TracksideDistance) != 30)
                errors.Add("ancien nom gardé après un choix");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        Require(errors.Count == 0, string.Join(" ; ", errors));
    }

    // ---- deux clients ----

    public static void VerifyBothClients()
    {
        string repo = MateriauxLecture.RepoRoot();
        string godot = string.Join('\n', Directory.GetFiles(GameHostScenarios.FindClientSources(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Replace('\\', '/').Contains("/obj/") && !f.Replace('\\', '/').Contains("/bin/"))
            .SelectMany(f => MateriauxLecture.CodeLines(f, "//")));
        string unrealSource = Path.Combine(repo, "src", "clients", "RacingGame.Client.Unreal", "Source");
        string unreal = Directory.Exists(unrealSource)
            ? string.Join('\n', Directory.GetFiles(unrealSource, "*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".cpp", StringComparison.Ordinal) || f.EndsWith(".h", StringComparison.Ordinal))
                .SelectMany(f => MateriauxLecture.CodeLines(f, "//")))
            : "";
        string header = File.ReadAllText(Path.Combine(repo, "src", "RacingGame.Host.Native", "include", "rg_frame_view.h"));

        List<string> noGodot = [], extraGodot = [], noUnreal = [], extraUnreal = [], noHeader = [];
        foreach (HostRenderSetting s in Enum.GetValues<HostRenderSetting>())
        {
            string upper = Snake(s.ToString()).ToUpperInvariant();
            bool godotCase = Regex.IsMatch(godot, $@"(case|Effective\()\s*HostRenderSetting\.{s}\b");
            bool unrealCase = Regex.IsMatch(unreal, $@"(case|Setting\()\s*RG_HOST_RENDER_SETTING_{upper}\b");
            bool byHost = RenderSettingTable.AppliedByHost(s);
            bool godotWanted = RenderSettingTable.AppliesTo(s, HostEngine.Godot) && !byHost;
            bool unrealWanted = RenderSettingTable.AppliesTo(s, HostEngine.Unreal) && !byHost;
            if (godotWanted && !godotCase) noGodot.Add(s.ToString());
            if (!godotWanted && godotCase) extraGodot.Add(s.ToString());
            if (unrealWanted && !unrealCase) noUnreal.Add(s.ToString());
            if (!unrealWanted && unrealCase) extraUnreal.Add(s.ToString());
            if (!Regex.IsMatch(header, $@"#define\s+RG_HOST_RENDER_SETTING_{upper}\s+{(int)s}\b")) noHeader.Add(s.ToString());
        }
        foreach (HostRenderEffect e in Enum.GetValues<HostRenderEffect>())
        {
            string upper = Snake(e.ToString()).ToUpperInvariant();
            bool godotOnly = RenderSettingTable.GodotOnlyEffects.Contains(e);
            if (!Regex.IsMatch(godot, $@"HostRenderEffect\.{e}\b")) noGodot.Add("effet " + e);
            bool unrealUses = Regex.IsMatch(unreal, $@"RG_HOST_RENDER_EFFECT_{upper}\b");
            if (!godotOnly && !unrealUses) noUnreal.Add("effet " + e);
            if (godotOnly && unrealUses) extraUnreal.Add("effet " + e);
            if (!Regex.IsMatch(header, $@"#define\s+RG_HOST_RENDER_EFFECT_{upper}\s+{(int)e}\b")) noHeader.Add("effet " + e);
        }

        Require(noGodot.Count + extraGodot.Count + noUnreal.Count + extraUnreal.Count + noHeader.Count == 0,
            $"sans case Godot : [{string.Join(", ", noGodot)}] ; case Godot en trop : [{string.Join(", ", extraGodot)}] ; "
            + $"sans case Unreal : [{string.Join(", ", noUnreal)}] ; en trop Unreal : [{string.Join(", ", extraUnreal)}] ; "
            + $"absents de rg_frame_view.h : [{string.Join(", ", noHeader)}]");
    }

    /// <summary>Règle de <c>NativeHeaderWriter.Snake</c> : FrameView → frame_view ; HubWheels4 → hub_wheels4.</summary>
    private static string Snake(string name)
    {
        StringBuilder result = new();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c) && i > 0)
            {
                bool previousLowerOrDigit = char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1]);
                bool acronymEnd = char.IsUpper(name[i - 1]) && i + 1 < name.Length && char.IsLower(name[i + 1]);
                if (previousLowerOrDigit || acronymEnd) result.Append('_');
            }
            result.Append(char.ToLowerInvariant(c));
        }
        return result.ToString();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
