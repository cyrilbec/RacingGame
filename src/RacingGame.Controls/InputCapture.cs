namespace RacingGame.Controls;

public sealed record CaptureCandidate(ControlDevice Device, InputElement Element, float RawValue, float Activity, float RestValue);

/// <summary>Collects consecutive rest samples, then retains noticeable motion until the caller ends capture.</summary>
public sealed class InputCapture(InputKind kind)
{
    public const int MinimumBaselineSamples = 3;
    private const double MovementFraction = 0.02d;
    private const double NoiseMultiplier = 4d;
    private readonly Dictionary<Source, RestSample> _baseline = [];
    private readonly HashSet<Source> _heldAtStart = [];
    private readonly HashSet<string> _knownKeyboards = [];
    private readonly Dictionary<Source, CaptureCandidate> _candidates = [];
    private int _baselineSamples;
    private bool _capturing;

    public bool IsCapturing => _capturing;
    public bool HasBaseline => _baselineSamples >= MinimumBaselineSamples;

    public void ObserveBaseline(IReadOnlyList<DeviceSample> samples)
    {
        if (_capturing) throw new InvalidOperationException("La capture a déjà commencé.");
        _baselineSamples++;
        foreach (DeviceSample sample in samples)
        {
            if (!sample.Device.IsAvailable) continue;
            if (DeviceIdentity.Same(sample.Device.Identity.Backend, DeviceIdentity.KeyboardBackend))
                _knownKeyboards.Add(sample.Device.Identity.InstanceId);
            foreach (InputElement element in sample.Device.Inputs)
            {
                if (!Accepts(element.Kind) || !sample.TryRead(element.Kind, element.Code, out float raw)) continue;
                Source source = new(sample.Device.Identity, element.Id);
                _baseline[source] = _baseline.TryGetValue(source, out RestSample rest)
                    ? rest.Add(raw)
                    : new RestSample(1, raw, raw, raw, raw);
            }
        }
    }

    public bool BeginCapture()
    {
        if (_capturing || !HasBaseline) return false;
        foreach ((Source source, RestSample rest) in _baseline)
            if (source.Element.Kind != InputKind.Axis && rest.Last > 0.5f)
                _heldAtStart.Add(source);
        _capturing = true;
        return true;
    }

    public IReadOnlyList<CaptureCandidate> Observe(IReadOnlyList<DeviceSample> samples)
    {
        if (!_capturing) return [];
        var present = new HashSet<Source>();
        foreach (DeviceSample sample in samples)
        {
            if (!sample.Device.IsAvailable) continue;
            foreach (InputElement element in sample.Device.Inputs)
            {
                if (!Accepts(element.Kind) || !sample.TryRead(element.Kind, element.Code, out float raw)) continue;
                Source source = new(sample.Device.Identity, element.Id);
                present.Add(source);
                bool hasBaseline = _baseline.TryGetValue(source, out RestSample rest);
                if (element.Kind == InputKind.Axis)
                {
                    if (!hasBaseline || rest.Count < MinimumBaselineSamples || element.Span <= 0d) continue;
                    double difference = Math.Abs(raw - rest.Average);
                    double threshold = Math.Max(element.Span * MovementFraction, rest.Noise * NoiseMultiplier);
                    if (difference >= threshold)
                        Record(source, sample.Device, element, raw, (float)(difference / element.Span), (float)rest.Average);
                    else if (_candidates.TryGetValue(source, out CaptureCandidate? candidate))
                        _candidates[source] = candidate with { RawValue = raw };
                    continue;
                }

                // A keyboard can expose a descriptor only when a previously unseen key is pressed.
                if (!hasBaseline && (element.Kind != InputKind.Key || !_knownKeyboards.Contains(source.Device.InstanceId)))
                    continue;
                if (raw <= 0.5f)
                {
                    _heldAtStart.Remove(source);
                    if (_candidates.TryGetValue(source, out CaptureCandidate? candidate))
                        _candidates[source] = candidate with { RawValue = raw };
                }
                else if (!_heldAtStart.Contains(source))
                    Record(source, sample.Device, element, raw, 1f, 0f);
            }
        }

        foreach (Source source in _candidates.Keys.Where(source => !present.Contains(source)).ToArray())
            _candidates.Remove(source);

        return _candidates.Values.OrderByDescending(candidate => candidate.Activity)
            .ThenBy(candidate => candidate.Device.Identity.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.Device.Identity.InstanceId, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Element.Code).ToArray();
    }

    public void Reset()
    {
        _capturing = false;
        _baselineSamples = 0;
        _baseline.Clear();
        _heldAtStart.Clear();
        _knownKeyboards.Clear();
        _candidates.Clear();
    }

    private void Record(Source source, ControlDevice device, InputElement element, float raw, float activity, float rest)
    {
        float peak = _candidates.TryGetValue(source, out CaptureCandidate? previous)
            ? Math.Max(activity, previous.Activity) : activity;
        _candidates[source] = new(device, element, raw, Math.Clamp(peak, 0f, 1f), rest);
    }

    private bool Accepts(InputKind input) => kind == input || kind == InputKind.Button && input == InputKind.Key;

    private readonly record struct Source(DeviceIdentity Device, InputElementId Element);

    private readonly record struct RestSample(int Count, double Sum, float Min, float Max, float Last)
    {
        internal double Average => Sum / Count;
        internal double Noise => (double)Max - Min;

        internal RestSample Add(float raw) => new(Count + 1, Sum + raw, Math.Min(raw, Min), Math.Max(raw, Max), raw);
    }
}
