using RacingGame.Audio;

namespace EngineSound;

public enum Source { Synth, Loops, Reference }

/// <summary>État partagé entre l'interface (écriture) et le thread audio (lecture).</summary>
public sealed class Player
{
    private readonly object _gate = new();
    private EngineSynthCore? _synth;
    private LoopPlayer? _loops;
    private float[]? _reference;
    private int _referencePosition;
    private double _rpm = 2000, _load, _time, _synthGain = 1;
    private float[]? _popExt, _popInt, _pop;
    private int _popPosition;
    private readonly float[] _history = new float[SpectrumView.Size_];
    private int _historyPosition;

    public volatile Source Source = Source.Synth;
    public volatile bool Interior, Running, Mute;
    /// <summary>Échantillons demandés par la sortie audio depuis le démarrage.</summary>
    public long Rendered;
    public double TargetRpm = 2000, TargetLoad, Volume = 0.8, Redline = 8500;

    public void SetSynth(EnginePreset preset)
    {
        // Gain fixe mesuré à haut régime en charge, pour écouter à un niveau comparable aux boucles.
        var (ext, _, _) = LoopSet.RenderLoop(preset, preset.RedlineRpm * 0.8, 1, 1);
        double gain = 0.7 / Math.Max(1e-3, ext.Max(Math.Abs));
        lock (_gate) { _synth = new EngineSynthCore(preset.Spec, LoopSet.Rate, preset.IdleRpm, preset.RedlineRpm); _synthGain = gain; Redline = preset.RedlineRpm; }
    }

    public void Reconfigure() { lock (_gate) _synth?.Configure(); }

    public void SetLoops(LoopSet? set)
    {
        lock (_gate)
        {
            _loops = set is null ? null : new LoopPlayer(set);
            _popExt = set?.PopExt;
            _popInt = set?.PopInt;
        }
    }

    public bool HasLoops { get { lock (_gate) return _loops is not null; } }

    public void SetReference(float[] samples) { lock (_gate) { _reference = samples; _referencePosition = 0; } }

    public void Pop()
    {
        lock (_gate)
        {
            if (Source == Source.Synth) _synth?.Pop(0.9);
            else { _pop = Interior ? _popInt : _popExt; _popPosition = 0; }
        }
    }

    public float[] History()
    {
        lock (_gate)
        {
            float[] copy = new float[_history.Length];
            for (int i = 0; i < copy.Length; i++) copy[i] = _history[(_historyPosition + i) % _history.Length];
            return copy;
        }
    }

    public void Render(float[] buffer)
    {
        lock (_gate)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                _rpm += (TargetRpm - _rpm) * 0.0012;
                _load += (TargetLoad - _load) * 0.002;
                _time += 1.0 / LoopSet.Rate;
                float s = 0;
                if (Running)
                {
                    bool limiter = _rpm >= Redline * 0.998 && _load > 0.5 && _time * 14 % 1 < 0.5;
                    if (Source == Source.Synth && _synth is not null)
                    {
                        double ext = _synth.Step(_rpm, _load, limiter, out double inside);
                        s = (float)((Interior ? inside : ext) * _synthGain);
                    }
                    else if (Source == Source.Loops && _loops is not null)
                        s = _loops.Step(Interior, _rpm, _load) * (limiter ? 0.8f : 1f);
                    else if (Source == Source.Reference && _reference is { Length: > 0 })
                        s = _reference[_referencePosition = (_referencePosition + 1) % _reference.Length];
                }
                if (_pop is not null)
                {
                    s += _pop[_popPosition];
                    if (++_popPosition >= _pop.Length) _pop = null;
                }
                s *= (float)Volume;
                _history[_historyPosition] = s;
                _historyPosition = (_historyPosition + 1) % _history.Length;
                buffer[i] = Mute ? 0 : s;
            }
            Rendered += buffer.Length;
        }
    }
}
