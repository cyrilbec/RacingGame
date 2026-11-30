namespace RacingGame.Physics.Dashboard;

/// <summary>Resolved state of one LED. <see cref="Intensity"/> already holds the configured lit or unlit level.</summary>
public struct LedState
{
    public bool Lit;
    public float R, G, B;
    public float Intensity;
}

/// <summary>
/// Pure dashboard logic: signals and real time in, state of every LED out. No Godot dependency and no allocation
/// per update. Blinking follows the time argument, never the number of calls.
/// </summary>
public sealed class DashboardLightsEngine
{
    private const double InactiveTime = double.NegativeInfinity;
    private readonly DashboardLightsConfiguration _config;
    private readonly int _master;
    private readonly string[] _nodes;
    private readonly Element[] _elements;
    private readonly LedState[] _states;
    private readonly int[] _priority;
    private readonly DashboardColor[] _testColors;
    private readonly bool[] _hasTestColor;
    private readonly float _testDuration;
    private double _testStart = InactiveTime;
    private bool _masterWasOn;

    public DashboardLightsEngine(DashboardLightsConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        _config = config;
        _master = DashboardSignal.IndexOf(config.MasterSignal);
        List<string> nodes = [];
        int NodeIndex(string path)
        {
            int index = nodes.IndexOf(path);
            if (index < 0) { nodes.Add(path); index = nodes.Count - 1; }
            return index;
        }

        List<Element> elements = [];
        List<(int Node, DashboardColor Color)> testColors = [];
        foreach (DashboardElementConfiguration source in config.Elements)
        {
            if (source.Type == DashboardElementKind.StartupTest)
            {
                _testDuration = source.DurationSeconds;
                continue;
            }
            Element element = Element.Create(source, NodeIndex);
            elements.Add(element);
            for (int i = 0; i < element.Nodes.Length; i++)
                testColors.Add((element.Nodes[i], element.ColorOf(i)));
            if (element.Kind == ElementKind.CenterBar)
                for (int i = 0; i < element.LossNodes.Length; i++)
                    testColors.Add((element.LossNodes[i], element.LossColor));
            if (element.Kind == ElementKind.CenterBar)
                for (int i = 0; i < element.GainNodes.Length; i++)
                    testColors.Add((element.GainNodes[i], element.GainColor));
        }

        _nodes = [.. nodes];
        _elements = [.. elements];
        _states = new LedState[_nodes.Length];
        _priority = new int[_nodes.Length];
        _testColors = new DashboardColor[_nodes.Length];
        _hasTestColor = new bool[_nodes.Length];
        foreach ((int node, DashboardColor color) in testColors)
            if (!_hasTestColor[node]) { _testColors[node] = color; _hasTestColor[node] = true; }
    }

    /// <summary>Model node paths, one per LED, in first-use order. LED <c>i</c> of <see cref="Update"/> is <c>Nodes[i]</c>.</summary>
    public IReadOnlyList<string> Nodes => _nodes;

    public ReadOnlySpan<LedState> States => _states;

    /// <summary>Clears every hold and the startup test, as for a new attempt.</summary>
    public void Reset()
    {
        _testStart = InactiveTime;
        _masterWasOn = false;
        foreach (Element element in _elements) element.Reset();
        Array.Clear(_states);
    }

    /// <summary>Signals as a value per index and an availability mask (bit i = signal i), as published to a client.</summary>
    public ReadOnlySpan<LedState> Update(ReadOnlySpan<float> values, ulong availableMask, double timeSeconds)
    {
        DashboardSignals signals = default;
        for (int i = 0; i < DashboardSignal.Count && i < values.Length; i++)
            if ((availableMask & (1UL << i)) != 0) signals.Set(i, values[i]);
        return Update(in signals, timeSeconds);
    }

    public ReadOnlySpan<LedState> Update(scoped in DashboardSignals signals, double timeSeconds)
    {
        bool masterOn = signals.TryGet(_master, out float master) && master > 0.5f;
        for (int i = 0; i < _states.Length; i++)
        {
            _states[i] = default;
            _priority[i] = int.MinValue;
        }

        if (!masterOn)
        {
            _masterWasOn = false;
            _testStart = InactiveTime;
            foreach (Element element in _elements) element.Reset();
            ApplyIntensity();
            return _states;
        }

        if (!_masterWasOn && _testDuration > 0f) _testStart = timeSeconds;
        _masterWasOn = true;

        foreach (Element element in _elements)
            element.Evaluate(in signals, timeSeconds, this);

        double testAge = timeSeconds - _testStart;
        if (_testDuration > 0f && testAge >= 0d && testAge < _testDuration)
            ApplyStartupTest((float)(testAge / _testDuration));
        ApplyIntensity();
        return _states;
    }

