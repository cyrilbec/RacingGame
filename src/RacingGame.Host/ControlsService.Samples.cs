using RacingGame.Controls;
using RacingGame.Controls.DirectInput;

using TransmissionKind = RacingGame.Controls.TransmissionMode;

namespace RacingGame.Host;

/// <summary>Relevé des périphériques : réserves réutilisées, sans allocation tant que la liste ne change pas.</summary>
internal sealed partial class ControlsService
{
    private HashSet<(DeviceIdentity Device, InputElementId Input)> _heldScratch = [];
    private HashSet<DeviceIdentity> _currentScratch = [];
    private Dictionary<InputElementId, float>? _keyValues;
    private DeviceSample? _keyboardSample;
    private readonly List<DeviceSample> _sampleList = [];
    private readonly List<(DeviceSample Source, DeviceSample View)> _unfocused = [];
    private ControlDevice[] _devicesArray = [];

    /// <summary>
    /// Relève les périphériques sans allocation tant que leur liste ne change pas : liste, dictionnaire du clavier, ensembles
    /// et vues « sans focus » sont des réserves réutilisées ; <see cref="Devices"/> n'est remplacé que si un périphérique change.
    /// </summary>
    private void RefreshSamples()
    {
        _keyValues ??= new(_keyboard.Inputs.Count);
        if (_focused && _isKeyDown is { } isKeyDown)
        {
            for (int i = 0; i < _keyboard.Inputs.Count; i++)
            {
                InputElement key = _keyboard.Inputs[i];
                _keyValues[key.Id] = isKeyDown(key.Code) ? 1f : 0f;
            }
        }
        else _keyValues.Clear();
        if (_keyboardSample is null || _keyboardSample.Device.IsAvailable != _focused)
            _keyboardSample = new(_keyboard with { IsAvailable = _focused }, _keyValues);
        List<DeviceSample> samples = _sampleList;
        samples.Clear();
        samples.Add(_keyboardSample);
        if (!IsSuspended && _feedback.Hardware is DirectInputWheelService native)
        {
            IReadOnlyList<DeviceSample> devices = native.ReadDevices();
            for (int i = 0; i < devices.Count; i++) samples.Add(devices[i]);
            while (native.TryReadPress(out var press)) _presses.Add(press);
        }

        HashSet<(DeviceIdentity, InputElementId)> held = _heldScratch;
        held.Clear();
        int ordinal = 0;
        for (int b = 0; !IsSuspended && b < _backends.Count; b++)
        {
            IReadOnlyList<DeviceSample> read = _backends[b].ReadDevices();
            for (int s = 0; s < read.Count; s++)
            {
                DeviceSample sample = read[s];
                samples.Add(_focused ? sample : Unfocused(ordinal, sample));
                ordinal++;
                if (!_focused || !sample.Device.IsAvailable) continue;
                IReadOnlyList<InputElement> inputs = sample.Device.Inputs;
                for (int i = 0; i < inputs.Count; i++)
                {
                    InputElement input = inputs[i];
                    if (input.Kind == InputKind.Axis || !sample.TryRead(input.Kind, input.Code, out float value) ||
                        value < 0.5f) continue;
                    var entry = (sample.Device.Identity, input.Id);
                    held.Add(entry);
                    if (_available.Contains(entry.Identity) && !_additionalHeld.Contains(entry))
                        _presses.Add(new(entry.Identity, entry.Id, Now));
                }
            }
        }
        (_additionalHeld, _heldScratch) = (held, _additionalHeld);
        Samples = samples;
        RefreshDevices(samples);
        if (PressObserver is { } observer)
            foreach (DevicePress press in _presses) observer(press);
    }

    /// <summary>Reçoit les appuis de chaque relevé (atelier voiture) ; nul en jeu.</summary>
    internal Action<DevicePress>? PressObserver { get; set; }

    /// <summary>Vue « indisponible » d'un échantillon, recréée seulement quand l'échantillon source change.</summary>
    private DeviceSample Unfocused(int ordinal, DeviceSample source)
    {
        while (_unfocused.Count <= ordinal) _unfocused.Add((source, source));
        if (ReferenceEquals(_unfocused[ordinal].Source, source) && !ReferenceEquals(source, _unfocused[ordinal].View)) return _unfocused[ordinal].View;
        DeviceSample view = source with { Device = source.Device with { IsAvailable = false } };
        _unfocused[ordinal] = (source, view);
        return view;
    }

    private void RefreshDevices(List<DeviceSample> samples)
    {
        ControlDevice[] known = _devicesArray;
        bool same = known.Length == samples.Count;
        for (int i = 0; same && i < known.Length; i++)
        {
            ControlDevice a = known[i], b = samples[i].Device;
            same = ReferenceEquals(a, b) || (a.IsAvailable == b.IsAvailable && ReferenceEquals(a.Inputs, b.Inputs) &&
                ReferenceEquals(a.Actuators, b.Actuators) && a.Identity == b.Identity);
        }
        if (same) return;
        ControlDevice[] next = new ControlDevice[samples.Count];
        for (int i = 0; i < next.Length; i++) next[i] = samples[i].Device;
        _devicesArray = next;
        Devices = next;
    }

    private void DetectDeviceChanges()
    {
        HashSet<DeviceIdentity> current = _currentScratch;
        current.Clear();
        for (int i = 0; i < Samples.Count; i++)
            if (Samples[i].Device.IsAvailable) current.Add(Samples[i].Device.Identity);
        bool unchanged = current.Count == _available.Count;
        foreach (DeviceIdentity identity in current)
            if (!unchanged || !_available.Contains(identity)) { unchanged = false; break; }
        if (unchanged) return;
        OnDevicesChanged([.. current]);
    }

    private void OnDevicesChanged(HashSet<DeviceIdentity> current)
    {
        if (_focused && ActiveProfile.Transmission == TransmissionKind.HPattern &&
            _heldGearDevices.Any(device => !current.Contains(device)))
        {
            IsGearConfirmationRequired = true;
            _gates.AllowHeldGearOnClose = false;
        }
        // A first sample from a new acquisition is a level, not a new press.
        BlockHeld(current.Except(_available).ToHashSet());
        _available = current;
        Invalidate(releaseHeld: false);
    }

}
