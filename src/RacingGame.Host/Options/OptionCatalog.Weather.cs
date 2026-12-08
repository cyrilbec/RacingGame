using RacingGame.Physics.Weather;

namespace RacingGame.Host;

// Groupe « weather » : préréglage, intensité, graine, accélération, eau initiale (magasin HostSettings.Weather).
public sealed partial class OptionCatalog
{
    private static readonly string[] PresetLabels = ["Sec", "Pluie constante", "Averse passagère", "Pluie qui s'installe", "Séchage", "Aléatoire"];
    private static readonly string[] WaterLabels = ["Selon la météo", "Sec", "Humide", "Mouillé", "Détrempé"];

    private static readonly IReadOnlyList<OptionChoice> PresetChoices =
        [.. Enum.GetValues<HostWeatherPreset>().Select(p => new OptionChoice(p.ToString(), PresetLabels[(int)p]))];

    private static readonly IReadOnlyList<OptionChoice> ScaleChoices =
        [.. HostSettings.WeatherScales.Select((s, i) => new OptionChoice(Invariant(i), string.Create(System.Globalization.CultureInfo.InvariantCulture, $"×{s:F0}")))];

    private static readonly string[] WindLabels = ["D'après la météo", "Calme", "Léger", "Fort", "Tempête"];

    private static readonly IReadOnlyList<OptionChoice> WindChoices =
        [.. Enum.GetValues<WindMode>().Select(m => new OptionChoice(m.ToString(), WindLabels[(int)m]))];

    private static readonly IReadOnlyList<OptionChoice> WaterChoices =
        [.. Enumerable.Range(0, HostSettings.InitialWaterCount).Select(i => new OptionChoice(Invariant(i), WaterLabels[i]))];

    private HostWeatherPreset Preset => (HostWeatherPreset)_settings.Weather.Preset;

    private bool WriteWeather(Func<WeatherSettingsView, WeatherSettingsView> change) => _settings.SetWeather(change(_settings.Weather));

    private void BuildWeather()
    {
        Add(new(new("weather.preset", "weather", "Météo", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Preset.ToString()),
            v => WriteWeather(w => w with { Preset = (int)Enum.Parse<HostWeatherPreset>(v.Choice!) }))
        { Choices = () => PresetChoices, InRequest = true });
        Add(new(new("weather.intensity", "weather", "Intensité", OptionKind.Integer, OptionApply.NextStart,
                OptionBounds.WeatherIntensityMin, OptionBounds.WeatherIntensityMax, 1, "%"),
            () => OptionValue.Of(_settings.Weather.Intensity), v => WriteWeather(w => w with { Intensity = (int)v.Number }))
        { Visible = () => Preset == HostWeatherPreset.Constant, InRequest = true });
        Add(new(new("weather.seed", "weather", "Graine", OptionKind.Integer, OptionApply.NextStart,
                OptionBounds.WeatherSeedMin, OptionBounds.WeatherSeedMax, 1, ""),
            () => OptionValue.Of(_settings.Weather.Seed), v => WriteWeather(w => w with { Seed = (int)v.Number }))
        { Visible = () => Preset == HostWeatherPreset.Random, InRequest = true });
        Add(new(new("weather.scale", "weather", "Accélération du temps", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Invariant(_settings.Weather.ScaleIndex)),
            v => WriteWeather(w => w with { ScaleIndex = int.Parse(v.Choice!, System.Globalization.CultureInfo.InvariantCulture) }))
        { Choices = () => ScaleChoices, InRequest = true });
        Add(new(new("weather.water", "weather", "Eau initiale", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Invariant(_settings.Weather.InitialIndex)),
            v => WriteWeather(w => w with { InitialIndex = int.Parse(v.Choice!, System.Globalization.CultureInfo.InvariantCulture) }))
        { Choices = () => WaterChoices, InRequest = true });
        Add(new(new("weather.wind", "weather", "Vent", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(((WindMode)_settings.Weather.Wind).ToString()),
            v => WriteWeather(w => w with { Wind = (int)Enum.Parse<WindMode>(v.Choice!) }))
        { Choices = () => WindChoices, InRequest = true });
        Add(new(new("weather.winddirection", "weather", "Direction du vent", OptionKind.Integer, OptionApply.NextStart, 0, 355, 5, "°"),
            () => OptionValue.Of(_settings.Weather.WindDirection), v => WriteWeather(w => w with { WindDirection = (int)v.Number }))
        { InRequest = true });
        Add(new(new("weather.windcar", "weather", "Vent sur la voiture", OptionKind.Toggle, OptionApply.NextStart, 0, 1, 1, ""),
            () => OptionValue.Of(_settings.Weather.WindCar), v => WriteWeather(w => w with { WindCar = v.AsBool }))
        { InRequest = true });
        Add(new(new("weather.temperature", "weather", "Température de l'air", OptionKind.Integer, OptionApply.NextStart,
                OptionBounds.WeatherTemperatureMin, OptionBounds.WeatherTemperatureMax, 1, "°C"),
            () => OptionValue.Of(_settings.Weather.Temperature), v => WriteWeather(w => w with { Temperature = (int)v.Number }))
        { InRequest = true });
        Add(new(new("weather.climate", "weather", "Proposer d'après le climat", OptionKind.Toggle, OptionApply.NextStart, 0, 1, 1, ""),
            () => OptionValue.Of(_settings.Weather.ClimateProposal),
            v =>
            {
                if (!WriteWeather(w => w with { ClimateProposal = v.AsBool })) return false;
                if (v.AsBool) ProposeFromClimate();
                return true;
            })
        { InRequest = true });
        Add(new(new("weather.propose", "weather", "Proposer d'après le climat", OptionKind.Command, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(false), _ => { ProposeFromClimate(force: true); return true; }));
    }
}
