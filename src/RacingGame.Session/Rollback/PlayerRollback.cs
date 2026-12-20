using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Corrections tardives du contact du joueur (contrat-rollback.md, sections 3 à 5). Une correction d'un contact résolu au pas <c>c</c> modifie le contact
/// en attente du pas <c>c + 1</c> ; reçue au pas <c>p</c> (profondeur <c>D = p − (c + 1)</c>) :
/// <list type="bullet">
/// <item>immédiate (<c>D ≤ ImmediateMaxSteps</c>, entrée lisible) : la copie fantôme rejoue les pas <c>c + 1</c> à <c>p − 1</c> avec les corrections, son état remplace celui du joueur au début de <c>p</c> ;</item>
/// <item>sinon au présent : le contact en attente reçoit <c>correction / SpreadSteps</c> à chacun des <see cref="RollbackBudget.SpreadSteps"/> pas à partir de <c>p</c>.</item>
/// </list>
/// Sans copie fantôme (aucune condition réseau, solveur sans état), tout va au présent. Le rollback étalé sur un thread de travail est au prompt 06.
/// Appelé sur le thread de simulation, avant le pas du joueur ; aucune allocation ni verrou après la construction.
/// </summary>
internal sealed class PlayerRollback
{
    private const int IncomingCapacity = 16, SpreadSlots = 8, JournalCapacity = 256;

    private struct SpreadSlot { public Vector3 Linear, Angular, Shift; public int Remaining; }

    private readonly VehicleSimulator _player;
    private readonly VehicleSimulator? _shadow;
    private readonly PlayerHistory? _history;
    private readonly byte[]? _scratch;
    private readonly RubberDepositJournal? _rubberJournal;
    private readonly WheelVolumeJournal? _waterJournal;
    private readonly int _hz, _immediateMax;
    private readonly float _dt;

    private readonly ContactCorrection[] _incoming = new ContactCorrection[IncomingCapacity];
    private readonly ContactCorrection[] _work = new ContactCorrection[RollbackBudget.MaxCorrectionsPerWork];
    private readonly SpreadSlot[] _spread = new SpreadSlot[SpreadSlots];
    private int _incomingCount;

