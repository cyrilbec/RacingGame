using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Session;

namespace RacingGame.Host;

// Groupe « ffb » : retour de force du profil actif. Gain, traitement et réglages par les écritures du ControlsService
// (sauvegarde différée de 0,25 s, vidée par Flush).
public sealed partial class OptionCatalog
{
    private static readonly IReadOnlyList<OptionChoice> FfbModeChoices =
        [new(nameof(FfbMode.Disabled), "Désactivé"), new(nameof(FfbMode.Simulated), "Simulé"), new(nameof(FfbMode.DirectInput), "DirectInput")];

    private static readonly IReadOnlyList<OptionChoice> SignChoices = [new("normal", "Normal"), new("inverse", "Inversé")];

    private static readonly IReadOnlyList<OptionChoice> FfbRateChoices =
        [.. ForceFeedbackRate.SupportedFrequenciesHz.ToArray().Select(hz => new OptionChoice(Invariant(hz), Invariant(hz) + " Hz"))];

    private (string Id, string DisplayName, bool UsesMixSettings)[] _processors = [];
    private IReadOnlyList<OptionChoice> _processorChoices = NoChoices;

    private ForceFeedbackSettings Ffb => Controls.ActiveProfile.Ffb.Settings;

    private bool UsesMix()
    {
        string id = Controls.ActiveProfile.Ffb.Processor;
        var entry = _processors.FirstOrDefault(p => p.Id == id);
        if (entry.Id is null) entry = _processors.FirstOrDefault(p => p.Id == ForceFeedbackProcessorCatalog.DefaultId);
        return entry.UsesMixSettings;
    }

    private bool WriteFfb(Func<ForceFeedbackSettings, ForceFeedbackSettings> edit)
    {
        ForceFeedbackSettings target = edit(Ffb);
        Controls.SetFeedbackSettings(_ => target);
        return Ffb == target;
    }

    private void AddFfb(string id, string label, OptionKind kind, double min, double max, double step, string unit,
        Func<ForceFeedbackSettings, double> read, Func<ForceFeedbackSettings, double, ForceFeedbackSettings> write, bool mix = false) =>
        Add(new(new(id, "ffb", label, kind, OptionApply.Immediate, min, max, step, unit),
            () => OptionValue.Of(Math.Round(read(Ffb), 6)), v => WriteFfb(s => write(s, v.Number)))
        { Visible = mix ? (Func<bool>)UsesMix : null });

