using Godot;
using RacingGame.Controls;
using RacingGame.ForceFeedback;

namespace RacingGame.Client.ControlsUi;

internal sealed partial class ControlsScreen
{
    private OptionButton _ffbMode = null!;
    private OptionButton _ffbDevice = null!;
    private OptionButton _ffbActuator = null!;
    private HSlider _ffbGain = null!;
    private Label _ffbGainValue = null!;
    private SpinBox _ffbLimit = null!;
    private Label _ffbStatus = null!;
    private Label _ffbEffectiveLimit = null!;
    private Button _ffbTest = null!;
    private Button _ffbStop = null!;
    private Button _wizardFeedbackContinue = null!;
    private VBoxContainer _ffbAdvanced = null!;
    private ControlDevice[] _feedbackDevices = [];
    private FfbActuator[] _feedbackActuators = [];

    private void BuildFeedback(VBoxContainer tab)
    {
        VBoxContainer body = ScrollingColumn(tab, 10);
        HBoxContainer mode = Row(body);
        Text(mode, "Mode FFB");
        _ffbMode = Choices(mode, "Désactivé", "Simulé", "DirectInput");
        _ffbMode.Name = "FfbMode";
        _ffbMode.ItemSelected += index =>
        {
            EditFeedback(value => value with { Mode = (FfbMode)index });
            RefreshFeedbackDevices();
        };
        _ffbStatus = Text(body, "", 15, Accent, wrap: true);
        _ffbStatus.Name = "FeedbackStatus";

        HBoxContainer output = Row(body);
        Text(output, "Périphérique de sortie");
        _ffbDevice = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Name = "FfbDevice" };
        output.AddChild(_ffbDevice);
        _ffbDevice.ItemSelected += SelectFeedbackDevice;
        Text(output, "Actionneur");
        _ffbActuator = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Name = "FfbActuator" };
        output.AddChild(_ffbActuator);
        _ffbActuator.ItemSelected += index =>
        {
            if (index < 0 || index >= _feedbackActuators.Length) return;
            EditFeedback(value => value with { ActuatorCode = _feedbackActuators[index].Code });
        };

        HBoxContainer gain = Row(body);
        Text(gain, "Gain global");
        _ffbGain = new HSlider
        {
            Name = "ControlsGlobalGain", MinValue = 0, MaxValue = 100, Step = 1,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            CustomMinimumSize = new(125, 18)
        };
        gain.AddChild(_ffbGain);
        _ffbGainValue = Text(gain, "", 15, Accent);
        _ffbGainValue.CustomMinimumSize = new(55, 0);
        _ffbGain.ValueChanged += amount => EditFeedback(value => value with { Gain = (int)amount });
        Text(gain, "Plafond (%)");
        _ffbLimit = Number(gain, 25, 0, 100, 1, amount => EditSettings(value => value with { OutputLimit = (float)amount / 100 }));
        _ffbEffectiveLimit = Text(body, "", 14, Muted, wrap: true);

        HBoxContainer test = Row(body);
        _ffbTest = ActionButton(test, "Lancer un essai bref", StartFeedbackTest);
        _ffbTest.Name = "StartFeedbackTest";
        _ffbStop = ActionButton(test, "Arrêter", _host.StopFeedbackTest);
        _ffbStop.Name = "StopFeedbackTest";
        _wizardFeedbackContinue = ActionButton(test, "Terminer par l’aperçu", () => _tabs.CurrentTab = PreviewTab, primary: true);
        _wizardFeedbackContinue.Hide();
        Text(body, "Tenez le volant avant l’essai. La plage de rotation et les paramètres internes d’une base MOZA se règlent dans MOZA Pit House.",
            14, Muted, wrap: true);
        CheckButton advanced = new() { Text = "Réglages avancés" };
        body.AddChild(advanced);
        _ffbAdvanced = Column(body, 9);
        _ffbAdvanced.Hide();
        advanced.Toggled += visible => _ffbAdvanced.Visible = visible;
    }

    private void RefreshFeedbackFields()
    {
        ProfileFfb ffb = _draft.Ffb;
        _ffbMode.Select((int)ffb.Mode);
        _ffbGain.SetValueNoSignal(ffb.Gain);
        _ffbLimit.SetValueNoSignal(ffb.Settings.OutputLimit * 100);
        RefreshFeedbackDevices();

        Clear(_ffbAdvanced);
        CheckButton lowForce = new() { Text = "Limiter la conduite DirectInput à 5 % (low_force_test)", ButtonPressed = ffb.LowForceTest };
        lowForce.Toggled += on => EditFeedback(value => value with { LowForceTest = on });
        _ffbAdvanced.AddChild(lowForce);
        HBoxContainer sign = AdvancedRow("Sens de la force");
        OptionButton signOptions = Choices(sign, "Normal (+1)", "Inversé (−1)");
        signOptions.Select(ffb.Settings.Sign == 1 ? 0 : 1);
        signOptions.ItemSelected += index => EditSettings(value => value with { Sign = index == 0 ? 1 : -1 });
        Number(AdvancedRow("Couple maximal de la base (N·m) — 12 pour une R12 V2"), ffb.Settings.ReferenceTorqueNm,
            0.01, 10000, 0.01, amount => EditSettings(value => value with { ReferenceTorqueNm = (float)amount }));
        Number(AdvancedRow("Lissage de la sortie (Hz, 0 = aucun)"), ffb.Settings.FilterHertz,
            0, 100, 0.1, amount => EditSettings(value => value with { FilterHertz = (float)amount }));
        Number(AdvancedRow("Coupure des détails (Hz, bande haute du couple physique)"), ffb.Settings.DetailCutoffHertz,
            1, 500, 0.5, amount => EditSettings(value => value with { DetailCutoffHertz = (float)amount }));
        Number(AdvancedRow("Poids de la direction (gain linéaire)"), ffb.Settings.NominalGain,
            0, 100, 0.01, amount => EditSettings(value => value with { NominalGain = (float)amount }));
        Number(AdvancedRow("Âge maximal de l’échantillon (ms)"), ffb.Settings.MaxSampleAgeSeconds * 1000,
            5, 100, 1, amount => EditSettings(value => value with { MaxSampleAgeSeconds = (float)amount / 1000 }));
        Number(AdvancedRow("Rampe de gain (ms)"), ffb.Settings.GainRampSeconds * 1000,
            0, 5000, 1, amount => EditSettings(value => value with { GainRampSeconds = (float)amount / 1000 }));
        RefreshFeedbackStatus();
    }

    private HBoxContainer AdvancedRow(string title)
    {
        HBoxContainer row = Row(_ffbAdvanced);
        Label label = Text(row, title);
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return row;
    }

    private void RefreshFeedbackDevices()
    {
        ProfileFfb ffb = _draft.Ffb;
        _feedbackDevices = _host.Devices.Where(device => device.Actuators.Count > 0)
            .OrderByDescending(device => device.Identity.Name.Contains("R12", StringComparison.OrdinalIgnoreCase))
            .ThenBy(device => device.Identity.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        ControlDevice? matched = ffb.Device is { } identity ? DeviceMatcher.Resolve(identity, _feedbackDevices).Device : null;
        string placeholder = ffb.Device is { } saved && matched is null ? $"{saved.Name} · indisponible"
            : ffb.Mode == FfbMode.DirectInput && _feedbackDevices.Length == 0 ? "Aucune sortie FFB compatible détectée"
            : "Choisir une sortie";
        _ffbDevice.Clear();
        _ffbDevice.AddItem(placeholder);
        foreach (ControlDevice device in _feedbackDevices)
        {
            string label = DeviceLabel(device);
            if (device.Identity.Name.Contains("R12", StringComparison.OrdinalIgnoreCase))
                label += " · suggéré";
            _ffbDevice.AddItem(label);
        }
        _ffbDevice.Select(Array.IndexOf(_feedbackDevices, matched) + 1);
        _ffbDevice.Disabled = ffb.Mode != FfbMode.DirectInput || _feedbackDevices.Length == 0;

        _ffbActuator.Clear();
        _feedbackActuators = matched?.Actuators.ToArray() ?? [];
        foreach (FfbActuator actuator in _feedbackActuators) _ffbActuator.AddItem(actuator.Name);
        int index = Array.FindIndex(_feedbackActuators, actuator => actuator.Code == ffb.ActuatorCode);
        if (_ffbActuator.ItemCount == 0)
        {
            _ffbActuator.AddItem("Indisponible");
            _ffbActuator.Select(0);
        }
        else _ffbActuator.Select(index);
        _ffbActuator.Disabled = ffb.Mode != FfbMode.DirectInput || _feedbackActuators.Length == 0;
    }

    private void SelectFeedbackDevice(long index)
    {
        if (index < 0 || index > _feedbackDevices.Length) return;
        ControlDevice? device = index == 0 ? null : _feedbackDevices[index - 1];
        EditFeedback(value => value with
        {
            Device = device?.Identity,
            ActuatorCode = device?.Actuators.Count == 1 ? device.Actuators[0].Code : null
        });
        RefreshFeedbackDevices();
    }

    private void EditSettings(Func<ForceFeedbackSettings, ForceFeedbackSettings> edit) =>
        EditFeedback(value => value with { Settings = edit(value.Settings) });

    private void EditFeedback(Func<ProfileFfb, ProfileFfb> edit)
    {
        if (_updating) return;
        _host.StopFeedbackTest();
        _draft.Ffb = edit(_draft.Ffb);
        RefreshFeedbackStatus();
        ShowValidation();
    }

    private void RefreshFeedbackStatus()
    {
        ProfileFfb ffb = _draft.Ffb;
        _ffbGainValue.Text = $"{ffb.Gain} %";
        _ffbEffectiveLimit.Text = $"Plafond effectif {ffb.EffectiveSettings.OutputLimit:P0} en conduite  ·  "
            + $"essai limité à {Math.Min(ffb.Settings.OutputLimit, ProfileFfb.LowForceLimit):P0}";
        _ffbStatus.Text = _host.GetFeedbackStatus(_draft);
        _ffbTest.Disabled = _host.IsFeedbackTestRunning || ffb.Mode == FfbMode.Disabled;
        _ffbStop.Disabled = !_host.IsFeedbackTestRunning;
    }

    private void StartFeedbackTest()
    {
        string? error = _host.StartFeedbackTest(_draft);
        SetStatus(error);
        RefreshFeedbackStatus();
    }
}