    /// <summary>Sans historique : toute correction va au présent.</summary>
    public PlayerRollback(VehicleSimulator player, SimulationRate rate)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _hz = rate.FrequencyHz;
        _dt = rate.StepDeltaSeconds;
        _immediateMax = RollbackBudget.ImmediateMaxSteps(_hz);
    }

    /// <summary>Avec historique et copie fantôme (<paramref name="shadow"/> : même configuration que le joueur, sans faire avancer la piste).</summary>
    public PlayerRollback(VehicleSimulator player, VehicleSimulator shadow, SimulationRate rate) : this(player, rate)
    {
        _shadow = shadow ?? throw new ArgumentNullException(nameof(shadow));
        int size = player.StateSizeBytes;
        if (shadow.StateSizeBytes != size) throw new ArgumentException("La copie fantôme n'a pas la configuration du joueur.", nameof(shadow));
        _history = new PlayerHistory(RollbackBudget.HistoryCapacity(_hz), size);
        _scratch = new byte[size];
        _rubberJournal = new RubberDepositJournal(JournalCapacity);
        _waterJournal = new WheelVolumeJournal(JournalCapacity);
    }

    /// <summary>Météo des pneus : la copie fantôme reçoit l'air et la route comme le joueur (ces deux valeurs ne sont pas dans l'état du solveur).</summary>
    public WeatherTimeline? TireWeather { get; set; }

    public PlayerHistory? History => _history;
    public long Immediate { get; private set; }
    /// <summary>Rollbacks étalés sur le thread de travail (prompt 06) : toujours 0 ici.</summary>
    public long Spread { get; private set; }
    public long Restarts { get; private set; }
    public long AtPresent { get; private set; }
    public long Switches { get; private set; }

    /// <summary>Oublie l'historique, les corrections reçues et celles en cours d'étalement (nouvelle tentative).</summary>
    public void Reset()
    {
        _incomingCount = 0;
        Array.Clear(_spread);
        _history?.Reset();
    }

    /// <summary>Correction reçue, traitée au début du pas suivant.</summary>
    public void Receive(in ContactCorrection correction)
    {
        if (_incomingCount < IncomingCapacity) _incoming[_incomingCount++] = correction;
        else { AddSpread(in correction); AtPresent++; }
    }

    /// <summary>Début du pas <paramref name="step"/>, après les commandes et avant le solveur : corrections, entrée de l'historique, bascule.</summary>
    public void BeginStep(long step, in DriverInputs command)
    {
        int works = 0;
        long start = long.MaxValue;
        for (int i = 0; i < _incomingCount; i++)
        {
            ContactCorrection c = _incoming[i];
            long depth = step - c.FirstStep;
            if (_history is { } history && depth >= 0 && depth <= _immediateMax && works < _work.Length && history.IsReadable(c.FirstStep, step))
            {
                _work[works++] = c;
                start = Math.Min(start, c.FirstStep);
            }
            else { AddSpread(in c); AtPresent++; }
        }
        _incomingCount = 0;
        ApplySpread();
        if (_history is not { } h) return;
        _player.SaveState(h.StateOf(step));
        h.InputsOf(step) = command;
        h.PendingOf(step) = _player.ReadPendingContact();
        h.Commit(step);
        if (works > 0) Switch(step, start, works);
    }

    // ---- au présent ------------------------------------------------------------------------------------------------

    private void AddSpread(in ContactCorrection c)
    {
        const float share = 1f / RollbackBudget.SpreadSteps;
        int slot = 0;
        for (int i = 0; i < _spread.Length; i++)
            if (_spread[i].Remaining == 0) { slot = i; break; }
        ref SpreadSlot s = ref _spread[slot];
        // Plus de place : la correction s'ajoute à la première et repart pour dix pas, sans rien perdre.
        if (s.Remaining == 0) s = default;
        s.Linear += c.LinearDeltaV * share;
        s.Angular += c.AngularDeltaW * share;
        s.Shift += c.PositionShift * share;
        s.Remaining = RollbackBudget.SpreadSteps;
    }

    private void ApplySpread()
    {
        PendingContactState pending = default;
        bool read = false;
        for (int i = 0; i < _spread.Length; i++)
        {
            ref SpreadSlot s = ref _spread[i];
            if (s.Remaining == 0) continue;
            if (!read) { pending = _player.ReadPendingContact(); read = true; }
            pending = new PendingContactState(pending.LinearVelocity + s.Linear, pending.AngularVelocity + s.Angular, pending.PositionShift + s.Shift, true);
            s.Remaining--;
        }
        if (read) _player.WritePendingContact(in pending);
    }

    // ---- immédiat --------------------------------------------------------------------------------------------------

    private PendingContactState Corrected(PendingContactState pending, long step, int works)
    {
        for (int i = 0; i < works; i++)
        {
            ref ContactCorrection c = ref _work[i];
            if (c.FirstStep != step) continue;
            pending = new PendingContactState(pending.LinearVelocity + c.LinearDeltaV, pending.AngularVelocity + c.AngularDeltaW,
                pending.PositionShift + c.PositionShift, true);
        }
        return pending;
    }

    private void Switch(long step, long start, int works)
    {
        PlayerHistory history = _history!;
        if (start < step) Resimulate(history, start, step, works);
        PendingContactState pending = Corrected(history.PendingOf(step), step, works);
        _player.WritePendingContact(in pending);
        // L'historique suit la ligne du temps corrigée : une correction ultérieure repart d'états qui portent déjà celle-ci.
        history.PendingOf(step) = pending;
        _player.SaveState(history.StateOf(step));
        Immediate++;
        Switches++;
    }

    private void Resimulate(PlayerHistory history, long start, long step, int works)
    {
        VehicleSimulator shadow = _shadow!;
        RubberDepositJournal? rubberBefore = TrackRubberState.JournalOnThisThread;
        WheelVolumeJournal? waterBefore = TrackWaterState.JournalOnThisThread;
        TrackRubberState.JournalOnThisThread = _rubberJournal;
        TrackWaterState.JournalOnThisThread = _waterJournal;
        try
        {
            shadow.LoadState(history.StateOf(start));
            for (long s = start; s < step; s++)
            {
                if (s == start || (s & 63) == 1) SetShadowAmbient(s);
                PendingContactState pending = Corrected(history.PendingOf(s), s, works);
                shadow.WritePendingContact(in pending);
                history.PendingOf(s) = pending;
                shadow.SaveState(history.StateOf(s));
                shadow.Advance(_dt, in history.InputsOf(s));
                _rubberJournal!.Clear();
                _waterJournal!.Clear();
            }
            shadow.SaveState(_scratch!);
        }
        finally
        {
            TrackRubberState.JournalOnThisThread = rubberBefore;
            TrackWaterState.JournalOnThisThread = waterBefore;
        }
        _player.LoadState(_scratch!);
    }

    private void SetShadowAmbient(long step)
    {
        if (TireWeather is not { } weather) return;
        long tick = ((step - 1) & ~63L) + 1;
        WeatherSample sample = weather.Evaluate(tick / (double)_hz);
        _shadow!.SetTireAmbient(sample.AirTemperatureC, RoadTemperature.Of(in sample));
    }
}
