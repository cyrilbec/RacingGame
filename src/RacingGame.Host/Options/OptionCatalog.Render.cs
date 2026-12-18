using System.Globalization;

namespace RacingGame.Host;

// Groupe « render » : qualité et mode d'affichage (HostSettings, render-settings.json).
public sealed partial class OptionCatalog
{
    private static readonly IReadOnlyList<OptionChoice> QualityChoices =
        [new(nameof(HostRenderQuality.Low), "Bas"), new(nameof(HostRenderQuality.Medium), "Moyen"),
         new(nameof(HostRenderQuality.High), "Haut"), new(nameof(HostRenderQuality.Ultra), "Ultra")];

    private static readonly IReadOnlyList<OptionChoice> DisplayChoices =
        [new(nameof(HostDisplayMode.Windowed), "Fenêtré"), new(nameof(HostDisplayMode.Fullscreen), "Plein écran")];

    private void BuildRender()
    {
        Add(new(new("render.quality", "render", "Qualité graphique", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.RenderQuality.ToString()),
            v => _settings.SetRenderQuality(Enum.Parse<HostRenderQuality>(v.Choice!)))
        { Choices = () => QualityChoices });
        Add(new(new("render.display", "render", "Affichage", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.DisplayMode.ToString()),
            v => _settings.SetDisplayMode(Enum.Parse<HostDisplayMode>(v.Choice!)))
        { Choices = () => DisplayChoices });
        foreach ((HostRenderEffect effect, string label) in EffectLabels)
        {
            HostRenderEffect fx = effect;
            Add(new(new("render.fx." + fx.ToString().ToLowerInvariant(), "render", label, OptionKind.Toggle, OptionApply.NextStart, 0, 1, 1, ""),
                () => OptionValue.Of(_settings.IsRenderEffectEnabled(fx)),
                v => _settings.SetRenderEffect(fx, v.AsBool))
                { Visible = () => _content.Engine == HostEngine.Godot || !RenderSettingTable.GodotOnlyEffects.Contains(fx) });
        }
        // Le niveau du décor ouvre la catégorie « Décor et particules » : les réglages fins qui suivent priment sur lui.
        foreach (HostRenderSetting setting in Enum.GetValues<HostRenderSetting>().OrderBy(s => s == HostRenderSetting.SceneryLevel ? 0 : 1))
        {
            HostRenderSetting s = setting;
            // « Auto » nomme la qualité qu'il suit et la valeur qu'elle donne ; une liste par qualité et moteur, gardée (le
            // lecteur compare les références).
            IReadOnlyList<OptionChoice> values = [.. RenderSettingTable.Choices(s)];
            Dictionary<(HostRenderQuality, HostEngine), IReadOnlyList<OptionChoice>> byQuality = [];
            IReadOnlyList<OptionChoice> Choices()
            {
                HostRenderQuality quality = _settings.RenderQuality;
                HostEngine engine = _content.Engine;
                if (!byQuality.TryGetValue((quality, engine), out IReadOnlyList<OptionChoice>? list))
                {
                    string name = QualityChoices.First(c => c.Id == quality.ToString()).Label;
                    string auto = RenderSettingTable.PresetLabel(s, quality, engine) is { } value ? $"Auto ({name}) : {value}" : $"Auto (qualité {name})";
                    byQuality[(quality, engine)] = list = [new(AutoChoice, auto), .. values];
                }
                return list;
            }
            Add(new(new(RenderSettingTable.OptionId(s), RenderSettingTable.Group(s), RenderSettingTable.Label(s), OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
                () => OptionValue.Of(_settings.RenderSetting(s) is var value && value != HostRenderSettingValues.Auto ? Invariant(value) : AutoChoice),
                v => v.Choice == AutoChoice ? _settings.SetRenderSetting(s, HostRenderSettingValues.Auto)
                    : _settings.SetRenderSetting(s, int.Parse(v.Choice!, CultureInfo.InvariantCulture)))
            {
                Choices = Choices, Visible = () => RenderSettingTable.AppliesTo(s, _content.Engine),
                // Sans effet : grisée tant qu'elle est en Auto ; déjà forcée, elle reste modifiable pour revenir en Auto.
                Enabled = () => _settings.RenderSetting(s) != HostRenderSettingValues.Auto || NoEffectReason(s).Length == 0,
                UnitText = () => NoEffectReason(s),
            });
        }
    }

    private const string AutoChoice = "auto";

    private static readonly (HostRenderEffect, string)[] EffectLabels =
    [
        (HostRenderEffect.AlphaHash, "Alpha haché"), (HostRenderEffect.AutoExposure, "Exposition automatique"),
        (HostRenderEffect.VolumetricClouds, "Nuages volumétriques"), (HostRenderEffect.CloudShadows, "Ombres de nuages"),
        (HostRenderEffect.Sdfgi, "Éclairage global"), (HostRenderEffect.VolumetricFog, "Brouillard volumétrique"),
        (HostRenderEffect.MotionBlur, "Flou de mouvement"), (HostRenderEffect.HeatHaze, "Mirage de chaleur"),
        (HostRenderEffect.Scatter, "Billes et débris"), (HostRenderEffect.RoadProbes, "Sondes de reflet"),
        (HostRenderEffect.SurfaceFamilies, "Familles de surfaces"), (HostRenderEffect.FarShadows, "Ombres lointaines"),
        (HostRenderEffect.ColorGrade, "Étalonnage"), (HostRenderEffect.FilmFinish, "Finition pellicule"),
        (HostRenderEffect.Ssao, "Occlusion ambiante"), (HostRenderEffect.Ssil, "Lumière indirecte écran"),
        (HostRenderEffect.Ssr, "Reflets écran"), (HostRenderEffect.WindTrees, "Vent : arbres"),
        (HostRenderEffect.WindBranches, "Vent : branches et feuilles"), (HostRenderEffect.WindGrass, "Vent : herbe"),
        (HostRenderEffect.WindImpostors, "Vent : arbres lointains"), (HostRenderEffect.WindWake, "Souffle des voitures"),
        (HostRenderEffect.Seasons, "Végétation saisonnière"),
    ];
}
