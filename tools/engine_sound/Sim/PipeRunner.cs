using System.Numerics;
using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>
/// Fait avancer <see cref="PipeEngine"/> et son conducteur sur le thread audio, au rythme de la page d'origine : le conducteur agit
/// 60 fois par seconde sur l'état publié toutes les quatre tranches.
/// </summary>
public sealed class PipeRunner
{
    private const int StateBlocks = 4;
    private readonly PipeEngine _engine;
    private readonly PipeDriver _driver;
    private readonly float[] _left = new float[PipeEngine.BlockSize], _right = new float[PipeEngine.BlockSize];
    private int _read = PipeEngine.BlockSize, _blocks, _pops;
    private double _frame;
    private PipeEngineState _state;
    private Vector3 _before, _heading = Vector3.UnitX;

    public PipeRunner(PipeEngineSpec spec)
    {
        Spec = spec;
        _engine = new PipeEngine(spec, LoopSet.Rate);
        _driver = new PipeDriver(spec);
        _state = _engine.TakeState();
    }

    public PipeEngineSpec Spec { get; }

    public void Apply()
    {
        _engine.SetSpec(Spec);
        _driver.Use(Spec);
    }

    public void ToggleEngine() => _driver.ToggleEngine(in _state);
    public void Shift(int direction) => _driver.Shift(direction, in _state);
    public void ToggleLaunch() => _driver.ToggleLaunch(in _state);
    public void Pop() => _engine.Pop(.9);
    public bool Launching => _driver.Launching;

    /// <summary>Vitesse de glissement des roues motrices, en m/s ; nulle tant qu'elles accrochent.</summary>
    public double SpinMps => _state.Wheelspin && _state.Gear > 0 ? Math.Abs(_state.SlipRpm) * Math.PI / 30 / (Spec.Gears[_state.Gear - 1] * Spec.FinalDrive) * Spec.WheelRadius : 0;

    /// <summary>Place de la voiture sur la piste et sens de la marche, vus du micro posé au bord.</summary>
    public (Vector3 At, Vector3 Heading) Place
    {
        get
        {
            Vector3 at = new((float)_state.CarX, (float)_state.CarY, 0), heading = at == _before ? _heading : Vector3.Normalize(at - _before);
            if ((at - _before).Length() > 20) heading = _heading;
            (_before, _heading) = (at, heading);
            return (at, heading);
        }
    }

    public void Render(float[] buffer, DriverInput input, double volume)
    {
        for (int i = 0; i < buffer.Length; i += 2)
        {
            if (_read == PipeEngine.BlockSize) Block(input);
            buffer[i] = (float)(_left[_read] * volume);
            buffer[i + 1] = (float)(_right[_read++] * volume);
        }
    }

    private void Block(DriverInput input)
    {
        _read = 0;
        _frame += (double)PipeEngine.BlockSize / LoopSet.Rate;
        if (_frame >= PipeDriver.Frame)
        {
            _frame -= PipeDriver.Frame;
            _engine.SetControls(_driver.Update(input, in _state, PipeDriver.Frame));
        }
        _engine.Process(_left, _right);
        if (++_blocks % StateBlocks != 0) return;
        _state = _engine.TakeState();
        _pops += _state.Pops;
    }

    public SimulatorState State(double peak)
    {
        PipeEngineState s = _state;
        double dy = PipeEngine.MicDistance - s.CarY, distance = Spec.Scene == PipeScene.Onboard ? 0 : Math.Sqrt(s.CarX * s.CarX + dy * dy);
        return new(s.Rpm, s.Speed, s.Gear, _driver.Throttle, _driver.Brake, 1 - s.Clutch, s.Load, s.Cut, s.Running, distance, peak, s.Boost, s.ValveOpen ? 1 : 0, s.Traction, _pops,
            s.ShaftTorqueNm / 600, s.Gear > 0 ? s.SlipRpm : 0, s.ClutchStuck);
    }
}
