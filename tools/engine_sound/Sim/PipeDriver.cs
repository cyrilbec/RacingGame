using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>
/// Le conducteur de keir.is/revving (@probabletrain, transposé avec l'accord de l'auteur) : pédales progressives, démarreur et envolée,
/// embrayage automatique, coup de gaz au rétrogradage et départ assisté. Appelé une fois par image, comme sur la page.
/// </summary>
public sealed class PipeDriver
{
    /// <summary>Durée d'une image, en secondes.</summary>
    public const double Frame = 1 / 60.0;

    private PipeEngineSpec _spec;
    private PipeControls _hand = new() { Clutch = 1, Ignition = true };
    private double _foot, _brake, _clutchTarget = 1, _autoClutch = 1, _shiftTimer, _startTimer, _flareTimer, _engage;
    private double _launchRpm, _launchBefore, _launchTime, _launchLock, _autoHold;
    private bool _shifting, _blipping, _armed, _going;

    public PipeDriver(PipeEngineSpec spec)
    {
        _spec = spec;
        _engage = spec.EngageSeconds;
    }

    public int Gear => _hand.Gear;
    public double Throttle { get; private set; }
    public double Brake => _brake;
    /// <summary>Départ assisté armé ou en cours.</summary>
    public bool Launching => _armed;
    private double FlareRpm => _spec.StartFlareRpm >= 0 ? _spec.StartFlareRpm : Math.Max(1500, 2.1 * _spec.IdleRpm);

    /// <summary>Le nombre de rapports ou les régimes ont pu changer.</summary>
    public void Use(PipeEngineSpec spec)
    {
        _spec = spec;
        _hand.Gear = Math.Min(_hand.Gear, spec.Gears.Length);
    }

    public void ToggleEngine(in PipeEngineState state)
    {
        if (state.Running && _hand.Ignition) _hand.Ignition = false;
        else (_hand.Ignition, _startTimer) = (true, 3);
    }

    public void ToggleLaunch(in PipeEngineState state)
    {
        if (_armed) (_armed, _going, _hand.LaunchRpm) = (false, false, 0);
        else if (state.Speed <= 1 && state.Running && _spec.LaunchRpm > 0)
        {
            (_armed, _going) = (true, false);
            if (_hand.Gear == 0) _hand.Gear = 1;
        }
    }

    private double RoadRpm(double speed, int gear) => gear == 0 ? 0 : speed / _spec.WheelRadius * _spec.Gears[gear - 1] * _spec.FinalDrive * 60 / (2 * Math.PI);

    /// <summary>Change de rapport ; refuse un rétrogradage qui dépasserait le régime maximal.</summary>
    public bool Shift(int direction, in PipeEngineState state)
    {
        int wanted = Math.Clamp(_hand.Gear + direction, 0, _spec.Gears.Length);
        if (wanted == _hand.Gear || direction < 0 && wanted > 0 && RoadRpm(state.Speed, wanted) > 1.02 * _spec.RedlineRpm) return false;
        bool moving = state.Speed > 1;
        _hand.Gear = wanted;
        _blipping = direction < 0 && wanted > 0 && moving;
        _shiftTimer = _blipping ? .7 : _spec.ShiftSeconds;
        _engage = moving ? Math.Min(.18, _spec.EngageSeconds) : _spec.EngageSeconds;
        _shifting = moving;
        return true;
    }

