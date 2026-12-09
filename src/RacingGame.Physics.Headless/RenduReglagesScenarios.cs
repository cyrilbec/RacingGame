using System.Text;
using System.Text.RegularExpressions;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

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
                || catalog.GetState(distance).Choices[0].Label != "Auto (Ultra) : 4000 m"
                || catalog.GetState(size).Choices[0].Label != "Auto (Ultra) : Adaptée à la glace")
                errors.Add("Unreal : Auto doit adapter la taille à la glace, à 100 % et à 4000 m");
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

    // ---- deux clients ----

    public static void VerifyBothClients()
    {
        string repo = FrontiereMateriauxScenarios.RepoRoot();
        string godot = string.Join('\n', Directory.GetFiles(GameHostScenarios.FindClientSources(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Replace('\\', '/').Contains("/obj/") && !f.Replace('\\', '/').Contains("/bin/"))
            .SelectMany(f => FrontiereMateriauxScenarios.CodeLines(f, "//")));
        string unrealSource = Path.Combine(repo, "src", "clients", "RacingGame.Client.Unreal", "Source");
        string unreal = Directory.Exists(unrealSource)
            ? string.Join('\n', Directory.GetFiles(unrealSource, "*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".cpp", StringComparison.Ordinal) || f.EndsWith(".h", StringComparison.Ordinal))
                .SelectMany(f => FrontiereMateriauxScenarios.CodeLines(f, "//")))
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
