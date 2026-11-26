using Godot;
using RacingGame.Controls;

namespace RacingGame.Client.ControlsUi;

internal sealed partial class ControlsScreen
{
    private OptionButton _devicePicker = null!;
    private VBoxContainer _deviceInventory = null!;
    private VBoxContainer _deviceProblems = null!;
    private Label _deviceStatus = null!;
    private ControlDevice[] _listedDevices = [];
    private readonly List<(InputElement Element, Label Value, ProgressBar Meter)> _deviceValues = [];

    private void BuildDevices(VBoxContainer tab)
    {
        HBoxContainer picker = Row(tab);
        Text(picker, "Périphérique");
        _devicePicker = new OptionButton
        {
            Name = "ControlDevices",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _devicePicker.ItemSelected += _ => ShowDeviceInventory();
        picker.AddChild(_devicePicker);
        _deviceStatus = Text(tab, "", 14, Warning, wrap: true);
        _deviceStatus.Hide();
        _deviceProblems = Column(tab, 5);
        _deviceInventory = ScrollingColumn(tab, 6);
    }

    private void RefreshDevices()
    {
        DeviceIdentity? selection = _devicePicker.Selected >= 0 && _devicePicker.Selected < _listedDevices.Length
            ? _listedDevices[_devicePicker.Selected].Identity : null;
        _listedDevices = _host.Devices.ToArray();
        _devicePicker.Clear();
        foreach (ControlDevice device in _listedDevices)
            _devicePicker.AddItem(DeviceLabel(device));
        int index = Array.FindIndex(_listedDevices, device => device.Identity == selection);
        if (_listedDevices.Length > 0) _devicePicker.Select(Math.Max(0, index));
        ShowDeviceInventory();
        RefreshReassociation();
    }

    private void ShowDeviceInventory()
    {
        Clear(_deviceInventory);
        _deviceValues.Clear();
        int index = _devicePicker.Selected;
        if (index < 0 || index >= _listedDevices.Length)
        {
            Text(_deviceInventory, "Aucun périphérique détecté.", 15, Muted);
            return;
        }
        ControlDevice device = _listedDevices[index];
        string actuators = device.Actuators.Count == 0 ? "Aucun actionneur FFB détecté"
            : $"Actionneurs FFB · {string.Join(", ", device.Actuators.Select(actuator => actuator.Name))}";
        Text(_deviceInventory, $"{device.Identity.Backend} · {actuators}", 15, Muted, wrap: true);
        if (device.Inputs.Count == 0) Text(_deviceInventory, "Aucune entrée détectée.", 15, Muted);
        foreach (InputElement element in device.Inputs.OrderBy(input => input.Kind).ThenBy(input => input.Code))
        {
            HBoxContainer row = Row(_deviceInventory, 10);
            Label name = Text(row, element.Name, 14, wrap: true);
            name.CustomMinimumSize = new(176, 0);
            Label value = Text(row, "", 14, Muted);
            value.CustomMinimumSize = new(135, 0);
            _deviceValues.Add((element, value, Meter(row)));
        }
        RefreshDeviceValues();
    }

    private void RefreshDeviceValues()
    {
        if (_tabs.CurrentTab != DevicesTab) return;
        string? status = _host.InputStatus;
        _deviceStatus.Text = status ?? "";
        _deviceStatus.Visible = !string.IsNullOrWhiteSpace(status);
        if (_devicePicker.Selected is < 0 || _devicePicker.Selected >= _listedDevices.Length) return;
        DeviceIdentity identity = _listedDevices[_devicePicker.Selected].Identity;
        DeviceSample? sample = _host.Samples.FirstOrDefault(item => item.Device.Identity == identity);
        foreach (var row in _deviceValues)
        {
            if (sample is not null && sample.TryRead(row.Element.Kind, row.Element.Code, out float raw))
            {
                ShowRaw(row.Value, row.Meter, row.Element, raw);
                continue;
            }
            row.Value.Text = "Indisponible";
            row.Meter.Value = 0;
        }
    }

    private void RefreshReassociation()
    {
        Clear(_deviceProblems);
        HashSet<DeviceIdentity> referenced = [];
        foreach (ActionBindings binding in _draft.Bindings)
        {
            if (binding.Axis is { } axis) referenced.Add(axis.Device);
            if (binding.Primary is { } primary) referenced.Add(primary.Device);
            if (binding.Secondary is { } secondary) referenced.Add(secondary.Device);
        }
        if (_draft.Ffb.Device is { } output) referenced.Add(output);
        foreach (DeviceIdentity identity in referenced.Where(device => !IsKeyboard(device)).OrderBy(device => device.Name))
        {
            DeviceMatch match = DeviceMatcher.Resolve(identity, _listedDevices);
            if (match.Device is not null) continue;
            ControlDevice[] candidates = match.Candidates.Count != 0 ? match.Candidates.ToArray() :
                _listedDevices.Where(device => !IsKeyboard(device.Identity) && device.Inputs.Count > 0).ToArray();
            HBoxContainer row = Row(_deviceProblems);
            string detail = match.Status == DeviceMatchStatus.NeedsConfirmation
                ? $"{identity.Name} · association à confirmer parmi {string.Join(", ", candidates.Select(DeviceLabel))}"
                : $"{identity.Name} · périphérique déconnecté";
            Label reason = Text(row, detail, 14, Warning, wrap: true);
            reason.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            if (candidates.Length > 0)
                ActionButton(row, match.Status == DeviceMatchStatus.NeedsConfirmation ? "Identifier" : "Transférer…",
                    () => BeginIdentification(identity, candidates));
        }
    }

    private void TransferDevice(DeviceIdentity previous, DeviceIdentity next)
    {
        _draft.ReassociateDevice(previous, next);
        RefreshBindings();
        RefreshReassociation();
        RefreshFeedbackDevices();
        ResetPreview();
        if (ShowValidation())
            SetStatus("Affectations transférées dans le brouillon. Les axes concernés peuvent être recalibrés dans Affectations.");
    }

    private string DeviceLabel(ControlDevice device)
    {
        DeviceIdentity identity = device.Identity;
        bool duplicate = _host.Devices.Count(item =>
            StringComparer.OrdinalIgnoreCase.Equals(item.Identity.Name, identity.Name)) > 1;
        if (!duplicate) return identity.Name;
        string suffix = identity.InstanceId.Length > 8 ? identity.InstanceId[..8] : identity.InstanceId;
        return $"{identity.Name} · {suffix}";
    }
}
