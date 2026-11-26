using Godot;
using RacingGame.Controls;

namespace RacingGame.Client.ControlsUi;

internal sealed partial class ControlsScreen
{
    private enum CapturePhase { Baseline, Listen, Choose, Measure, Behavior }

    private sealed class CaptureInteraction(InputKind kind)
    {
        public CapturePhase Phase { get; set; }
        public InputCapture Capture { get; } = new(kind);
        public InputCapture? DigitalIdentification { get; init; }
        public bool Listening => Phase is CapturePhase.Baseline or CapturePhase.Listen;
        public bool IdentifiesDevice => DeviceToReplace is not null;
        public InputKind Kind { get; } = kind;
        public BindingSlot Slot { get; init; }
        public DeviceIdentity? DeviceToReplace { get; init; }
        public HashSet<DeviceIdentity>? EligibleDevices { get; init; }
        public Control? PriorFocus { get; init; }
        public HashSet<DeviceIdentity>? AvailableAtStart { get; set; }
        public Dictionary<(DeviceIdentity, InputKind, int), CaptureCandidate> Candidates { get; } = [];
        public List<(CaptureCandidate Candidate, Label Value, ProgressBar Meter)> CandidateRows { get; } = [];
        public double Elapsed { get; set; }
        public double? FirstMovement { get; set; }
        public ControlDevice? Device { get; set; }
        public InputElement? Element { get; set; }
        public AxisCalibration? ExistingCalibration { get; init; }
        public List<float> Measurements { get; } = [];
        public Queue<float> RawValues { get; } = new();
        public Label? RawLabel { get; set; }
        public ProgressBar? RawMeter { get; set; }
        public Button? ConfirmMeasurement { get; set; }
    }

    private CaptureInteraction? _capture;
    private Control? _captureOverlay;
    private VBoxContainer _captureBody = null!;

    private void BeginBinding(BindingSlot slot)
    {
        if (_capture is not null) return;
        CaptureInteraction capture = new(slot == BindingSlot.Axis ? InputKind.Axis : InputKind.Button)
        {
            Slot = slot,
            PriorFocus = GetViewport().GuiGetFocusOwner()
        };
        OpenCapture(capture);
        ShowBaseline(capture);
    }

    private void Recalibrate(AxisBinding axis)
    {
        if (_capture is not null) return;
        ControlDevice? device = DeviceMatcher.Resolve(axis.Device, _host.Devices).Device;
        InputElement? element = device?.Inputs.FirstOrDefault(input => input.Kind == InputKind.Axis && input.Code == axis.Code);
        if (device is not { IsAvailable: true } || element is null)
        {
            SetStatus("Axe indisponible. Rebranchez le périphérique ou associez son remplaçant.");
            return;
        }
        CaptureInteraction capture = new(InputKind.Axis)
        {
            Slot = BindingSlot.Axis,
            Device = device,
            Element = element,
            ExistingCalibration = axis.Calibration,
            PriorFocus = GetViewport().GuiGetFocusOwner()
        };
        OpenCapture(capture);
        ShowMeasurement(capture);
    }

    private void BeginIdentification(DeviceIdentity previous, IEnumerable<ControlDevice> devices)
    {
        if (_capture is not null) return;
        CaptureInteraction capture = new(InputKind.Axis)
        {
            DeviceToReplace = previous,
            EligibleDevices = devices.Select(device => device.Identity).ToHashSet(),
            DigitalIdentification = new InputCapture(InputKind.Button),
            PriorFocus = GetViewport().GuiGetFocusOwner()
        };
        OpenCapture(capture);
        ShowBaseline(capture);
    }

    private void OpenCapture(CaptureInteraction capture)
    {
        _host.StopFeedbackTest();
        _capture = capture;
        _captureOverlay = new Control { Name = "CaptureOverlay" };
        _root.AddChild(_captureOverlay);
        _captureOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        ColorRect scrim = new() { Color = new(0.013f, 0.021f, 0.025f, 0.92f) };
        _captureOverlay.AddChild(scrim);
        scrim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        CenterContainer center = new();
        _captureOverlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        PanelContainer panel = new()
        {
            CustomMinimumSize = new(520, 0)
        };
        panel.AddThemeStyleboxOverride("panel", Box(Surface, 20));
        center.AddChild(panel);
        _captureBody = Column(panel, 12);
    }