    /// <summary>Une image : lit les commandes et l'état publié, rend ce qui part au moteur.</summary>
    public PipeControls Update(DriverInput input, in PipeEngineState state, double dt)
    {
        PipeEngineSpec p = _spec;
        double pedal = input.Throttle ? 1 : Math.Clamp(Math.Max(input.Pedal, input.PadThrottle), 0, 1), stop = input.Brake ? 1 : input.PadBrake;
        _foot = pedal > _foot ? Math.Min(pedal, _foot + dt / .18) : Math.Max(pedal, _foot - dt / .2);
        _brake += Math.Clamp(stop - _brake, -dt / .15, dt / .15);
        if (input.AutoGearbox) ChooseGear(in state, dt);

        if (_startTimer > 0)
        {
            _startTimer -= dt;
            _hand.Starter = true;
            if (state.Running) (_startTimer, _flareTimer) = (0, FlareRpm > 0 ? .6 : 0);
            if (_startTimer <= 0) _hand.Starter = false;
        }
        if (_flareTimer > 0)
        {
            _flareTimer -= dt;
            if (state.Rpm > FlareRpm) _flareTimer = 0;
        }
        if (_armed) Launch(in state, dt);

        double clutch = _armed && !_going ? 0 : 1, blip = 0;
        if (_shiftTimer > 0)
        {
            _shiftTimer -= dt;
            clutch = 0;
            if (_blipping && _hand.Gear > 0)
            {
                double road = RoadRpm(state.Speed, _hand.Gear);
                if (road >= p.RedlineRpm) _blipping = false;
                else
                {
                    blip = Math.Clamp((1.02 * road - state.Rpm) / 800 + .15, 0, 1);
                    if (Math.Abs(state.Rpm - road) < .03 * road) (_shiftTimer, _engage) = (0, Math.Min(.12, p.EngageSeconds));
                }
            }
        }
        if (_going)
        {
            clutch = Math.Min(clutch, _autoClutch);
            _clutchTarget = _autoClutch;
        }
        else if (_hand.Gear > 0)
        {
            double from = 1.25 * p.IdleRpm, t = Math.Clamp((Math.Max(state.Rpm, RoadRpm(state.Speed, _hand.Gear)) - from) / (.25 * (p.RedlineRpm - from)), 0, 1);
            _clutchTarget = t * t * (3 - 2 * t);
            _autoClutch += Math.Max(-dt / .05, Math.Min(dt / _engage, _clutchTarget - _autoClutch));
            clutch = Math.Min(clutch, _autoClutch);
        }
        else _autoClutch = clutch;
        if (_shifting && _shiftTimer <= 0 && (_autoClutch >= _clutchTarget - .02 || state.Speed < 1)) _shifting = false;
        if (_hand.Gear == 0) _shifting = false;

        _hand.Clutch = input.Clutch || input.PadClutch ? 0 : clutch;
        _hand.Brake = _brake;
        _hand.Throttle = Throttle = _shifting ? blip : Math.Max(Math.Max(_foot, blip), Math.Max(_flareTimer > 0 ? .55 : 0, _armed ? 1 : 0));
        return _hand;
    }

    /// <summary>Départ assisté : le régime tenu suit la voiture, l'embrayage se ferme sans le faire tomber.</summary>
    private void Launch(in PipeEngineState state, double dt)
    {
        PipeEngineSpec p = _spec;
        if (!_going && _foot > .5 && state.Clutch < .05 && state.Rpm > .8 * p.LaunchRpm)
            (_going, _autoClutch, _launchRpm, _launchBefore, _launchTime, _launchLock) = (true, 0, state.Rpm, state.Rpm, 0, 0);
        _hand.LaunchRpm = p.LaunchRpm;
        if (!_going) return;
        _launchTime += dt;
        double road = RoadRpm(state.Speed, _hand.Gear), held = Math.Min(.95 * p.RedlineRpm, p.LaunchRpm + Math.Max(.45 * road, .08 * p.RedlineRpm * _launchTime));
        if (_launchLock == 0 && road > .9 * held) _launchLock = held;
        double top = _launchLock > 0 ? _launchLock : held;
        bool caught = _launchLock > 0 && road > .97 * _launchLock;
        _hand.LaunchRpm = caught ? 0 : top;
        double engage = Math.Max(.35, p.EngageSeconds);
        _launchRpm = Math.Min(state.Rpm, _launchRpm + (state.Rpm - _launchRpm) * Math.Min(1, dt / .12));
        double under = (top - _launchRpm) / top, falling = Math.Max(0, (_launchBefore - state.Rpm) / top / dt);
        _launchBefore = state.Rpm;
        double rate = caught ? 1 / engage : Math.Max(-1 / .6, Math.Min(1 / engage, 10 * (.105 - under) - .6 * falling));
        _autoClutch = Math.Max(.1, Math.Min(1, _autoClutch + rate * dt));
        if (caught && _autoClutch >= .98 || 3.6 * state.Speed > 70) (_armed, _going, _hand.LaunchRpm) = (false, false, 0);
    }

    /// <summary>Boîte automatique du simulateur, absente de la page.</summary>
    private void ChooseGear(in PipeEngineState state, double dt)
    {
        _autoHold -= dt;
        if (_autoHold > 0 || _shifting || _shiftTimer > 0 || _hand.Gear == 0 || _armed) return;
        if (_foot > .5 && state.Rpm > .975 * _spec.RedlineRpm && _hand.Gear < _spec.Gears.Length && Shift(1, in state)) _autoHold = .5;
        else if (_hand.Gear > 1 && RoadRpm(state.Speed, _hand.Gear) < _spec.RedlineRpm * (.45 + .1 * _brake) && Shift(-1, in state)) _autoHold = .35;
    }
}
