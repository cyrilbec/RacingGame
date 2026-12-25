using RacingGame.Audio;
using RacingGame.Audio.Fmod;

namespace RacingGame.Host;

// Groupe « outputs » : sorties de ressenti (outputs.json), éteintes par défaut, prises en compte au prochain démarrage de la partie.
// Télémétrie sortante (mémoire partagée, UDP) et canal tactile (vibreurs d'assise) ; le volume des sons de conduite est celui d'audio.json.
public sealed partial class OptionCatalog
{
    private IReadOnlyList<OptionChoice>? _hapticDeviceChoices;

    /// <summary>Périphériques audio vus par FMOD, listés une seule fois (le premier choix, vide, laisse le canal sans périphérique).</summary>
    private IReadOnlyList<OptionChoice> HapticDeviceChoices() => _hapticDeviceChoices ??=
        [new OptionChoice("", "(aucun)"), .. FmodHapticOutput.ListDevices().Select(name => new OptionChoice(name, name))];

    private void AddOutput(string id, string label, OptionKind kind, double min, double max, double step, string unit,
        Func<OutputSettings, OptionValue> read, Func<OutputSettings, OptionValue, OutputSettings> write, Func<IReadOnlyList<OptionChoice>>? choices = null) =>
        Add(new(new(id, "outputs", label, kind, OptionApply.NextStart, min, max, step, unit),
            () => read(_settings.Outputs), v => _settings.SetOutputs(s => write(s, v)))
        { Choices = choices });

    private void BuildOutputs()
    {
        AddOutput("outputs.sharedMemory", "Télémétrie en mémoire partagée", OptionKind.Toggle, 0, 1, 1, "",
            s => OptionValue.Of(s.SharedMemory), (s, v) => s with { SharedMemory = v.AsBool });
        AddOutput("outputs.udp", "Télémétrie en UDP", OptionKind.Toggle, 0, 1, 1, "",
            s => OptionValue.Of(s.Udp), (s, v) => s with { Udp = v.AsBool });
        AddOutput("outputs.udpAddress", "Adresse UDP", OptionKind.Text, 0, 0, 0, "",
            s => OptionValue.Of(s.UdpAddress), (s, v) => s with { UdpAddress = v.Choice ?? OutputSettings.DefaultAddress });
        AddOutput("outputs.udpPort", "Port UDP", OptionKind.Integer, OutputSettings.MinPort, OutputSettings.MaxPort, 1, "",
            s => OptionValue.Of(s.UdpPort), (s, v) => s with { UdpPort = (int)v.Number });
        AddOutput("outputs.rateHz", "Cadence de la télémétrie", OptionKind.Integer, OutputSettings.MinRateHz, OutputSettings.MaxRateHz, 10, "Hz",
            s => OptionValue.Of(s.RateHz), (s, v) => s with { RateHz = (int)v.Number });
        AddOutput("outputs.haptic", "Canal tactile (vibreurs d'assise)", OptionKind.Toggle, 0, 1, 1, "",
            s => OptionValue.Of(s.Haptic), (s, v) => s with { Haptic = v.AsBool });
        AddOutput("outputs.hapticDevice", "Périphérique du canal tactile", OptionKind.Choice, 0, 0, 0, "",
            s => OptionValue.Of(s.HapticDevice), (s, v) => s with { HapticDevice = v.Choice ?? "" }, HapticDeviceChoices);
        AddOutput("outputs.hapticGain", "Gain du canal tactile", OptionKind.Integer, 0, OutputSettings.MaxHapticGainPercent, 5, "%",
            s => OptionValue.Of(s.HapticGainPercent), (s, v) => s with { HapticGainPercent = (int)v.Number });
        Add(new(new("outputs.drivingSoundVolume", "outputs", "Volume des sons de conduite (boîte, pneus, vent, vibreur)", OptionKind.Real,
                OptionApply.NextStart, AudioSettings.MinImpactVolumeDb, AudioSettings.MaxImpactVolumeDb, 1, "dB"),
            () => OptionValue.Of(_settings.Audio.DrivingSoundVolumeDb), v => _settings.SetDrivingSoundVolume((float)v.Number)));
        Add(new(new("outputs.engineSynth", "outputs", "Sons de la voiture synthétisés", OptionKind.Toggle,
                OptionApply.NextStart, 0, 1, 1, ""),
            () => OptionValue.Of(_settings.Audio.SynthEngine), v => _settings.SetSynthEngine(v.AsBool)));
        Add(new(new("outputs.listening", "outputs", "Écoute", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.Audio.Output.ToString().ToLowerInvariant()),
            v => _settings.SetSoundOutput(Enum.TryParse(v.Choice, true, out SoundOutput output) ? output : SoundOutput.Auto))
        { Choices = () => [new("auto", "Automatique"), new("headphones", "Casque"), new("speakers", "Haut-parleurs")] });
    }
}
