using RacingGame.ForceFeedback;

namespace RacingGame.Controls;

/// <summary>Mutable input and output fixtures published as independent samples for a fake backend.</summary>
public sealed class SimulatedControlBackend : IControlBackend, IForceFeedbackBackend
{
    public const string BackendId = "simulated";

    private readonly Dictionary<string, SimulationDevice> _devices = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public string Id => BackendId;

    public void Connect(ControlDevice descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!DeviceIdentity.Same(descriptor.Identity.Backend, Id))
            throw new ArgumentException("Le périphérique doit appartenir au backend simulé.", nameof(descriptor));
        _devices.Add(descriptor.Identity.InstanceId, new SimulationDevice(descriptor));
    }

    public void Disconnect(string instanceId)
    {
        if (_devices.Remove(instanceId, out SimulationDevice? device)) device.StopOutputs();
    }

    public void SetInput(string instanceId, InputKind kind, int code, float value)
    {
        SimulationDevice device = _devices[instanceId];
        var element = new InputElementId(kind, code);
        if (!device.Values.ContainsKey(element)) throw new ArgumentOutOfRangeException(nameof(code));
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        device.Values[element] = value;
    }

    public IReadOnlyList<DeviceSample> ReadDevices() => _devices.Values
        .Select(device => new DeviceSample(device.Descriptor, new Dictionary<InputElementId, float>(device.Values))).ToArray();

    public IForceFeedbackOutput CreateOutput(DeviceIdentity device, int actuatorCode) =>
        DeviceIdentity.Same(device.Backend, Id) && _devices.TryGetValue(device.InstanceId, out SimulationDevice? connection)
            && connection.Outputs.TryGetValue(actuatorCode, out SimulatedForceFeedbackOutput? output)
                ? output : throw new InvalidOperationException("L’actionneur simulé demandé est indisponible.");

    public void Dispose()
    {
        foreach (SimulationDevice device in _devices.Values) device.StopOutputs();
        _devices.Clear();
        _disposed = true;
    }

    private sealed class SimulationDevice(ControlDevice descriptor)
    {
        internal ControlDevice Descriptor { get; } = descriptor;
        internal Dictionary<InputElementId, float> Values { get; } = descriptor.Inputs
            .ToDictionary(element => element.Id, element => element.Kind == InputKind.Axis ? element.Minimum : 0f);
        internal Dictionary<int, SimulatedForceFeedbackOutput> Outputs { get; } = descriptor.Actuators
            .ToDictionary(actuator => actuator.Code, _ => new SimulatedForceFeedbackOutput());

        internal void StopOutputs()
        {
            foreach (SimulatedForceFeedbackOutput output in Outputs.Values)
            {
                output.StopForce();
                output.Status = ForceFeedbackStatus.AcquisitionLost;
            }
        }
    }
}
