namespace RacingGame.Audio;

/// <summary>Suralimentation, vilebrequin, embrayage à friction sèche, arbre élastique avec son jeu, voiture.</summary>
public sealed partial class PipeEngine
{
    private double _boost, _turbo, _release, _releaseStart = 1;
    private double _surgeFlow, _surgePressure, _surgeFade, _surgeBack, _ventPressure, _ventOpen, _jet;

    private void Turn(ref Sample s)
    {
        PipeEngineSpec p = _spec;
        PipeControls n = _controls;
        double rpm = s.Rpm, share = s.Share, load = s.Load;
        double fill = (.5 + .5 * Math.Sin(Math.PI * PipeMath.Clamp((share - .1) / .9, 0, 1))) * (p.HighCamRpm > 0 ? _highCam ? 1.12 : .94 : 1);
        Charge(share, load);

        double burnt = s.Combustion ? Math.Pow(load, .8) * fill * p.PeakTorqueNm * (1 + .9 * _boost) * (s.Quiet || s.Waking ? _charge : 1) : 0;
        double pushed = burnt * (s.Push / (_count * s.StrokeScale * s.Effort * IndicatedMean));
        double friction = p.PeakTorqueNm * (.05 + .1 * share + .12 * share * share * (1 - load)) * (!s.Alive && !n.Starter && rpm < 250 ? .12 + .88 * (rpm / 250) : 1);
        double starter = n.Starter ? Math.Max(p.PeakTorqueNm * .4, p.InertiaKgM2 * 80) * Math.Max(0, 1 - rpm / 350) : 0;
        double torque = pushed + s.Squeeze * p.PeakTorqueNm * .5 - friction * (_omega < 0 ? -2 : 1) + starter;

        double radius = p.WheelRadius, ratio = n.Gear > 0 ? p.Gears[n.Gear - 1] * p.FinalDrive : 0, speed = _speed;
        double grip = p.MassKg * Gravity + p.Downforce * speed * speed;
        double resist = speed > .02
            ? p.Drag * speed * speed + .012 * p.MassKg * Gravity + Math.Min(p.BrakeG * p.MassKg * Gravity, p.Grip * grip * .9) * n.Brake : 0;
        if (ratio != _lastRatio)
        {
            (_twist, _lastRatio) = (0, ratio);
            // Un crabot impose d'un coup la vitesse des roues à l'arbre d'entrée.
            if (ratio > 0) (_input, _locked) = (speed / radius * ratio, false);
        }

        if (ratio > 0 && _clutch > .002) Coupled(torque, friction, fill, ratio, radius, speed, grip, resist);
        else
        {
            _locked = _tyreSlid = false;
            _tractionKeep += (1 - _tractionKeep) * (_dt / .05);
            _omega += torque / p.InertiaKgM2 * _dt;
            _speed = Math.Max(0, speed - resist / p.MassKg * _dt);
            _input = ratio > 0 ? _speed / radius * ratio : _omega;
            _twist *= 1 - _dt * 20;
            _shaftTorque = 0;
        }

        if (_omega < 0 && (s.Alive || n.Starter)) _omega = 0;
        if (_omega < -4) _omega = -4;
        if (Math.Abs(_omega) < .4 && !n.Starter)
        {
            _stillFor += _dt;
            if (_stillFor > .15) _omega = 0;
        }
        else _stillFor = 0;
        s.Torque = torque;
    }

