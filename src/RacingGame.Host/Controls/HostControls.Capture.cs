using RacingGame.Controls;

namespace RacingGame.Host;

// Capture, calibration, assistant (ControlsScreen.Capture.cs et Bindings.cs ~239-265). La machine d'états est CaptureSession.
public sealed partial class HostControls
{
    private static readonly HostCaptureState IdleCapture = new(HostCapturePhase.Idle, null, "", [], 0, 0, null);

    private CaptureSession? _session;
    private HostCaptureState _captureState = IdleCapture;
    private readonly Queue<ControlAction> _wizard = new();
    private bool _wizardActive;
    private ActionBindings? _pendingBindings;
    private ControlAction _pendingOther;
    private InputKind _pendingKind;
    private DeviceIdentity? _pendingDevice;
    private int _pendingCode;

    public HostCaptureState Capture => _captureState;

    public void NotifyKeyPress(int code)
    {
        if (code == HostKeys.Escape && _session is not null) CancelCapture();
    }

    public void SetFocused(bool focused)
    {
        _service.SetFocused(focused);
        if (!focused) Abort(null);
    }

    public void BeginCapture(string actionId, HostBindingSlot slot)
    {
        if (_session is not null || _readOnly() || _service.IsSuspended || !TryAction(actionId, out ControlAction action)) return;
        ControlActionDefinition definition = ControlCatalog.Get(action);
        if (slot == HostBindingSlot.Axis ? !definition.AcceptsAxis : !definition.AcceptsDigital) return;
        Open(new CaptureSession(slot == HostBindingSlot.Axis ? InputKind.Axis : InputKind.Button)
        { Action = action, ActionId = actionId, Slot = slot });
    }

    public void BeginCalibration(string actionId)
    {
        if (_session is not null || _readOnly() || _service.IsSuspended || !TryAction(actionId, out ControlAction action)) return;
        if (Active.GetBindings(action).Axis is not { } axis) { Reject("Cette commande n'a pas d'axe à mesurer."); return; }
        ControlDevice? device = DeviceMatcher.Resolve(axis.Device, _listed).Device;
        InputElement? element = device?.Inputs.FirstOrDefault(i => i.Kind == InputKind.Axis && i.Code == axis.Code);
        if (device is not { IsAvailable: true } || element is null)
        {
            Reject("Axe indisponible. Rebranchez le périphérique ou associez son remplaçant.");
            return;
        }
        Open(new CaptureSession(InputKind.Axis)
        { Action = action, ActionId = actionId, Slot = HostBindingSlot.Axis, Device = device, Element = element, ExistingCalibration = axis.Calibration });
    }

    public void BeginIdentification(int issueIndex)
    {
        if (_session is not null || _readOnly() || _service.IsSuspended || issueIndex < 0 || issueIndex >= _issueIdentities.Length) return;
        HashSet<DeviceIdentity> eligible = _issues[issueIndex].CandidateDeviceIds
            .Where(_deviceById.ContainsKey).Select(id => _deviceById[id].Identity).ToHashSet();
        Open(new CaptureSession(InputKind.Axis)
        { DeviceToReplace = _issueIdentities[issueIndex], Eligible = eligible, DigitalIdentification = new InputCapture(InputKind.Button) });
    }

    /// <summary>Assistant : ordre de ControlsScreen.Bindings.cs (~239-265) ; chaque capture remplace d'office une liaison en conflit.</summary>
    public void StartWizard()
    {
        if (_session is not null || _readOnly() || _service.IsSuspended) return;
        _wizard.Clear();
        ControlActionKind[] driving = [ControlActionKind.Steering, ControlActionKind.SteerLeft, ControlActionKind.SteerRight,
            ControlActionKind.Throttle, ControlActionKind.Brake, ControlActionKind.Clutch, ControlActionKind.Handbrake];
        foreach (ControlActionKind kind in driving) EnqueueKind(kind);
        TransmissionMode transmission = Active.Transmission;
        if (transmission == TransmissionMode.Sequential) { EnqueueKind(ControlActionKind.ShiftUp); EnqueueKind(ControlActionKind.ShiftDown); }
        if (transmission == TransmissionMode.HPattern)
            foreach (ControlActionDefinition d in _definitions.Where(d => d.Action.Kind == ControlActionKind.Gear && d.Action.Gear <= DefaultForwardGears))
                _wizard.Enqueue(d.Action);
        EnqueueKind(ControlActionKind.Reverse);
        if (transmission != TransmissionMode.Automatic) EnqueueKind(ControlActionKind.Neutral);
        foreach (ControlActionKind kind in new[] { ControlActionKind.Reset, ControlActionKind.Camera, ControlActionKind.Telemetry, ControlActionKind.FfbSettings })
            EnqueueKind(kind);
        _wizardActive = true;
        NextWizardStep();
    }

