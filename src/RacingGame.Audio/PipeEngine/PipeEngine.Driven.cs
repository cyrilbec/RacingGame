namespace RacingGame.Audio;

/// <summary>Conduite par la physique du jeu : régime, allumages, arbre, voiture et suralimentation viennent de <see cref="PipeDrive"/>.</summary>
public sealed partial class PipeEngine
{
    /// <summary>Le son suit la physique de près : assez en retard pour que la force d'un allumage soit connue quand il s'entend.</summary>
    private const double DrivenLagDeg = 10, PhaseSeconds = .3, MostPhaseShare = .004;

    private PipeDrive _drive = new Stopped();
    private readonly int[] _firingRank = new int[MaxCylinders];
    private double _exhaustOut, _sideOut, _bayOut;
    private double _boost, _turbo, _release, _releaseStart = 1;
    private double _surgeFlow, _surgePressure, _surgeFade, _surgeBack, _ventPressure, _ventOpen, _jet;

    /// <summary>Confie le moteur à <paramref name="drive"/>, qui avance d'un échantillon à chaque échantillon rendu ; avant, il est à l'arrêt.</summary>
    public void Follow(PipeDrive drive)
    {
        ArgumentNullException.ThrowIfNull(drive);
        _drive = drive;
    }

    /// <summary>Une tranche, avec les sources à placer dehors : échappement (somme et écart des deux sorties) et compartiment moteur.</summary>
    public void Process(Span<float> left, Span<float> right, Span<float> exhaust, Span<float> side, Span<float> bay)
    {
        if (left.Length != BlockSize || right.Length != BlockSize || exhaust.Length != BlockSize || side.Length != BlockSize || bay.Length != BlockSize)
            throw new ArgumentException($"The model runs in blocks of {BlockSize} samples.");
        DriftPipes();
        for (int i = 0; i < BlockSize; i++)
        {
            Render(out left[i], out right[i]);
            (exhaust[i], side[i], bay[i]) = ((float)_exhaustOut, (float)_sideOut, (float)_bayOut);
        }
    }

    /// <summary>Repart sans rien dans les conduits du régime ni des états précédents.</summary>
    public void Rephase() => _theta = -1;

    /// <summary>Ce que l'allumage laisse brûler, d'après la physique.</summary>
    private void Obey(ref Sample s, PipeDrive drive)
    {
        PipeEngineSpec p = _spec;
        drive.Next();
        double rpm = Math.Max(0, drive.Rpm);
        if (drive.CrankDeg >= 0 && p.CycleDeg == 720)
        {
            double wanted = drive.CrankDeg - DrivenLagDeg;
            if (wanted < 0) wanted += 720;
            if (_theta < 0) _theta = wanted;
            double late = wanted - _theta;
            late -= 720 * Math.Round(late / 720);
            rpm *= 1 + PipeMath.Clamp(late / (PhaseSeconds * 6 * Math.Max(300, rpm)), -MostPhaseShare, MostPhaseShare);
        }
        else if (_theta < 0) _theta = 0;
        _omega = rpm * 2 * Math.PI / 60;
        s.Throttle = drive.Throttle01;
        _gear = Math.Clamp(drive.Gear, 0, p.Gears.Length);
        _driven += ((_gear > 0 ? 1 : 0) - _driven) * (_dt / .15);
        s.Rpm = rpm;
        s.Share = rpm / p.RedlineRpm;
        bool alive = s.Alive = drive.Running && rpm > FireRpm;
        if (alive) _afterglow = .35;
        else if (_afterglow > 0) _afterglow -= _dt;
        bool glowing = !alive && _afterglow > 0 && rpm > FireRpm;
        // Le couple du modèle croît comme la charge à la puissance 0,8.
        s.Load = _load = Math.Pow(PipeMath.Clamp(drive.Combustion01, 0, 1), 1 / .8);
        Burn(ref s, alive, glowing);
    }

    /// <summary>Ce que la physique dit de l'arbre, de la voiture et de la suralimentation.</summary>
    private void Carry(PipeDrive drive)
    {
        PipeEngineSpec p = _spec;
        _ratio = _gear > 0 ? p.Gears[_gear - 1] * p.FinalDrive : 0;
        _input = Math.Max(0, drive.InputRpm) * 2 * Math.PI / 60;
        _speed = drive.SpeedMps;
        _shaftTorque = drive.ShaftTorqueNm;
        if (p.Induction == PipeInduction.None)
        {
            _boost = _turbo = 0;
            return;
        }
        _turbo += (PipeMath.Clamp(drive.BoostBar / p.Boost, 0, 1.2) - _turbo) * Math.Min(1, _dt / .02);
        // Papillon fermé, la pression tombe dans les conduits avant que la turbine ne ralentisse.
        Press(p.Boost * _turbo * PipeMath.Clamp(_load * 3, 0, 1));
    }

    /// <summary>La pression rejoint <paramref name="pressure"/> ; une chute brusque ouvre la décharge.</summary>
    private void Press(double pressure)
    {
        PipeEngineSpec p = _spec;
        if (pressure < _boost - .15 && _boost > .25 && p.BlowOff != PipeBlowOff.None && _release < .3 * _boost)
        {
            _release = _releaseStart = _boost;
            double m = Math.Max(.1, _turbo);
            (_surgeFlow, _surgePressure) = (1 * m, .15 * m * m + 1.9 * .6 * m * m);
            (_surgeFade, _surgeBack, _ventPressure, _ventOpen, _jet) = (0, 0, _boost, 0, 0);
        }
        _boost += (pressure - _boost) * (pressure > _boost ? _dt / .08 : _dt / .03);
    }

    /// <summary>Moteur à l'arrêt, tant que rien ne conduit le modèle.</summary>
    private sealed class Stopped : PipeDrive
    {
        public override void Next() { }
    }
}
