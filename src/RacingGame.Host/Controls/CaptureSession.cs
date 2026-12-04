using RacingGame.Controls;

namespace RacingGame.Host;

internal enum CaptureEvent : byte { None, Listening, Settled, LevelsChanged, Disconnected }
internal enum MeasureResult : byte { NotReady, NextStep, Complete, Invalid }

/// <summary>
/// Machine d'états d'une capture (reprise de ControlsScreen.Capture.cs, sans type Godot) : repos de 0,55 s, écoute par
/// <see cref="InputCapture"/>, choix, mesure en 2 ou 3 points. Avancée par <see cref="Update"/> ; l'écriture du profil reste à <see cref="HostControls"/>.
/// </summary>
internal sealed class CaptureSession(InputKind kind)
{
    internal const double BaselineSeconds = 0.55, SettleSeconds = 0.32;
    private const int MeasureWindow = 9, MinimumMeasureSamples = 3;
    private const float LevelStep = 0.005f;

    private readonly Dictionary<(DeviceIdentity, InputKind, int), CaptureCandidate> _candidates = [];
    private readonly List<DeviceSample> _filtered = [];
    private readonly Queue<float> _raw = new();
    private readonly List<float> _sorted = [];
    private HashSet<DeviceIdentity>? _availableAtStart;
    private double _elapsed;
    private double? _firstMovement;

    public HostCapturePhase Phase { get; set; } = HostCapturePhase.Baseline;
    public InputKind Kind { get; } = kind;
    public InputCapture Capture { get; } = new(kind);
    public InputCapture? DigitalIdentification { get; init; }
    public ControlAction Action { get; init; }
    public string? ActionId { get; init; }
    public HostBindingSlot Slot { get; init; }
    public DeviceIdentity? DeviceToReplace { get; init; }
    public HashSet<DeviceIdentity>? Eligible { get; init; }
    public AxisCalibration? ExistingCalibration { get; init; }
    public bool IdentifiesDevice => DeviceToReplace is not null;
    public bool Steering => Action.Kind == ControlActionKind.Steering;
    public int MeasureSteps => Steering ? 3 : 2;
    public int MeasureStep => Measurements.Count;
    public ControlDevice? Device { get; set; }
    public InputElement? Element { get; set; }
    public List<float> Measurements { get; } = [];
    public CaptureCandidate[] Choices { get; private set; } = [];
    public float[] Levels { get; private set; } = [];

    /// <summary>Prépare la capture sur les périphériques présents (ou passe directement à la mesure si <see cref="Device"/> est posé).</summary>
    public void Begin(IReadOnlyList<DeviceSample> all)
    {
        if (Device is not null) { Phase = HostCapturePhase.Measure; return; }
        _elapsed = 0;
        _availableAtStart = Filter(all).Where(s => s.Device.IsAvailable).Select(s => s.Device.Identity).ToHashSet();
    }

    public CaptureEvent Update(IReadOnlyList<DeviceSample> all, double delta)
    {
        IReadOnlyList<DeviceSample> samples = Filter(all);
        if (Lost(samples)) return CaptureEvent.Disconnected;
        _elapsed += delta;
        switch (Phase)
        {
            case HostCapturePhase.Baseline:
                Capture.ObserveBaseline(samples);
                DigitalIdentification?.ObserveBaseline(samples);
                if (_elapsed < BaselineSeconds || !Capture.HasBaseline) return CaptureEvent.None;
                Capture.BeginCapture();
                DigitalIdentification?.BeginCapture();
                Phase = HostCapturePhase.Listen;
                return CaptureEvent.Listening;
            case HostCapturePhase.Listen:
                Observe(Capture.Observe(samples));
                if (DigitalIdentification is { } digital) Observe(digital.Observe(samples));
                return _firstMovement is { } onset && _elapsed - onset >= SettleSeconds ? CaptureEvent.Settled : CaptureEvent.None;
            case HostCapturePhase.Choose:
                bool changed = false;
                for (int i = 0; i < Choices.Length; i++)
                {
                    if (!TryRead(samples, Choices[i].Device, Choices[i].Element, out float raw)) continue;
                    float level = Normalize(Choices[i].Element, raw);
                    if (MathF.Abs(level - Levels[i]) < LevelStep) continue;
                    Levels[i] = level;
                    changed = true;
                }
                return changed ? CaptureEvent.LevelsChanged : CaptureEvent.None;
            case HostCapturePhase.Measure:
                if (!TryRead(samples, Device!, Element!, out float value)) return CaptureEvent.None;
                _raw.Enqueue(value);
                if (_raw.Count > MeasureWindow) _raw.Dequeue();
                return CaptureEvent.None;
        }
        return CaptureEvent.None;
    }