    private void ApplyStartupTest(float progress)
    {
        // First half: every LED on. Second half: the LEDs go out one after the other, in node order.
        int count = _states.Length;
        for (int i = 0; i < count; i++)
        {
            bool lit = progress < 0.5f || (progress - 0.5f) * 2f < (float)(i + 1) / count;
            lit &= _hasTestColor[i];
            _states[i] = lit
                ? new LedState { Lit = true, R = _testColors[i].R, G = _testColors[i].G, B = _testColors[i].B }
                : default;
        }
    }

    private void ApplyIntensity()
    {
        for (int i = 0; i < _states.Length; i++)
        {
            if (!_states[i].Lit && _config.OffIntensity > 0f && _hasTestColor[i])
            {
                // An unlit LED may keep a faint glow of its own color.
                _states[i].R = _testColors[i].R;
                _states[i].G = _testColors[i].G;
                _states[i].B = _testColors[i].B;
            }
            _states[i].Intensity = _states[i].Lit ? _config.OnIntensity : _config.OffIntensity;
        }
    }

    private void Offer(int node, int priority, DashboardColor color)
    {
        if (priority < _priority[node]) return;
        _priority[node] = priority;
        _states[node] = new LedState { Lit = true, R = color.R, G = color.G, B = color.B };
    }

    private enum ElementKind { SegmentBar, CenterBar, Indicator }

    private sealed class Element
    {
        public ElementKind Kind;
        public int[] Nodes = [];
        public int[] GainNodes = [];
        public int[] LossNodes = [];
        public int Signal = -1, RelativeTo = -1, BlinkSignal = -1, FastSignal = -1, GearSignal = -1;
        public float[] Thresholds = [];
        public Dictionary<int, float[]>? GearThresholds;
        public float Hysteresis, FrequencyHz, FastFrequencyHz, MinHold, Threshold, Scale, Deadband;
        public float? BlinkOffset;
        public bool Blink, Reverse;
        public string Compare = "true";
        public int Priority;
        public DashboardColor Color = DashboardColor.White, GainColor, LossColor;
        public DashboardColor[] Colors = [];
        private bool[] _lit = [];
        private double _lastActive = InactiveTime;

        public static Element Create(DashboardElementConfiguration source, Func<string, int> nodeIndex)
        {
            Element element = new()
            {
                Signal = DashboardSignal.IndexOf(source.Signal!),
                Priority = source.Priority,
                FrequencyHz = source.FrequencyHz,
                FastFrequencyHz = source.FastFrequencyHz
            };
            switch (source.Type)
            {
                case DashboardElementKind.SegmentBar:
                    element.Kind = ElementKind.SegmentBar;
                    element.Nodes = [.. source.Nodes!.Select(nodeIndex)];
                    element.Thresholds = source.Thresholds!;
                    element.Hysteresis = source.Hysteresis;
                    element.Reverse = source.FillOrder == "reverse";
                    element.BlinkOffset = source.BlinkOffset;
                    element.RelativeTo = source.RelativeTo is null ? -1 : DashboardSignal.IndexOf(source.RelativeTo);
                    element.BlinkSignal = source.BlinkSignal is null ? -1 : DashboardSignal.IndexOf(source.BlinkSignal);
                    element.GearSignal = DashboardSignal.IndexOf(DashboardSignal.Gear);
                    if (source.GearThresholds is { Count: > 0 })
                        element.GearThresholds = source.GearThresholds.ToDictionary(pair => int.Parse(pair.Key), pair => pair.Value);
                    element.Colors = BuildColors(source.Colors, element.Nodes.Length);
                    element._lit = new bool[element.Nodes.Length];
                    break;
                case DashboardElementKind.CenterBar:
                    element.Kind = ElementKind.CenterBar;
                    element.GainNodes = [.. source.GainNodes!.Select(nodeIndex)];
                    element.LossNodes = [.. source.LossNodes!.Select(nodeIndex)];
                    element.Scale = source.Scale;
                    element.Deadband = source.Deadband;
                    element.GainColor = Parse(source.GainColor, new DashboardColor(0.1f, 1f, 0.15f));
                    element.LossColor = Parse(source.LossColor, new DashboardColor(1f, 0.08f, 0.04f));
                    break;
                default:
                    element.Kind = ElementKind.Indicator;
                    element.Nodes = [.. source.Nodes!.Select(nodeIndex)];
                    element.Compare = source.Compare;
                    element.Threshold = source.Threshold;
                    element.Blink = source.Mode == "blink";
                    element.MinHold = source.MinHoldSeconds;
                    element.Color = Parse(source.Color, DashboardColor.White);
                    element.FastSignal = source.FastSignal is null ? -1 : DashboardSignal.IndexOf(source.FastSignal);
                    break;
            }
            return element;
        }

