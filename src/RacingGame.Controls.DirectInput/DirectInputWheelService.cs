using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Threading;
using RacingGame.Session;
using RacingGame.Session.Driving;
using Device = RacingGame.Controls.DirectInput.DirectInputDevices.Device;
using DeviceInfo = RacingGame.Controls.DirectInput.DirectInputDevices.DeviceInfo;

namespace RacingGame.Controls.DirectInput;

/// <summary>Owns all native controller handles and the selected effect on a single worker.</summary>
public sealed class DirectInputWheelService : IControlBackend, IForceFeedbackHardware
{
    private sealed class Controller(ControlDevice description, Device? handle)
    {
        public ControlDevice Description { get; } = description;
        public Device? Handle { get; set; } = handle;
        public bool HasSample { get; set; }
        public HashSet<int> Held { get; } = [];
    }

    private readonly long _pollInterval;
    private readonly long _publicationInterval;
    private static readonly long MaxInputAge = Stopwatch.Frequency / 10;
    private readonly Dictionary<Guid, Controller> _controllers = [];
    private readonly ConcurrentQueue<DevicePress> _presses = new();
    private readonly Func<bool> _hasFocus;
    private readonly Action<DirectInputWheelService, long> _tickFeedback;
    private readonly Thread _worker;
    private readonly Thread _discovery;
    private readonly ManualResetEventSlim _stopDiscovery = new();
    private readonly TripleBuffer<DeviceScan> _deviceScans = new(default);
    private readonly nint _window;
    private DirectInputDevices? _native;
    private readonly record struct DeviceScan(IReadOnlyList<DeviceInfo>? Devices, string? Issue);
    private readonly DeviceSampleBank _bank = new();
    private long _nextPublication;
    private FastTarget? _fastTarget;
    private FastTarget? _fastResolved;
    private readonly Controller?[] _fastSlots = new Controller?[4];
    private int _controllersVersion;
    private int _fastControllersVersion = -1;
    private int _disposed;
    private volatile bool _stop;
    private bool _wasFocused;
    private Device? _feedbackHandle;
    private Guid _feedbackDevice;
    private int? _actuator;
    private long _retryAfter;
    private ForceFeedbackStatus _status;
    private string? _inputIssue;
    private string? _outputIssue;

    /// <summary>
    /// Optional pacing by the physics loop: blocks until a batch is published and returns true, or returns false on
    /// timeout. The worker then polls, processes and sends right after the physics instead of on its own timer.
    /// </summary>
    public Func<bool>? WaitForPhysics { get; set; }

    public static IForceFeedbackHardware Create(ForceFeedbackHardwareContext c) =>
        new DirectInputWheelService(c.Window, c.HasFocus, (s, now) => c.Tick(s, now), c.FrequencyHz, c.BatchFrequencyHz) { WaitForPhysics = c.WaitForPhysics };

    public DirectInputWheelService(nint window, Func<bool> hasFocus, Action<DirectInputWheelService, long> tickFeedback, int frequencyHz,
        int? batchFrequencyHz = null)
    {
        _window = WindowsWheelPlatform.GetOwnedTopLevelWindow(window);
        _hasFocus = hasFocus;
        _tickFeedback = tickFeedback;
        _pollInterval = Math.Max(1, (long)Math.Round(Stopwatch.Frequency / (double)frequencyHz));
        _publicationInterval = 3 * Math.Max(1, (long)Math.Round(Stopwatch.Frequency / (double)(batchFrequencyHz ?? frequencyHz)));
        _worker = new Thread(Run) { IsBackground = true, Name = "DirectInput controllers and force feedback" };
        _discovery = new Thread(DiscoverDevices) { IsBackground = true, Name = "DirectInput controller discovery" };
        _worker.Start();
        try { _discovery.Start(); }
        catch
        {
            _stop = true;
            _worker.Join(TimeSpan.FromSeconds(1));
            _stopDiscovery.Dispose();
            throw;
        }
    }

    public string Id => DeviceIdentity.DirectInputBackend;

    public IReadOnlyList<DeviceSample> ReadDevices()
    {
        IReadOnlyList<DeviceSample> samples = _bank.Read(out long timestamp);
        if (Stopwatch.GetTimestamp() - timestamp <= MaxInputAge) return samples;

        // Keep the device inventory when input samples expire during a driver call.
        return samples.Select(sample => new DeviceSample(sample.Device with { IsAvailable = false },
            System.Collections.Immutable.ImmutableDictionary<InputElementId, float>.Empty)).ToArray();
    }
    public bool TryReadPress(out DevicePress press) => _presses.TryDequeue(out press);
    public string? InputIssue => Volatile.Read(ref _inputIssue);
    public string? OutputIssue => _outputIssue;
    public ForceFeedbackStatus Status => _status;
    public float? LastSentNormalized { get; private set; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop = true;
        _stopDiscovery.Set();
        _worker.Join(TimeSpan.FromSeconds(1));
        if (_discovery.Join(TimeSpan.FromSeconds(1))) _stopDiscovery.Dispose();
    }