    private void ShowBaseline(CaptureInteraction capture)
    {
        capture.Phase = CapturePhase.Baseline;
        capture.Elapsed = 0;
        capture.AvailableAtStart = CaptureSamples(capture).Where(sample => sample.Device.IsAvailable)
            .Select(sample => sample.Device.Identity).ToHashSet();
        Clear(_captureBody);
        Text(_captureBody, capture.IdentifiesDevice ? "Identifier le périphérique" : ControlCatalog.Get(_selectedAction).Label, 22);
        Text(_captureBody, "Relâchez les commandes. Mesure du repos…", 15, Muted);
        ActionButton(_captureBody, "Annuler · Échap", FinishCapture).GrabFocus();
    }

    private void ShowListening(CaptureInteraction capture)
    {
        capture.Phase = CapturePhase.Listen;
        Clear(_captureBody);
        Text(_captureBody, capture.IdentifiesDevice ? "Identifier le périphérique" : ControlCatalog.Get(_selectedAction).Label, 22);
        string instruction = capture.IdentifiesDevice
            ? "Bougez un axe ou appuyez sur un bouton du périphérique à utiliser."
            : capture.Kind == InputKind.Axis
                ? "Bougez uniquement l’axe voulu."
                : CanBeHeld(_selectedAction) && _draft.Transmission == TransmissionMode.HPattern
                    ? "Placez le levier dans le cran indiqué ou appuyez sur la touche voulue."
                    : "Appuyez sur une touche ou sur le bouton voulu.";
        Text(_captureBody, instruction, 15, Muted, wrap: true);
        ActionButton(_captureBody, "Annuler · Échap", FinishCapture).GrabFocus();
    }

    private void ProcessCapture(double delta)
    {
        CaptureInteraction capture = _capture!;
        if (!_host.IsFocused)
        {
            OnFocusLost();
            return;
        }
        IReadOnlyList<DeviceSample> samples = CaptureSamples(capture);
        if ((capture.Device is { } selected && !samples.Any(sample => sample.Device.IsAvailable &&
                sample.Device.Identity == selected.Identity))
            || (capture.Phase is CapturePhase.Baseline or CapturePhase.Listen or CapturePhase.Choose &&
                capture.AvailableAtStart is { } starting && starting.Any(identity =>
                !samples.Any(sample => sample.Device.IsAvailable && sample.Device.Identity == identity))))
        {
            FinishCapture();
            SetStatus("Périphérique déconnecté. Recommencez la capture après la reconnexion.");
            return;
        }

        capture.Elapsed += delta;
        switch (capture.Phase)
        {
            case CapturePhase.Baseline:
                capture.Capture.ObserveBaseline(samples);
                capture.DigitalIdentification?.ObserveBaseline(samples);
                if (capture.Elapsed < 0.55 || !capture.Capture.HasBaseline) return;
                capture.Capture.BeginCapture();
                capture.DigitalIdentification?.BeginCapture();
                ShowListening(capture);
                break;
            case CapturePhase.Listen:
                ObserveCandidates(capture, capture.Capture.Observe(samples));
                if (capture.DigitalIdentification is { } digital)
                    ObserveCandidates(capture, digital.Observe(samples));
                if (capture.FirstMovement is { } onset && capture.Elapsed - onset >= 0.32)
                    ShowCandidates(capture);
                break;
            case CapturePhase.Choose:
                foreach (var row in capture.CandidateRows)
                {
                    if (!TryRead(samples, row.Candidate.Device, row.Candidate.Element, out float raw)) continue;
                    ShowRaw(row.Value, row.Meter, row.Candidate.Element, raw);
                }
                break;
            case CapturePhase.Measure:
                if (!TryRead(samples, capture.Device!, capture.Element!, out float value)) return;
                capture.RawValues.Enqueue(value);
                if (capture.RawValues.Count > 9) capture.RawValues.Dequeue();
                ShowRaw(capture.RawLabel!, capture.RawMeter!, capture.Element!, value);
                capture.ConfirmMeasurement!.Disabled = capture.RawValues.Count < 3;
                break;
        }
    }

    private IReadOnlyList<DeviceSample> CaptureSamples(CaptureInteraction capture)
    {
        IReadOnlyList<DeviceSample> samples = _host.Samples;
        return capture.EligibleDevices is { } eligible
            ? samples.Where(sample => eligible.Contains(sample.Device.Identity)).ToArray()
            : samples;
    }

    private static bool TryRead(IReadOnlyList<DeviceSample> samples, ControlDevice device, InputElement element, out float raw)
    {
        foreach (DeviceSample sample in samples)
            if (sample.Device.Identity == device.Identity && sample.TryRead(element.Kind, element.Code, out raw))
                return true;
        raw = 0;
        return false;
    }