    private void EnqueueKind(ControlActionKind kind)
    {
        foreach (ControlActionDefinition d in _definitions)
            if (d.Action.Kind == kind) { _wizard.Enqueue(d.Action); return; }
    }

    private void NextWizardStep()
    {
        if (_wizard.Count == 0) { _wizardActive = false; return; }
        ControlAction action = _wizard.Dequeue();
        bool axis = ControlCatalog.Get(action).AcceptsAxis;
        Open(new CaptureSession(axis ? InputKind.Axis : InputKind.Button)
        { Action = action, ActionId = ActionId(action), Slot = axis ? HostBindingSlot.Axis : HostBindingSlot.Primary });
    }

    public void CancelCapture() => Abort(null);

    public void ChooseCandidate(int index, bool held)
    {
        if (_session is not { Phase: HostCapturePhase.Choose } session || index < 0 || index >= session.Choices.Length) return;
        Choose(session, session.Choices[index], held);
    }

    public void ConfirmMeasure()
    {
        if (_session is not { Phase: HostCapturePhase.Measure } session) return;
        MeasureResult result = session.Confirm(out AxisCalibration? calibration, out string? error);
        switch (result)
        {
            case MeasureResult.NotReady: return;
            case MeasureResult.NextStep: Publish(MeasurePrompt(session)); return;
            case MeasureResult.Invalid:
                Publish(MeasurePrompt(session) + " " + error);
                _messages.Clear();
                _messages.Add(error!);
                return;
        }
        AxisBinding axis = new(session.Device!.Identity, session.Element!.Code, calibration!);
        Commit(session, Active.GetBindings(session.Action) with { Axis = axis }, InputKind.Axis, axis.Device, axis.Code);
    }

    public HostControlsResult ResolveConflict(bool replace)
    {
        if (_session is not { Phase: HostCapturePhase.Conflict } || _pendingBindings is null) return HostControlsResult.Rejected;
        if (!replace) { Abort(null); return HostControlsResult.Applied; }
        return ApplyReplacement();
    }

    private void Open(CaptureSession session)
    {
        _session = session;
        session.Begin(_service.Samples);
        _messages.Clear();
        Publish(session.Phase == HostCapturePhase.Measure ? MeasurePrompt(session) : "Relâchez les commandes. Mesure du repos…");
    }

    /// <summary>Annule la capture (et l'assistant) ; <paramref name="message"/> devient le texte de <see cref="Messages"/>.</summary>
    private void Abort(string? message)
    {
        if (_session is null && !_wizardActive) return;
        _wizard.Clear();
        _wizardActive = false;
        Finish();
        if (message is not null) { _messages.Clear(); _messages.Add(message); }
        _revision++;
    }

    private void Finish()
    {
        _session = null;
        _pendingBindings = null;
        _pendingDevice = null;
        _captureState = IdleCapture;
    }

    private void UpdateCapture(double delta)
    {
        if (_session is not { } session) return;
        if (_service.IsSuspended) { Abort(null); return; }
        switch (session.Update(_service.Samples, delta))
        {
            case CaptureEvent.Disconnected:
                Abort("Périphérique déconnecté. Recommencez la capture après la reconnexion.");
                break;
            case CaptureEvent.Listening:
                Publish(CaptureSession.ListenPrompt(session.IdentifiesDevice, session.Kind, HoldInHPattern(session)));
                break;
            case CaptureEvent.Settled:
                if (session.Settle() is { } only) { Choose(session, only, false); break; }
                Publish(session.IdentifiesDevice ? "Confirmez le périphérique" : "Plusieurs entrées ont réagi. Bougez les commandes pour comparer leurs jauges, puis choisissez l’entrée.");
                break;
            case CaptureEvent.LevelsChanged:
                Publish(_captureState.Prompt);
                break;
        }
    }

    private bool HoldInHPattern(CaptureSession session) =>
        session.Kind == InputKind.Button && CanBeHeld(session.Action) && Active.Transmission == TransmissionMode.HPattern;

    private string MeasurePrompt(CaptureSession session) => CaptureSession.MeasurePrompt(session.Steering, session.MeasureStep);

    private void Publish(string prompt)
    {
        CaptureSession session = _session!;
        HostCaptureCandidate[] candidates = [];
        if (session.Phase == HostCapturePhase.Choose)
        {
            bool canHold = HoldInHPattern(session);
            candidates = session.Choices.Select((c, i) => new HostCaptureCandidate($"{c.Device.Identity.Name} · {c.Element.Name}",
                session.Levels[i], canHold && !IsKeyboard(c.Device.Identity))).ToArray();
        }
        bool measuring = session.Phase == HostCapturePhase.Measure;
        _captureState = new HostCaptureState(session.Phase, session.ActionId, prompt, candidates,
            measuring ? session.MeasureStep : 0, measuring ? session.MeasureSteps : 0,
            session.Phase == HostCapturePhase.Conflict ? ActionId(_pendingOther) : null);
        _revision++;
    }

