using RacingGame.ForceFeedback;

namespace RacingGame.Controls;

public enum InputKind { Axis, Button, Key }

public sealed record DeviceIdentity(
    string Backend, string InstanceId, string ProductId, string Name,
    string? PersistentId = null, string? ProductName = null)
{
    public const string KeyboardBackend = "keyboard";
    public const string DirectInputBackend = "directinput";

    public bool ReferencesSameDevice(DeviceIdentity other)
    {
        if (!Same(Backend, other.Backend)) return false;
        if (!string.IsNullOrWhiteSpace(PersistentId) && !string.IsNullOrWhiteSpace(other.PersistentId))
            return Same(PersistentId, other.PersistentId);
        return Same(InstanceId, other.InstanceId);
    }

    internal static bool Same(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}

public readonly record struct InputElementId(InputKind Kind, int Code);

public sealed record InputElement(InputKind Kind, int Code, string Name, float Minimum = 0, float Maximum = 65535)
{
    public InputElementId Id => new(Kind, Code);
    public double Span => (double)Maximum - Minimum;
}

public sealed record FfbActuator(int Code, string Name);

public sealed record ControlDevice(
    DeviceIdentity Identity, IReadOnlyList<InputElement> Inputs, IReadOnlyList<FfbActuator> Actuators,
    bool IsAvailable = true);

public sealed record DeviceSample(ControlDevice Device, IReadOnlyDictionary<InputElementId, float> Values)
{
    public bool TryRead(InputKind kind, int code, out float value)
    {
        value = 0f;
        return Device.IsAvailable && Values.TryGetValue(new InputElementId(kind, code), out value) && float.IsFinite(value);
    }
}

/// <summary>Publishes raw device samples. The owner serializes access and owns the backend lifetime.</summary>
public interface IControlBackend : IDisposable
{
    string Id { get; }
    IReadOnlyList<DeviceSample> ReadDevices();
}

/// <summary>An optional capability, sharing the backend's acquired device and resource owner.</summary>
public interface IForceFeedbackBackend
{
    IForceFeedbackOutput CreateOutput(DeviceIdentity device, int actuatorCode);
}

public enum DeviceMatchStatus { Exact, Missing, NeedsConfirmation }

public sealed record DeviceMatch(DeviceMatchStatus Status, ControlDevice? Device, IReadOnlyList<ControlDevice> Candidates);

public static class DeviceMatcher
{
    public static DeviceMatch Resolve(DeviceIdentity stored, IEnumerable<ControlDevice> devices)
    {
        ControlDevice[] available = devices
            .Where(device => DeviceIdentity.Same(device.Identity.Backend, stored.Backend))
            .ToArray();

        if (!string.IsNullOrWhiteSpace(stored.PersistentId))
        {
            ControlDevice[] persistent = available
                .Where(device => DeviceIdentity.Same(device.Identity.PersistentId, stored.PersistentId)).ToArray();
            if (persistent.Length != 0) return Match(persistent, oneIsCertain: true);
        }

        ControlDevice[] exact = available.Where(device =>
            DeviceIdentity.Same(device.Identity.InstanceId, stored.InstanceId) &&
            (string.IsNullOrWhiteSpace(stored.PersistentId) || string.IsNullOrWhiteSpace(device.Identity.PersistentId)) &&
            (string.IsNullOrWhiteSpace(stored.ProductId) || string.IsNullOrWhiteSpace(device.Identity.ProductId) ||
                DeviceIdentity.Same(device.Identity.ProductId, stored.ProductId))).ToArray();
        if (exact.Length != 0) return Match(exact, oneIsCertain: true);

        ControlDevice[] candidates = available.Where(device =>
            (!string.IsNullOrWhiteSpace(stored.ProductId) && DeviceIdentity.Same(device.Identity.ProductId, stored.ProductId)) ||
            (!string.IsNullOrWhiteSpace(stored.Name) && DeviceIdentity.Same(device.Identity.Name, stored.Name))).ToArray();
        return Match(candidates, oneIsCertain: false);
    }

    /// <summary>
    /// Même sélection que <see cref="Resolve"/> quand le résultat est <see cref="DeviceMatchStatus.Exact"/>, sans allocation :
    /// l'échantillon de l'unique appareil reconnu, sinon <c>null</c> (absent ou à confirmer).
    /// </summary>
    internal static DeviceSample? ResolveExact(DeviceIdentity stored, IReadOnlyList<DeviceSample> samples)
    {
        int count = samples.Count;
        bool hasPersistent = !string.IsNullOrWhiteSpace(stored.PersistentId);
        if (hasPersistent)
        {
            DeviceSample? found = null;
            int matches = 0;
            for (int i = 0; i < count; i++)
            {
                DeviceSample sample = samples[i];
                DeviceIdentity identity = sample.Device.Identity;
                if (!DeviceIdentity.Same(identity.Backend, stored.Backend) ||
                    !DeviceIdentity.Same(identity.PersistentId, stored.PersistentId)) continue;
                if (matches++ == 0) found = sample;
            }
            if (matches != 0) return matches == 1 ? found : null;
        }

        DeviceSample? exact = null;
        int exactCount = 0;
        for (int i = 0; i < count; i++)
        {
            DeviceSample sample = samples[i];
            DeviceIdentity identity = sample.Device.Identity;
            if (!DeviceIdentity.Same(identity.Backend, stored.Backend) ||
                !DeviceIdentity.Same(identity.InstanceId, stored.InstanceId) ||
                !(!hasPersistent || string.IsNullOrWhiteSpace(identity.PersistentId)) ||
                !(string.IsNullOrWhiteSpace(stored.ProductId) || string.IsNullOrWhiteSpace(identity.ProductId) ||
                    DeviceIdentity.Same(identity.ProductId, stored.ProductId))) continue;
            if (exactCount++ == 0) exact = sample;
        }
        return exactCount == 1 ? exact : null;
    }

    private static DeviceMatch Match(ControlDevice[] candidates, bool oneIsCertain) => candidates.Length switch
    {
        0 => new(DeviceMatchStatus.Missing, null, candidates),
        1 when oneIsCertain => new(DeviceMatchStatus.Exact, candidates[0], candidates),
        _ => new(DeviceMatchStatus.NeedsConfirmation, null, candidates)
    };

    private static bool Contains(string? value, string selector) =>
        !string.IsNullOrWhiteSpace(selector) && value?.Contains(selector, StringComparison.OrdinalIgnoreCase) == true;
}