    private static void ShowRaw(Label label, ProgressBar meter, InputElement element, float value)
    {
        float normal = element.Maximum > element.Minimum
            ? Math.Clamp((value - element.Minimum) / (element.Maximum - element.Minimum), 0f, 1f) : 0f;
        meter.Value = normal;
        label.Text = element.Kind == InputKind.Axis ? $"{normal * 100:0} % · brut {value:0.##}" : value > 0 ? "Appuyé" : "Relâché";
    }

    private static void ObserveCandidates(CaptureInteraction capture, IReadOnlyList<CaptureCandidate> candidates)
    {
        foreach (CaptureCandidate candidate in candidates)
        {
            if (candidate.Element.Kind == InputKind.Key && candidate.Element.Code == (int)Key.Escape) continue;
            var key = (candidate.Device.Identity, candidate.Element.Kind, candidate.Element.Code);
            if (capture.Candidates.TryGetValue(key, out CaptureCandidate? previous) && previous.Activity >= candidate.Activity)
                continue;
            capture.Candidates[key] = candidate;
            capture.FirstMovement ??= capture.Elapsed;
        }
    }

    private void ShowCandidates(CaptureInteraction capture)
    {
        capture.Phase = CapturePhase.Choose;
        Clear(_captureBody);
        CaptureCandidate[] candidates = capture.Candidates.Values.OrderByDescending(candidate => candidate.Activity).ToArray();
        if (capture.IdentifiesDevice)
            candidates = candidates.DistinctBy(candidate => candidate.Device.Identity).ToArray();

        if (candidates.Length == 1 && !capture.IdentifiesDevice)
        {
            ChooseCandidate(capture, candidates[0]);
            return;
        }
        Text(_captureBody, capture.IdentifiesDevice ? "Confirmez le périphérique" : "Plusieurs entrées ont réagi", 22);
        Text(_captureBody, "Bougez les commandes pour comparer leurs jauges, puis choisissez l’entrée.", 15, Muted, wrap: true);
        ScrollContainer scroll = new()
        {
            CustomMinimumSize = new(0, Math.Min(candidates.Length * 54, 260)),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true
        };
        _captureBody.AddChild(scroll);
        VBoxContainer entries = Column(scroll);
        entries.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foreach (CaptureCandidate candidate in candidates)
        {
            HBoxContainer row = Row(entries);
            VBoxContainer readout = Column(row, 3);
            readout.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            Text(readout, $"{DeviceLabel(candidate.Device)} · {candidate.Element.Name}", 14, wrap: true);
            HBoxContainer live = Row(readout);
            Label label = Text(live, "", 13, Muted);
            label.CustomMinimumSize = new(115, 0);
            ProgressBar meter = Meter(live);
            ShowRaw(label, meter, candidate.Element, candidate.RawValue);
            capture.CandidateRows.Add((candidate, label, meter));
            Button choose = ActionButton(row, "Choisir", () => ChooseCandidate(capture, candidate));
            if (capture.CandidateRows.Count == 1) choose.GrabFocus();
        }
        ActionButton(_captureBody, "Annuler · Échap", FinishCapture);
    }

    private void ChooseCandidate(CaptureInteraction capture, CaptureCandidate candidate)
    {
        if (capture.IdentifiesDevice)
        {
            TransferDevice(capture.DeviceToReplace!, candidate.Device.Identity);
            FinishCapture();
            return;
        }
        capture.Device = candidate.Device;
        capture.Element = candidate.Element;
        if (capture.Kind == InputKind.Axis)
        {
            ShowMeasurement(capture);
            return;
        }
        if (!IsKeyboard(candidate.Device.Identity) && CanBeHeld(_selectedAction)
            && _draft.Transmission == TransmissionMode.HPattern)
        {
            capture.Phase = CapturePhase.Behavior;
            Clear(_captureBody);
            Text(_captureBody, "Type de commande", 22);
            Text(_captureBody, "Un cran maintenu reste appuyé jusqu’à la sortie du rapport.", 15, Muted, wrap: true);
            HBoxContainer choices = Row(_captureBody);
            ActionButton(choices, "Cran maintenu", () => SaveDigital(capture, DigitalBehavior.Held));
            ActionButton(choices, "Bouton momentané", () => SaveDigital(capture, DigitalBehavior.Momentary));
            ActionButton(choices, "Annuler · Échap", FinishCapture).GrabFocus();
            return;
        }
        SaveDigital(capture, DigitalBehavior.Momentary);
    }