    /// <summary>Rapport engagé : le disque glisse ou colle, l'arbre se tord, traverse son jeu et pousse la voiture.</summary>
    private void Coupled(double torque, double friction, double fill, double ratio, double radius, double speed, double grip, double resist)
    {
        PipeEngineSpec p = _spec;
        double inertia = p.InertiaKgM2, car = p.MassKg * (radius / ratio) * (radius / ratio), small = .08 * inertia;
        double peak = p.PeakTorqueNm * (p.Induction == PipeInduction.None ? 1 : 1 + .9 * _boost), capacity = _clutch * _clutch * ClutchFactor * peak;
        double tyres = p.Grip * grip * radius / ratio, gap = Math.Abs(_omega - _input);
        _tyreSlid = !_locked && capacity >= tyres && gap > (_tyreSlid ? 5 : 15);
        double limit = Math.Min(capacity, _tyreSlid ? tyres * .7 : tyres);

        // Antipatinage : la charge qui tiendrait juste sous l'adhérence.
        double most = fill * p.PeakTorqueNm * (1 + .9 * _boost), spin = _tyreSlid ? Math.Min(1, gap / 60) : 0;
        double allowed = (_tyreSlid ? .6 - .15 * spin : .9) * tyres + friction;
        double keep = most > 0 ? Math.Pow(PipeMath.Clamp(allowed / most, 0, 1), 1 / .8) : 1;
        _tractionKeep += (keep - _tractionKeep) * (_dt / .05);

        double side = speed / radius * ratio, stiffness = p.ShaftStiffness * 1e3 / (ratio * ratio), lash = p.ShaftLashDeg * PipeMath.Rad * ratio / 2;
        bool loose = Math.Abs(_twist) < lash;
        double stretch = loose ? 0 : _twist - Math.Sign(_twist) * lash;
        double turning = _locked ? inertia + small : small, reduced = turning * car / (turning + car), damping = 2 * p.ShaftDamping * Math.Sqrt(stiffness * reduced);
        double shaft = _shaftTorque = stiffness * stretch + (loose ? 0 : damping * (_input - side));

        if (_locked && Math.Abs(_omega - _input) > 2) _locked = false;
        if (_locked)
        {
            double pull = (torque - shaft) / (inertia + small), through = torque - inertia * pull;
            if (Math.Abs(through) > limit * 1.05) _locked = false;
            else
            {
                _omega += pull * _dt;
                _input = _omega;
            }
        }
        if (!_locked)
        {
            double slip = _omega - _input, rub = limit * Math.Tanh(slip / 3);
            _omega += (torque - rub) / inertia * _dt;
            _input += (rub - shaft) / small * _dt;
            double after = _omega - _input;
            if (Math.Abs(after) < 3 || slip * after < 0)
            {
                double pull = (torque - shaft) / (inertia + small), through = torque - inertia * pull;
                if (Math.Abs(through) <= limit && !(loose && Math.Abs(_input - side) > 3))
                {
                    _locked = true;
                    _omega = _input = (inertia * _omega + small * _input) / (inertia + small);
                }
            }
        }
        if (_input < 0) _input = 0;
        double drive = shaft * ratio / radius;
        _speed = Math.Max(0, speed + (drive - resist) / p.MassKg * _dt);
        _twist += (_input - _speed / radius * ratio) * _dt;
        double most2 = lash + 3 * peak / Math.Max(1, stiffness);
        _twist = PipeMath.Clamp(_twist, -most2, most2);
    }

    /// <summary>Pression de suralimentation ; le papillon qui se ferme sous pression déclenche la décharge ou le pompage.</summary>
    private void Charge(double share, double load)
    {
        PipeEngineSpec p = _spec;
        if (p.Induction == PipeInduction.Supercharger)
        {
            _boost = p.Boost * Math.Min(1.1, .45 + share * 1.1) * load;
            _turbo = 0;
        }
        else if (p.Induction == PipeInduction.Turbo)
        {
            double wanted = PipeMath.Clamp(load * Math.Pow(share * 2.2, 1.2), 0, 1);
            _turbo += (wanted - _turbo) * _dt / (wanted > _turbo ? p.LagSeconds : p.LagSeconds * 2.5);
            double pressure = p.Boost * _turbo * PipeMath.Clamp(load * 3, 0, 1);
            if (pressure < _boost - .15 && _boost > .25 && p.BlowOff != PipeBlowOff.None && _release < .3 * _boost)
            {
                _release = _releaseStart = _boost;
                double m = Math.Max(.1, _turbo);
                (_surgeFlow, _surgePressure) = (1 * m, .15 * m * m + 1.9 * .6 * m * m);
                (_surgeFade, _surgeBack, _ventPressure, _ventOpen, _jet) = (0, 0, _boost, 0, 0);
            }
            _boost += (pressure - _boost) * (pressure > _boost ? _dt / .08 : _dt / .03);
        }
        else _boost = _turbo = 0;
    }
}
