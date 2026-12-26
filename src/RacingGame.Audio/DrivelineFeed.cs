using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>
/// Moteur et transmission lus dans la file de la physique (<see cref="StepReader{T}"/>) : <see cref="Next"/> interpole entre deux pas ;
/// file vide, le dernier état est tenu. <see cref="Attach"/> et <see cref="Clear"/> viennent d'un autre thread, le reste du seul
/// thread de rendu.
/// </summary>
public sealed class DrivelineFeed(int outputRate) : PipeDrive, IDrivelineSound
{
    private const double KnockSpeed = 6;

    private readonly StepReader<DrivelineSample> _reader = new(outputRate);
    private DrivelineSample _from, _to;

    /// <summary>Vrai si la physique alimente la file ; faux après un dixième de seconde sans pas.</summary>
    public bool Live => _reader.Live;
    public double BoxRpm => InputRpm;
    public double TorqueNm => ShaftTorqueNm;

    public void Attach(DrivelineQueue? queue) => _reader.Attach(queue);

    public void Clear() => _reader.Clear();

    /// <summary>À chaque bloc de <paramref name="frames"/> échantillons : cale la lecture sur l'écriture.</summary>
    public void BeginBlock(int frames)
    {
        if (_reader.BeginBlock(frames)) Running = false;
    }

    public override void Next()
    {
        Knock = 0;
        _reader.Tick();
        bool started = _reader.Started;
        while (_reader.TryTake(out DrivelineSample next))
        {
            // Départ ou nouvelle tentative : rien à raccorder.
            _from = started && next.Attempt == _to.Attempt ? _to : next;
            (_to, started) = (next, true);
            Enter(in next);
        }
        if (!started) return;
        Rpm = Mix(_from.EngineRpm, _to.EngineRpm);
        InputRpm = Mix(_from.InputRpm, _to.InputRpm);
        ShaftTorqueNm = Mix(_from.ShaftTorqueNm, _to.ShaftTorqueNm);
        SpeedMps = Mix(_from.SpeedMps, _to.SpeedMps);
        Combustion01 = Mix(_from.Combustion01, _to.Combustion01);
        Throttle01 = Mix(_from.Throttle01, _to.Throttle01);
        BoostBar = Mix(_from.BoostAbsoluteBar, _to.BoostAbsoluteBar) - 1;
        Hybrid01 = Mix(_from.HybridTorque01, _to.HybridTorque01);
        // L'angle du pas suivant, ramené à l'instant présent par le régime.
        if (_to.CylinderCount == 0) CrankDeg = -1;
        else
        {
            double angle = _to.CrankDeg - (1 - _reader.At) * 6 * _to.EngineRpm / _reader.StepsPerSecond;
            CrankDeg = angle < 0 ? angle + 720 : angle;
        }
    }

    private double Mix(float from, float to) => from + (to - from) * _reader.At;

    /// <summary>Ce qui change d'un coup : marche, coupure, rapport, allumages, choc du jeu.</summary>
    private void Enter(in DrivelineSample next)
    {
        (Running, Gear, IgnitionCut) = (next.Running, next.Gear, next.IgnitionCut);
        if (next.LashImpactRadPerSec > 0f) Knock = Math.Clamp(next.LashImpactRadPerSec / KnockSpeed, 0, 1);
        if (next.CylinderCount == 0)
        {
            Array.Fill(Strength, next.Cut ? 0 : 1);
            Array.Clear(BurnLagDeg);
            return;
        }
        CylinderStrengths lags = next.BurnLagsDeg;
        for (int c = 0; c < next.CylinderCount && c < Strength.Length; c++) (Strength[c], BurnLagDeg[c]) = (next.Strengths[c], lags[c]);
    }
}