    private void Choose(CaptureSession session, CaptureCandidate candidate, bool held)
    {
        if (session.IdentifiesDevice)
        {
            ControlProfile draft = Active.Clone();
            draft.ReassociateDevice(session.DeviceToReplace!, candidate.Device.Identity);
            Finish();
            Write(draft);
            return;
        }
        if (session.Kind == InputKind.Axis) { session.BeginMeasure(candidate); Publish(MeasurePrompt(session)); return; }
        DigitalBinding binding = new(candidate.Device.Identity, candidate.Element.Code,
            held && !IsKeyboard(candidate.Device.Identity) && CanBeHeld(session.Action) ? DigitalBehavior.Held : DigitalBehavior.Momentary);
        ActionBindings current = Active.GetBindings(session.Action);
        Commit(session, session.Slot == HostBindingSlot.Primary ? current with { Primary = binding } : current with { Secondary = binding },
            binding.Kind, binding.Device, binding.Code);
    }

    /// <summary>Fin de capture : conflit avec une autre action (phase Conflict, ou remplacement d'office dans l'assistant), sinon écriture.</summary>
    private void Commit(CaptureSession session, ActionBindings bindings, InputKind kind, DeviceIdentity device, int code)
    {
        ControlAction? other = FindConflict(session.Action, kind, device, code);
        if (other is { } conflicting)
        {
            _pendingBindings = bindings;
            _pendingOther = conflicting;
            _pendingKind = kind;
            _pendingDevice = device;
            _pendingCode = code;
            if (!_wizardActive)
            {
                session.Phase = HostCapturePhase.Conflict;
                Publish($"Cette entrée est déjà utilisée par « {ControlCatalog.Get(conflicting).Label} ».");
                return;
            }
            ApplyReplacement();
            return;
        }
        bool wizard = _wizardActive;
        Finish();
        HostControlsResult result = Write(ApplyTo(Active.Clone(), bindings));
        if (wizard && result == HostControlsResult.Applied) NextWizardStep();
        else if (result != HostControlsResult.Applied) { _wizard.Clear(); _wizardActive = false; }
    }

    private HostControlsResult ApplyReplacement()
    {
        ControlProfile draft = Active.Clone();
        ApplyTo(draft, _pendingBindings!);
        ActionBindings other = draft.GetBindings(_pendingOther);
        draft.SetBindings(ClearMatching(other, _pendingKind, _pendingDevice!, _pendingCode));
        bool wizard = _wizardActive;
        Finish();
        HostControlsResult result = Write(draft);
        if (wizard && result == HostControlsResult.Applied) NextWizardStep();
        else if (result != HostControlsResult.Applied) { _wizard.Clear(); _wizardActive = false; }
        return result;
    }

    private static ControlProfile ApplyTo(ControlProfile draft, ActionBindings bindings)
    {
        draft.SetBindings(bindings);
        return draft;
    }

    private ControlAction? FindConflict(ControlAction action, InputKind kind, DeviceIdentity device, int code)
    {
        ControlActionDefinition self = ControlCatalog.Get(action);
        foreach (ActionBindings other in Active.Bindings)
        {
            if (other.Action.Equals(action)) continue;
            if (!Uses(other, kind, device, code)) continue;
            if ((self.Modes & ControlCatalog.Get(other.Action).Modes) == 0) continue;
            return other.Action;
        }
        return null;
    }

    private static bool Uses(ActionBindings b, InputKind kind, DeviceIdentity device, int code) =>
        (kind == InputKind.Axis && b.Axis is { } a && a.Code == code && device.ReferencesSameDevice(a.Device))
        || (kind != InputKind.Axis && (Matches(b.Primary, kind, device, code) || Matches(b.Secondary, kind, device, code)));

    private static bool Matches(DigitalBinding? d, InputKind kind, DeviceIdentity device, int code) =>
        d is not null && d.Kind == kind && d.Code == code && device.ReferencesSameDevice(d.Device);

    private static ActionBindings ClearMatching(ActionBindings b, InputKind kind, DeviceIdentity device, int code) => b with
    {
        Axis = kind == InputKind.Axis && b.Axis is { } a && a.Code == code && device.ReferencesSameDevice(a.Device) ? null : b.Axis,
        Primary = Matches(b.Primary, kind, device, code) ? null : b.Primary,
        Secondary = Matches(b.Secondary, kind, device, code) ? null : b.Secondary,
    };
}