    /// <summary>Passe en phase Choose ; renvoie le candidat unique quand il est choisi d'office.</summary>
    public CaptureCandidate? Settle()
    {
        CaptureCandidate[] ordered = _candidates.Values.OrderByDescending(c => c.Activity).ToArray();
        if (IdentifiesDevice) ordered = ordered.DistinctBy(c => c.Device.Identity).ToArray();
        if (ordered.Length == 1 && !IdentifiesDevice) return ordered[0];
        Choices = ordered;
        Levels = ordered.Select(c => Normalize(c.Element, c.RawValue)).ToArray();
        Phase = HostCapturePhase.Choose;
        return null;
    }

    public void BeginMeasure(CaptureCandidate candidate)
    {
        Device = candidate.Device;
        Element = candidate.Element;
        StartStep();
    }

    public void StartStep()
    {
        Phase = HostCapturePhase.Measure;
        _raw.Clear();
    }

    public MeasureResult Confirm(out AxisCalibration? calibration, out string? error)
    {
        calibration = null;
        error = null;
        if (_raw.Count < MinimumMeasureSamples) return MeasureResult.NotReady;
        _sorted.Clear();
        _sorted.AddRange(_raw);
        _sorted.Sort();
        Measurements.Add(_sorted[_sorted.Count / 2]);
        if (Measurements.Count < MeasureSteps) { StartStep(); return MeasureResult.NextStep; }
        List<float> p = Measurements;
        AxisCalibration? e = ExistingCalibration;
        AxisCalibration built = Steering
            ? AxisCalibration.Steering(p[0], p[1], p[2], e?.StartDeadzone ?? 0f, e?.EndDeadzone ?? 0f, e?.Inverted ?? false)
            : AxisCalibration.Pedal(p[0], p[1], e?.StartDeadzone ?? 0.02f, e?.EndDeadzone ?? 0f);
        if (built.Validate(Element) is { } problem)
        {
            p.RemoveAt(p.Count - 1);
            StartStep();
            error = problem;
            return MeasureResult.Invalid;
        }
        calibration = built;
        return MeasureResult.Complete;
    }

    public static string ListenPrompt(bool identifying, InputKind kind, bool holdInHPattern) =>
        identifying ? "Bougez un axe ou appuyez sur un bouton du périphérique à utiliser."
        : kind == InputKind.Axis ? "Bougez uniquement l’axe voulu."
        : holdInHPattern ? "Placez le levier dans le cran indiqué ou appuyez sur la touche voulue."
        : "Appuyez sur une touche ou sur le bouton voulu.";

    public static string MeasurePrompt(bool steering, int step) => steering
        ? step switch
        {
            0 => "Braquez à fond à gauche dans la plage active.",
            1 => "Placez le volant au centre.",
            _ => "Braquez à fond à droite dans la plage active."
        }
        : step == 0 ? "Relâchez complètement la commande."
            : "Maintenez la course ou l’effort qui doit correspondre à 100 % en jeu.";

    private IReadOnlyList<DeviceSample> Filter(IReadOnlyList<DeviceSample> all)
    {
        if (Eligible is not { } eligible) return all;
        _filtered.Clear();
        for (int i = 0; i < all.Count; i++)
            if (eligible.Contains(all[i].Device.Identity)) _filtered.Add(all[i]);
        return _filtered;
    }

    private bool Lost(IReadOnlyList<DeviceSample> samples)
    {
        if (Device is { } selected && !Present(samples, selected.Identity)) return true;
        if (Phase is HostCapturePhase.Baseline or HostCapturePhase.Listen or HostCapturePhase.Choose && _availableAtStart is { } start)
            foreach (DeviceIdentity identity in start)
                if (!Present(samples, identity)) return true;
        return false;
    }

    private static bool Present(IReadOnlyList<DeviceSample> samples, DeviceIdentity identity)
    {
        for (int i = 0; i < samples.Count; i++)
            if (samples[i].Device.IsAvailable && samples[i].Device.Identity == identity) return true;
        return false;
    }

    private void Observe(IReadOnlyList<CaptureCandidate> candidates)
    {
        foreach (CaptureCandidate candidate in candidates)
        {
            if (candidate.Element.Kind == InputKind.Key && candidate.Element.Code == HostKeys.Escape) continue;
            var key = (candidate.Device.Identity, candidate.Element.Kind, candidate.Element.Code);
            if (_candidates.TryGetValue(key, out CaptureCandidate? previous) && previous.Activity >= candidate.Activity) continue;
            _candidates[key] = candidate;
            _firstMovement ??= _elapsed;
        }
    }

    private static bool TryRead(IReadOnlyList<DeviceSample> samples, ControlDevice device, InputElement element, out float raw)
    {
        for (int i = 0; i < samples.Count; i++)
            if (samples[i].Device.Identity == device.Identity && samples[i].TryRead(element.Kind, element.Code, out raw)) return true;
        raw = 0;
        return false;
    }

    private static float Normalize(InputElement element, float value) => element.Kind == InputKind.Axis
        ? element.Span > 0 ? Math.Clamp((float)((value - element.Minimum) / element.Span), 0f, 1f) : 0f
        : value > 0 ? 1f : 0f;
}