    private void SaveDigital(CaptureInteraction capture, DigitalBehavior behavior)
    {
        DigitalBinding binding = new(capture.Device!.Identity, capture.Element!.Code, behavior);
        FinishCapture();
        SetDigitalBinding(capture.Slot, binding);
        AdvanceAfterBinding();
    }

    private void ShowMeasurement(CaptureInteraction capture)
    {
        Clear(_captureBody);
        capture.Phase = CapturePhase.Measure;
        capture.RawValues.Clear();
        bool steering = _selectedAction.Kind == ControlActionKind.Steering;
        int step = capture.Measurements.Count;
        string position = steering
            ? step switch { 0 => "Butée gauche", 1 => "Centre", _ => "Butée droite" }
            : step == 0 ? "Repos" : "Maximum choisi";
        Text(_captureBody, $"{ControlCatalog.Get(_selectedAction).Label} · {position}", 22);
        string instruction = steering
            ? step switch
            {
                0 => "Braquez à fond à gauche dans la plage active.",
                1 => "Placez le volant au centre.",
                _ => "Braquez à fond à droite dans la plage active."
            }
            : step == 0 ? "Relâchez complètement la commande."
                : "Maintenez la course ou l’effort qui doit correspondre à 100 % en jeu.";
        Text(_captureBody, instruction, 15, Muted, wrap: true);
        HBoxContainer readout = Row(_captureBody);
        capture.RawLabel = Text(readout, "En attente de la mesure", 15, Accent);
        capture.RawMeter = Meter(readout);
        HBoxContainer buttons = Row(_captureBody);
        if (step != 0)
            ActionButton(buttons, "Étape précédente", () =>
            {
                capture.Measurements.RemoveAt(step - 1);
                ShowMeasurement(capture);
            });
        Button cancel = ActionButton(buttons, "Annuler · Échap", FinishCapture);
        capture.ConfirmMeasurement = ActionButton(buttons, "Mesurer", () => Measure(capture, steering), primary: true);
        capture.ConfirmMeasurement.Disabled = true;
        cancel.GrabFocus();
    }

    private void Measure(CaptureInteraction capture, bool steering)
    {
        if (capture.RawValues.Count < 3) return;
        float[] samples = capture.RawValues.Order().ToArray();
        capture.Measurements.Add(samples[samples.Length / 2]);
        List<float> points = capture.Measurements;
        if (points.Count < (steering ? 3 : 2))
        {
            ShowMeasurement(capture);
            return;
        }
        AxisCalibration? existing = capture.ExistingCalibration;
        AxisCalibration calibration = steering
            ? AxisCalibration.Steering(points[0], points[1], points[2],
                existing?.StartDeadzone ?? 0f, existing?.EndDeadzone ?? 0f, existing?.Inverted ?? false)
            : AxisCalibration.Pedal(points[0], points[1],
                existing?.StartDeadzone ?? 0.02f, existing?.EndDeadzone ?? 0f);
        if (calibration.Validate(capture.Element) is { } error)
        {
            points.RemoveAt(points.Count - 1);
            ShowMeasurement(capture);
            Text(_captureBody, error, 14, Warning, wrap: true);
            return;
        }
        AxisBinding axis = new(capture.Device!.Identity, capture.Element!.Code, calibration);
        FinishCapture();
        SetBinding(_draft.GetBindings(_selectedAction) with { Axis = axis });
        AdvanceAfterBinding();
    }

    private void AdvanceAfterBinding()
    {
        if (_wizard.Count != 0 && _wizard.Peek() == _selectedAction) NextWizardStep();
    }

    private void FinishCapture()
    {
        Control? focus = _capture?.PriorFocus;
        _capture = null;
        if (_captureOverlay is { } overlay)
        {
            overlay.QueueFree();
            _root.RemoveChild(overlay);
        }
        _captureOverlay = null;
        if (GodotObject.IsInstanceValid(focus) && focus!.IsVisibleInTree()) focus.GrabFocus();
    }

    private void MoveCaptureFocus(bool backwards)
    {
        Button[] buttons = DescendantButtons(_captureBody).Where(button => !button.Disabled).ToArray();
        if (buttons.Length == 0) return;
        Control? focus = GetViewport().GuiGetFocusOwner();
        int current = Array.FindIndex(buttons, button => button == focus);
        int next = current < 0 ? 0 : (current + (backwards ? -1 : 1) + buttons.Length) % buttons.Length;
        buttons[next].GrabFocus();
    }

    private static IEnumerable<Button> DescendantButtons(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            if (child is Button button) yield return button;
            foreach (Button descendant in DescendantButtons(child)) yield return descendant;
        }
    }
}