        public DashboardColor ColorOf(int position) => Kind == ElementKind.SegmentBar ? Colors[position] : Color;

        public void Reset()
        {
            Array.Clear(_lit);
            _lastActive = InactiveTime;
        }

        public void Evaluate(in DashboardSignals signals, double time, DashboardLightsEngine engine)
        {
            switch (Kind)
            {
                case ElementKind.SegmentBar: EvaluateSegmentBar(in signals, time, engine); break;
                case ElementKind.CenterBar: EvaluateCenterBar(in signals, engine); break;
                default: EvaluateIndicator(in signals, time, engine); break;
            }
        }

        private void EvaluateSegmentBar(in DashboardSignals signals, double time, DashboardLightsEngine engine)
        {
            float reference = 0f;
            if (!signals.TryGet(Signal, out float value) ||
                RelativeTo >= 0 && !signals.TryGet(RelativeTo, out reference))
            {
                Array.Clear(_lit);
                return;
            }

            float[] thresholds = Thresholds;
            if (GearThresholds is not null && signals.TryGet(GearSignal, out float gear) &&
                GearThresholds.TryGetValue((int)MathF.Round(gear), out float[]? perGear))
                thresholds = perGear;

            for (int i = 0; i < _lit.Length; i++)
            {
                float threshold = reference + thresholds[i];
                _lit[i] = _lit[i] ? value >= threshold - Hysteresis : value >= threshold;
            }

            bool blinking = BlinkSignal >= 0 && signals.TryGet(BlinkSignal, out float blinkValue) && blinkValue > 0.5f ||
                BlinkOffset is { } offset && value >= reference + offset;
            if (blinking && !Phase(time, FrequencyHz)) return;
            for (int i = 0; i < _lit.Length; i++)
            {
                if (!blinking && !_lit[i]) continue;
                int position = Reverse ? _lit.Length - 1 - i : i;
                engine.Offer(Nodes[position], Priority, Colors[position]);
            }
        }

        private void EvaluateCenterBar(in DashboardSignals signals, DashboardLightsEngine engine)
        {
            if (!signals.TryGet(Signal, out float value)) return;
            int[] side = value > 0f ? LossNodes : GainNodes;
            DashboardColor color = value > 0f ? LossColor : GainColor;
            float magnitude = MathF.Abs(value);
            for (int i = 0; i < side.Length; i++)
                if (magnitude > Deadband + (Scale - Deadband) * i / side.Length)
                    engine.Offer(side[i], Priority, color);
        }

        private void EvaluateIndicator(in DashboardSignals signals, double time, DashboardLightsEngine engine)
        {
            bool active = signals.TryGet(Signal, out float value) && Compare switch
            {
                "above" => value > Threshold,
                "below" => value < Threshold,
                "equal" => MathF.Abs(value - Threshold) < 0.5f,
                _ => value > 0.5f
            };
            if (active) _lastActive = time;
            if (!(time - _lastActive <= MinHold && _lastActive != InactiveTime)) return;

            bool fast = FastSignal >= 0 && signals.TryGet(FastSignal, out float fastValue) && fastValue > 0.5f;
            if ((Blink || fast) && !Phase(time, fast ? FastFrequencyHz : FrequencyHz)) return;
            foreach (int node in Nodes) engine.Offer(node, Priority, Color);
        }

        private static bool Phase(double time, float hertz)
        {
            double cycle = time * hertz;
            return cycle - Math.Floor(cycle) < 0.5d;
        }

        private static DashboardColor Parse(string? text, DashboardColor fallback) =>
            DashboardColor.TryParse(text, out DashboardColor color) ? color : fallback;

        private static DashboardColor[] BuildColors(List<string>? configured, int count)
        {
            DashboardColor[] colors = new DashboardColor[count];
            for (int i = 0; i < count; i++)
            {
                if (configured is { Count: > 0 })
                {
                    colors[i] = Parse(configured[Math.Min(i, configured.Count - 1)], DashboardColor.White);
                    continue;
                }
                float position = count == 1 ? 1f : (float)i / (count - 1);
                colors[i] = position < 0.4f ? new DashboardColor(0.05f, 1f, 0.1f)
                    : position < 0.78f ? new DashboardColor(1f, 0.62f, 0.02f)
                    : new DashboardColor(1f, 0.05f, 0.03f);
            }
            return colors;
        }
    }
}