    public void SelectOutput(DeviceIdentity? target, int? actuator, long now, bool acquire)
    {
        _outputIssue = null;
        if (!_hasFocus() || (_window != 0 && !WindowsWheelPlatform.IsForeground(_window)))
        {
            ReleaseOutput();
            _status = ForceFeedbackStatus.Unfocused;
            _outputIssue = "Placez la fenêtre du jeu au premier plan.";
            return;
        }
        if (_window == 0)
        {
            ReleaseOutput();
            _status = ForceFeedbackStatus.Unsupported;
            _outputIssue = "Ouvrez le jeu dans une fenêtre autonome pour le FFB DirectInput.";
            return;
        }

        var match = target is null ? null : DeviceMatcher.Resolve(target, _controllers.Values.Select(x => x.Description));
        if (match?.Device is not { } selected || !Guid.TryParse(selected.Identity.InstanceId, out Guid id)
            || !_controllers.TryGetValue(id, out Controller? controller))
        {
            ReleaseOutput();
            _status = ForceFeedbackStatus.DeviceNotFound;
            _outputIssue = match?.Status == DeviceMatchStatus.NeedsConfirmation
                ? "Confirmez l’identité de la sortie FFB." : "Sortie FFB introuvable.";
            return;
        }

        int? code = actuator;
        if (selected.Actuators.Count == 1 && code is null)
            code = selected.Actuators[0].Code;
        if (code is null || !selected.Actuators.Any(x => x.Code == code))
        {
            ReleaseOutput();
            _status = ForceFeedbackStatus.Unsupported;
            _outputIssue = "Sélectionnez un actionneur compatible avec la force constante.";
            return;
        }
        if (controller.Handle is null)
        {
            ReleaseOutput();
            _status = ForceFeedbackStatus.AcquisitionLost;
            _outputIssue = "La sortie est présente, mais son acquisition est indisponible.";
            return;
        }

        if (_feedbackDevice != id || _actuator != code || !acquire)
        {
            ReleaseOutput();
            if (_feedbackDevice != id || _actuator != code) _retryAfter = 0;
            _feedbackDevice = id;
            _actuator = code;
        }
        if (!acquire || _feedbackHandle != null)
        {
            _status = ForceFeedbackStatus.Ready;
            return;
        }
        if (now < _retryAfter)
        {
            _status = ForceFeedbackStatus.AcquisitionLost;
            _outputIssue = "Acquisition exclusive indisponible. Vérifiez qu’aucune autre application n’utilise la sortie.";
            return;
        }

        _feedbackHandle = controller.Handle;
        try
        {
            _feedbackHandle.OpenConstantForce(_window, code);
            _status = ForceFeedbackStatus.Ready;
        }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException or NotSupportedException)
        {
            ReleaseOutput();
            _retryAfter = now + Stopwatch.Frequency;
            _status = ex is NotSupportedException ? ForceFeedbackStatus.Unsupported : ForceFeedbackStatus.AcquisitionLost;
            _outputIssue = ex is NotSupportedException ? ex.Message
                : "Acquisition exclusive indisponible. Vérifiez qu’aucune autre application n’utilise la sortie.";
        }
    }

    public bool TrySend(float normalized)
    {
        if (_feedbackHandle is null || Status != ForceFeedbackStatus.Ready || _stop || !_hasFocus()
            || !WindowsWheelPlatform.IsForeground(_window))
            return false;
        try
        {
            LastSentNormalized = _feedbackHandle.SendConstantForce(normalized);
            return true;
        }
        catch (ExternalException)
        {
            ReleaseOutput();
            _retryAfter = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
            _status = ForceFeedbackStatus.AcquisitionLost;
            _outputIssue = "Acquisition perdue pendant l’envoi du retour de force.";
            return false;
        }
    }

    public void StopForce()
    {
        LastSentNormalized = null;
        if (_feedbackHandle?.StopConstantForce() == false)
            ReleaseOutput();
    }

    public void ReleaseOutput()
    {
        Device? handle = _feedbackHandle;
        _feedbackHandle = null;
        LastSentNormalized = null;
        if (handle is null) return;
        try
        {
            handle.UseInputOnly();
        }
        catch (ExternalException)
        {
            if (_controllers.TryGetValue(_feedbackDevice, out Controller? controller))
                LoseController(controller);
        }
    }

    private void Run()
    {
        try
        {
            using CadenceTimer timer = new();
            long deadline = Stopwatch.GetTimestamp();
            while (!_stop)
            {
                long now = Stopwatch.GetTimestamp();
                if (_deviceScans.TryRead(out DeviceScan scan)) ApplyDeviceScan(in scan);
                bool focused = _hasFocus();
                if (_wasFocused && !focused)
                {
                    ReleaseOutput();
                    _presses.Clear();
                }
                Poll(now, focused);
                _wasFocused = focused;
                _tickFeedback(this, now);

                if (WaitForPhysics?.Invoke() == true)
                {
                    deadline = Stopwatch.GetTimestamp();
                    continue;
                }
                timer.WaitForNext(ref deadline, _pollInterval);
            }
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _inputIssue, $"Le service DirectInput s’est arrêté. {ex.Message}");
        }
        finally
        {
            _stop = true;
            ReleaseOutput();
            foreach (Controller entry in _controllers.Values) entry.Handle?.Dispose();
            _native?.Dispose();
            _presses.Clear();
            _bank.Clear();
        }
    }

    private void DiscoverDevices()
    {
        DirectInputDevices? discovery = null;
        try
        {
            while (!_stop)
            {
                long next = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
                DeviceScan scan;
                try
                {
                    discovery ??= new DirectInputDevices();
                    scan = new(discovery.Enumerate(), null);
                }
                catch (ExternalException ex)
                {
                    scan = new(null, $"Énumération DirectInput indisponible. {ex.Message}");
                }
                _deviceScans.TryPublish(in scan);
                long remaining = next - Stopwatch.GetTimestamp();
                if (remaining > 0) _stopDiscovery.Wait(TimeSpan.FromSeconds(remaining / (double)Stopwatch.Frequency));
            }
        }
        catch (Exception ex)
        {
            DeviceScan failure = new(null, $"La recherche de périphériques DirectInput s’est arrêtée. {ex.Message}");
            _deviceScans.TryPublish(in failure);
        }
        finally { discovery?.Dispose(); }
    }

    private void ApplyDeviceScan(in DeviceScan scan)
    {
        if (scan.Devices is not { } devices)
        {
            if (scan.Issue is { } issue) Volatile.Write(ref _inputIssue, issue);
            return;
        }
        try
        {
            foreach (Guid id in _controllers.Keys.Except(devices.Select(x => x.Id)).ToArray())
            {
                LoseController(_controllers[id]);
                _controllers.Remove(id);
                _nextPublication = 0;
            }
            foreach (DeviceInfo info in devices)
            {
                if (_controllers.TryGetValue(info.Id, out Controller? entry) && entry.Handle != null) continue;
                _native ??= new DirectInputDevices();
                _controllers[info.Id] = OpenController(info, entry);
                _controllersVersion++;
                _nextPublication = 0;
            }
            Volatile.Write(ref _inputIssue, null);
        }
        catch (ExternalException ex)
        {
            Volatile.Write(ref _inputIssue, $"Ouverture DirectInput indisponible. {ex.Message}");
        }
    }

    private Controller OpenController(DeviceInfo info, Controller? previous)
    {
        var identity = new DeviceIdentity(DeviceIdentity.DirectInputBackend, info.Id.ToString(),
            info.ProductId.ToString(), info.Name, ProductName: info.Product);
        Device? handle = null;
        try
        {
            handle = _native!.Open(info);
            var inputs = handle.Axes.Order().Select(code =>
                {
                    var (minimum, maximum) = handle.GetAxisRange(code);
                    return new InputElement(InputKind.Axis, code, handle.GetObjectName(true, code), minimum, maximum);
                })
                .Concat(handle.Buttons.Order().Select(code =>
                    new InputElement(InputKind.Button, code, handle.GetObjectName(false, code), 0, 1))).ToArray();
            FfbActuator[] actuators;
            try
            {
                actuators = handle.CanSendConstantForce
                    ? handle.Actuators.Order().Select(code => new FfbActuator(code, handle.GetObjectName(true, code))).ToArray()
                    : [];
            }
            catch (ExternalException)
            {
                actuators = [];
            }
            return new(new ControlDevice(identity, inputs, actuators), handle);
        }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException)
        {
            handle?.Dispose();
            return new(previous?.Description ?? new ControlDevice(identity, [], [], false), null);
        }
    }

    private void Poll(long now, bool focused)
    {
        foreach (Controller entry in _controllers.Values)
        {
            Device? handle = entry.Handle;
            bool readable = focused && handle is not null && handle.ReadState();
            if (readable != entry.HasSample) _nextPublication = 0;
            if (readable)
            {
                foreach (int button in handle!.Buttons)
                {
                    if (!handle.IsPressed(button)) entry.Held.Remove(button);
                    else if (entry.Held.Add(button) && entry.HasSample)
                        _presses.Enqueue(new(entry.Description.Identity, new(InputKind.Button, button), now));
                }
            }
            else if (focused && handle is not null) LoseController(entry);
            else entry.Held.Clear();
            entry.HasSample = readable;
        }
        while (_presses.Count > 256) _presses.TryDequeue(out _);
        PublishFastAxes(now);
        if (now >= _nextPublication)
        {
            _nextPublication = now + _publicationInterval;
            int set = _bank.BeginWrite(_controllers.Count), device = 0;
            foreach (Controller entry in _controllers.Values) PublishSample(set, device++, entry);
            _bank.Commit(set, now);
        }
    }

    /// <summary>Called from the main thread; the worker picks the pair up at its next poll.</summary>
    public void SetFastAxes(FastAxisMap? map, FastAxisChannel? channel)
    {
        Volatile.Write(ref _fastTarget, new FastTarget(map, channel));
    }

    private void PublishFastAxes(long now)
    {
        FastTarget? target = Volatile.Read(ref _fastTarget);
        if (target is null || target.Map is not { } map || target.Channel is not { } channel) return;
        if (!ReferenceEquals(target, _fastResolved) || _fastControllersVersion != _controllersVersion)
        {
            // Allocation only when the map or the controller set changes.
            _fastResolved = target;
            _fastControllersVersion = _controllersVersion;
            Resolve(0, map.Steering);
            Resolve(1, map.Throttle);
            Resolve(2, map.Brake);
            Resolve(3, map.Clutch);
        }
        FastAxisMask valid = FastAxisMask.None;
        float steering = 0, throttle = 0, brake = 0, clutch = 0;
        if (Read(0, map.Steering, out float value)) { valid |= FastAxisMask.Steering; steering = value; }
        if (Read(1, map.Throttle, out value)) { valid |= FastAxisMask.Throttle; throttle = value; }
        if (Read(2, map.Brake, out value)) { valid |= FastAxisMask.Brake; brake = value; }
        if (Read(3, map.Clutch, out value)) { valid |= FastAxisMask.Clutch; clutch = value; }
        if (valid == FastAxisMask.None) return;
        FastAxes axes = new(now, map.Generation, valid, steering, throttle, brake, clutch);
        channel.Publish(in axes);

        bool Read(int slot, FastAxisBinding? binding, out float result)
        {
            result = 0;
            Controller? entry = _fastSlots[slot];
            if (binding is null || entry is null || !entry.HasSample || entry.Handle is not { } handle) return false;
            result = binding.Calibration.Normalize(handle.ReadAxis(binding.AxisCode));
            return true;
        }

        void Resolve(int slot, FastAxisBinding? binding)
        {
            Controller? found = null;
            if (binding is not null && Guid.TryParse(binding.InstanceId, out Guid id) &&
                _controllers.TryGetValue(id, out Controller? entry) && entry.Handle is { } handle &&
                handle.Axes.Contains(binding.AxisCode))
                found = entry;
            _fastSlots[slot] = found;
        }
    }

    private sealed record FastTarget(FastAxisMap? Map, FastAxisChannel? Channel);

    private void PublishSample(int set, int device, Controller entry)
    {
        bool readable = entry.HasSample;
        Dictionary<InputElementId, float> values = _bank.Device(set, device, entry.Description, readable);
        if (!readable) return;
        IReadOnlyList<InputElement> inputs = entry.Description.Inputs;
        for (int i = 0; i < inputs.Count; i++)
        {
            InputElement input = inputs[i];
            values[input.Id] = input.Kind == InputKind.Axis ? entry.Handle!.ReadAxis(input.Code)
                : entry.Held.Contains(input.Code) ? 1f : 0f;
        }
    }

    private void LoseController(Controller entry)
    {
        if (_feedbackHandle is not null && entry.Handle == _feedbackHandle)
        {
            _feedbackHandle = null;
            LastSentNormalized = null;
            _status = ForceFeedbackStatus.AcquisitionLost;
        }
        entry.Handle?.Dispose();
        entry.Handle = null;
        _controllersVersion++;
        entry.HasSample = false;
        entry.Held.Clear();
        _nextPublication = 0;
    }
}
