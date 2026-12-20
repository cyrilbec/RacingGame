using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>
/// Journaux du joueur en mode réseau (contrat-piste.md, section 4) : pendant le pas du joueur, ses passes d'eau et ses dépôts de gomme vont aux journaux
/// du pas au lieu de la piste ; la session les rejoue aussitôt sur sa piste locale (eau puis gomme), et les ajoute au lot sortant, qui part vers le
/// serveur tous les <see cref="TrackEffectsPool.FlushStepsFor"/> pas. Tout est alloué à la construction.
/// </summary>
internal sealed class SessionTrackSync
{
    // At most 4 sub-steps per step (100 Hz and above), 4 wheels, 3 rubber writes per wheel and sub-step.
    private const int StepPasses = 32, StepRubber = 96;

    private readonly ParticipantId _local;
    private readonly int _flushSteps;
    private readonly WheelVolumeJournal _stepWater = new(StepPasses), _outWater;
    private readonly RubberDepositJournal _stepRubber = new(StepRubber), _outRubber;
    private readonly WheelVolumeJournal[] _outWaterArray;
    private readonly RubberDepositJournal[] _outRubberArray;
    private readonly TrackJournalWriter _writer = new();
    private TrackWaterState? _water;
    private TrackRubberState? _rubber;

    // Step of the last write of the player's own wheels in each cell. A cell of the server that arrives within RecentSeconds of it is older than that write
    // (the server has not yet received it) and would erase it: the session keeps its own value.
    public const float RecentSeconds = .6f;
    private const int TouchedCapacity = 1 << 16;
    private int[]? _rubberWrittenAt, _waterWrittenAt;
    private TouchedCells? _rubberTouched, _waterTouched;
    private readonly int _recentSteps;

    public SessionTrackSync(ParticipantId local, int frequencyHz)
    {
        _local = local;
        _flushSteps = TrackEffectsPool.FlushStepsFor(frequencyHz);
        _recentSteps = (int)(RecentSeconds * frequencyHz);
        int perCar = TrackEffectsPool.EntriesPerCar(_flushSteps, frequencyHz, frequencyHz);
        _outWater = new WheelVolumeJournal(Math.Max(1, perCar / 2));
        _outRubber = new RubberDepositJournal(perCar);
        _outWaterArray = [_outWater];
        _outRubberArray = [_outRubber];
    }

    /// <summary>Messages de journaux et octets de charge utile envoyés depuis la construction.</summary>
    public long Messages => _writer.Messages;
    public long Bytes => _writer.Bytes;

    /// <summary>Effets perdus faute de place dans le journal du pas ou du lot sortant.</summary>
    public long Overflow => _stepWater.Overflow + _stepRubber.Overflow + _outWater.Overflow + _outRubber.Overflow;

    public void Configure(TrackWaterState? water, TrackRubberState? rubber)
    {
        _water = water;
        _rubber = rubber;
        if (rubber is not null && _rubberWrittenAt?.Length != rubber.CellCount)
        {
            _rubberWrittenAt = new int[rubber.CellCount];
            Array.Fill(_rubberWrittenAt, int.MinValue / 2);
            _rubberTouched = new TouchedCells(rubber.CellCount, TouchedCapacity);
        }
        if (water is not null && _waterWrittenAt?.Length != water.CellCount)
        {
            _waterWrittenAt = new int[water.CellCount];
            Array.Fill(_waterWrittenAt, int.MinValue / 2);
            _waterTouched = new TouchedCells(water.CellCount, TouchedCapacity);
        }
    }

    /// <summary>Vrai si les roues du joueur ont écrit dans cette cellule (couche <paramref name="layer"/>) depuis moins de <see cref="RecentSeconds"/> avant le pas <paramref name="step"/>.</summary>
    public bool WroteRecently(byte layer, int cell, long step)
    {
        int[]? written = layer == TrackPayloads.LayerRubber ? _rubberWrittenAt : _waterWrittenAt;
        return written is not null && step - written[cell] < _recentSteps;
    }

    /// <summary>Le pas du joueur écrit dans les journaux (ce thread).</summary>
    public void Bind()
    {
        if (_water is not null) TrackWaterState.JournalOnThisThread = _stepWater;
        if (_rubber is not null) TrackRubberState.JournalOnThisThread = _stepRubber;
    }

    public void Unbind()
    {
        if (_water is not null) TrackWaterState.JournalOnThisThread = null;
        if (_rubber is not null) TrackRubberState.JournalOnThisThread = null;
    }

    /// <summary>Après le pas : le lot sortant garde les effets, la piste locale les reçoit, et le lot part s'il est échu.</summary>
    public void Commit(IRaceConnection connection, long step)
    {
        _stepWater.AppendTo(_outWater);
        _stepRubber.AppendTo(_outRubber);
        _rubberTouched?.Clear();
        _waterTouched?.Clear();
        _water?.ReplayJournal(_stepWater, _waterTouched);
        _rubber?.ReplayJournal(_stepRubber, _rubberTouched);
        int at = (int)step;
        if (_waterTouched is not null) foreach (int cell in _waterTouched.Cells) _waterWrittenAt![cell] = at;
        if (_rubberTouched is not null) foreach (int cell in _rubberTouched.Cells) _rubberWrittenAt![cell] = at;
        if (step % _flushSteps != 0 || (_outWater.PassCount == 0 && _outWater.Count == 0 && _outRubber.Count == 0)) return;
        _writer.Send(connection, _local, ParticipantId.Server, step, step, _local.Value, _outWaterArray, _outRubberArray);
        _outWater.Clear();
        _outRubber.Clear();
    }

    /// <summary>Nouvelle tentative : rien de ce qui n'est pas parti ne part.</summary>
    public void Reset()
    {
        _stepWater.Clear();
        _stepRubber.Clear();
        _outWater.Clear();
        _outRubber.Clear();
    }
}