    private void BuildFfb()
    {
        _processors = Controls.FeedbackProcessors.ToArray();
        _processorChoices = [.. _processors.Select(p => new OptionChoice(p.Id, p.DisplayName))];
        Add(new(new("ffb.mode", "ffb", "Mode", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Controls.ActiveProfile.Ffb.Mode.ToString()),
            v => ApplyProfile(p => p.Ffb = p.Ffb with { Mode = Enum.Parse<FfbMode>(v.Choice!) }))
        { Choices = () => FfbModeChoices });
        Add(new(new("ffb.gain", "ffb", "Gain général", OptionKind.Integer, OptionApply.Immediate, OptionBounds.FfbGainMin, OptionBounds.FfbGainMax, 1, "%"),
            () => OptionValue.Of(Controls.ActiveProfile.Ffb.Gain),
            v => { Controls.SetGain((int)v.Number); return Controls.ActiveProfile.Ffb.Gain == (int)v.Number; }));
        Add(new(new("ffb.processor", "ffb", "Traitement", OptionKind.Choice, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(Controls.ActiveProfile.Ffb.Processor),
            v => { Controls.SetFeedbackProcessor(v.Choice!); return Controls.ActiveProfile.Ffb.Processor == v.Choice; })
        { Choices = () => _processorChoices });
        AddFfb("ffb.outputLimit", "Limite de sortie", OptionKind.Integer, 0, 100, 1, "%",
            s => Math.Round(s.OutputLimit * 100.0), (s, v) => s with { OutputLimit = (float)(v / 100.0) });
        Add(new(new("ffb.lowForceTest", "ffb", "Test à faible force", OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
            () => OptionValue.Of(Controls.ActiveProfile.Ffb.LowForceTest),
            v => ApplyProfile(p => p.Ffb = p.Ffb with { LowForceTest = v.AsBool })));
        Add(new(new("ffb.sign", "ffb", "Sens", OptionKind.Choice, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(Ffb.Sign < 0 ? "inverse" : "normal"),
            v => WriteFfb(s => s with { Sign = v.Choice == "inverse" ? -1 : 1 }))
        { Choices = () => SignChoices });
        AddFfb("ffb.referenceTorque", "Couple de référence", OptionKind.Real, 0.01, 10_000, 0.01, "N·m",
            s => s.ReferenceTorqueNm, (s, v) => s with { ReferenceTorqueNm = (float)v });
        // Réglage du joueur par voiture : valeur stockée, sinon défaut du manifeste, sinon valeur du profil ; sans voiture liée, le profil.
        Add(new(new("ffb.nominalGain", "ffb", "Poids de la direction (cette voiture)", OptionKind.Real, OptionApply.Immediate, 0, 1, 0.01, ""),
            () => OptionValue.Of(Math.Round(Controls.Cockpit.SteeringWeight ?? Ffb.NominalGain, 6)),
            v =>
            {
                if (Controls.Cockpit.VehicleId.Length == 0) return WriteFfb(s => s with { NominalGain = (float)v.Number });
                Controls.Cockpit.SetSteeringWeight((float)v.Number);
                return true;
            }));
        AddFfb("ffb.lateral", "Efforts latéraux", OptionKind.Real, 0, 2, 0.05, "",
            s => s.LateralGain, (s, v) => s with { LateralGain = (float)v }, mix: true);
        AddFfb("ffb.vertical", "Charge et route", OptionKind.Real, 0, 3, 0.05, "",
            s => s.VerticalGain, (s, v) => s with { VerticalGain = (float)v }, mix: true);
        AddFfb("ffb.longitudinal", "Freinage et motricité", OptionKind.Real, 0, 3, 0.05, "",
            s => s.LongitudinalGain, (s, v) => s with { LongitudinalGain = (float)v }, mix: true);
        AddFfb("ffb.steeringSystem", "Mécanique de direction", OptionKind.Real, 0, 2, 0.05, "",
            s => s.SteeringSystemGain, (s, v) => s with { SteeringSystemGain = (float)v }, mix: true);
        AddFfb("ffb.detail", "Détails (bande haute)", OptionKind.Real, 0, 3, 0.05, "",
            s => s.DetailGain, (s, v) => s with { DetailGain = (float)v }, mix: true);
        AddFfb("ffb.filter", "Lissage", OptionKind.Real, 0, 100, 0.1, "Hz",
            s => s.FilterHertz, (s, v) => s with { FilterHertz = (float)v });
        AddFfb("ffb.detailCutoff", "Coupure des détails", OptionKind.Real, 1, 500, 0.5, "Hz",
            s => s.DetailCutoffHertz, (s, v) => s with { DetailCutoffHertz = (float)v });
        AddFfb("ffb.maxSampleAge", "Âge maximal d'un échantillon", OptionKind.Integer, 5, 100, 1, "ms",
            s => Math.Round(s.MaxSampleAgeSeconds * 1000.0), (s, v) => s with { MaxSampleAgeSeconds = (float)(v / 1000.0) });
        AddFfb("ffb.gainRamp", "Rampe de gain", OptionKind.Integer, 0, 5000, 1, "ms",
            s => Math.Round(s.GainRampSeconds * 1000.0), (s, v) => s with { GainRampSeconds = (float)(v / 1000.0) });
        Add(new(new("ffb.rate", "ffb", "Cadence du retour de force", OptionKind.Choice, OptionApply.NextLaunch, 0, 0, 0, "Hz"),
            () => OptionValue.Of(Invariant(_settings.Simulation.ForceFeedbackHz)),
            v => Controls.SetForceFeedbackRate(int.Parse(v.Choice!, System.Globalization.CultureInfo.InvariantCulture)))
        { Choices = () => FfbRateChoices });
    }
}
