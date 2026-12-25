using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>
/// Lit la file de la physique (un échantillon par pas) à la cadence audio : <see cref="Next"/> interpole entre deux pas, avec un
/// court retard qui absorbe la gigue. L'horloge se cale en variant la lecture de moins d'un demi pour cent ; file vide, le dernier
/// état est tenu. <see cref="Attach"/> et <see cref="Clear"/> viennent d'un autre thread, le reste du seul thread de rendu.
/// </summary>
public sealed class DrivelineFeed(int outputRate) : PipeDrive, IDrivelineSound
{
    private const double MarginSeconds = .004, MostTrim = .005, SettleSeconds = .5, LateSeconds = .05, KnockSpeed = 6;

    private DrivelineQueue? _queue, _reading;
    private DrivelineSample _from, _to;
    private double _at, _step, _backlog = -1;
    private int _clear, _dry;
    private bool _started;

    /// <summary>Vrai si la physique alimente la file ; faux après un dixième de seconde sans pas.</summary>
    public bool Live => _started && _dry < outputRate / 10;
    public double BoxRpm => InputRpm;
    public double TorqueNm => ShaftTorqueNm;

    public void Attach(DrivelineQueue? queue) => Volatile.Write(ref _queue, queue);

    public void Clear() => Volatile.Write(ref _clear, 1);

    /// <summary>À chaque bloc de <paramref name="frames"/> échantillons : cale la lecture sur l'écriture.</summary>
    public void BeginBlock(int frames)
    {
        DrivelineQueue? queue = Volatile.Read(ref _queue);
        if (Interlocked.Exchange(ref _clear, 0) == 1 || !ReferenceEquals(queue, _reading))
        {
            _reading = queue;
            _started = Running = false;
            _backlog = -1;
        }
        if (queue is null) return;
        double rate = queue.RateHz, wanted = rate * ((double)frames / outputRate + MarginSeconds), waiting = queue.Count;
        if (waiting > wanted + LateSeconds * rate)
        {
            queue.Trim((int)Math.Ceiling(wanted));
            (waiting, _backlog) = (wanted, wanted);
        }
        _backlog = _backlog < 0 ? waiting : _backlog + (waiting - _backlog) * Math.Min(1, frames / (.25 * outputRate));
        _step = rate / outputRate * (1 + Math.Clamp((_backlog - wanted) / (rate * SettleSeconds), -MostTrim, MostTrim));
    }

    public override void Next()
    {
        Knock = 0;
        if (_reading is not { } queue) return;
        _at += _step;
        if (!_started || _at >= 1)
        {
            do
            {
                if (!queue.TryRead(out DrivelineSample next))
                {
                    _at = Math.Min(_at, 1);
                    _dry++;
                    break;
                }
                // Départ ou nouvelle tentative : rien à raccorder.
                _from = _started && next.Attempt == _to.Attempt ? _to : next;
                _at = _started ? _at - 1 : 0;
                (_to, _started, _dry) = (next, true, 0);
                Enter(in next);
            }
            while (_at >= 1);
            if (!_started) return;
        }
        Rpm = Mix(_from.EngineRpm, _to.EngineRpm);
        InputRpm = Mix(_from.InputRpm, _to.InputRpm);
        ShaftTorqueNm = Mix(_from.ShaftTorqueNm, _to.ShaftTorqueNm);
        SpeedMps = Mix(_from.SpeedMps, _to.SpeedMps);
        Combustion01 = Mix(_from.Combustion01, _to.Combustion01);
        Throttle01 = Mix(_from.Throttle01, _to.Throttle01);
        BoostBar = Mix(_from.BoostAbsoluteBar, _to.BoostAbsoluteBar) - 1;
        // L'angle du pas suivant, ramené à l'instant présent par le régime.
        if (_to.CylinderCount == 0) CrankDeg = -1;
        else
        {
            double angle = _to.CrankDeg - (1 - _at) * 6 * _to.EngineRpm / queue.RateHz;
            CrankDeg = angle < 0 ? angle + 720 : angle;
        }
    }

    private double Mix(float from, float to) => from + (to - from) * _at;

    /// <summary>Ce qui change d'un coup : marche, coupure, rapport, allumages, choc du jeu.</summary>
    private void Enter(in DrivelineSample next)
    {
        (Running, Gear) = (next.Running, next.Gear);
        if (next.LashImpactRadPerSec > 0f) Knock = Math.Clamp(next.LashImpactRadPerSec / KnockSpeed, 0, 1);
        if (next.CylinderCount == 0)
        {
            Array.Fill(Strength, next.Cut ? 0 : 1);
            return;
        }
        for (int c = 0; c < next.CylinderCount && c < Strength.Length; c++) Strength[c] = next.Strengths[c];
    }
}
