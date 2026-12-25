using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Weather;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Corrections tardives du contact du joueur (contrat-rollback.md, sections 3 à 5). Une correction d'un contact résolu au pas <c>c</c> modifie le contact
/// en attente du pas <c>c + 1</c> ; reçue au pas <c>p</c> (profondeur <c>D = p − (c + 1)</c>, entrée <c>c + 1</c> lisible) :
/// <list type="bullet">
/// <item>immédiate (<c>D ≤ ImmediateMaxSteps</c>) : la copie fantôme rejoue les pas <c>c + 1</c> à <c>p − 1</c> dans le thread de simulation, son état remplace celui du joueur au début de <c>p</c> ;</item>
/// <item>étalée (<c>D ≤ Dmax</c>) : le thread « Rollback shadow » rejoue en parallèle ; au premier début de pas où il a rattrapé le présent, son état remplace celui du joueur.
/// Une correction qui arrive pendant le travail s'ajoute à sa liste, ou le relance plus tôt (3 relances au plus) ;</item>
/// <item>sinon au présent : le contact en attente reçoit <c>correction / SpreadSteps</c> à chacun des <see cref="RollbackBudget.SpreadSteps"/> pas à partir de <c>p</c>.</item>
/// </list>
/// Sans copie fantôme (aucune condition réseau, solveur sans état), tout va au présent. Appelé sur le thread de simulation, avant le pas du joueur ;
/// aucune allocation, aucun verrou, aucune attente après la construction.
/// </summary>
internal sealed class PlayerRollback : IDisposable
{
    private const int IncomingCapacity = 16, SpreadSlots = 8;

    private struct SpreadSlot { public Vector3 Linear, Angular, Shift; public int Remaining; }

    private readonly VehicleSimulator _player;
    private readonly PlayerHistory? _history;
    private readonly ShadowRun? _run;
    private readonly RollbackWorker? _worker;
    private readonly CorrectionList? _list;
    private readonly byte[]? _scratch;
    private readonly int _hz, _immediateMax, _maxDepth;

    private readonly ContactCorrection[] _incoming = new ContactCorrection[IncomingCapacity];
    private readonly SpreadSlot[] _spread = new SpreadSlot[SpreadSlots];
    private int _incomingCount, _restarts, _journalThread;
    private long _jobStart, _jobReceivedAt;

    /// <summary>Sans historique : toute correction va au présent.</summary>
    public PlayerRollback(VehicleSimulator player, SimulationRate rate)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _hz = rate.FrequencyHz;
        _immediateMax = RollbackBudget.ImmediateMaxSteps(_hz);
        _maxDepth = RollbackBudget.MaxDepthSteps(_hz);
    }

    /// <summary>Avec historique, copie fantôme et thread de travail (<paramref name="shadow"/> : même configuration que le joueur, sans faire avancer la piste).</summary>
    public PlayerRollback(VehicleSimulator player, VehicleSimulator shadow, SimulationRate rate) : this(player, rate)
    {
        ArgumentNullException.ThrowIfNull(shadow);
        int size = player.StateSizeBytes;
        if (shadow.StateSizeBytes != size) throw new ArgumentException("La copie fantôme n'a pas la configuration du joueur.", nameof(shadow));
        _history = new PlayerHistory(RollbackBudget.HistoryCapacity(_hz), size);
        _scratch = new byte[size];
        _list = new CorrectionList();
        _run = new ShadowRun(shadow, _history, _list, _hz, rate.StepDeltaSeconds);
        _worker = new RollbackWorker(_run, _history);
    }

    /// <summary>Météo des pneus : la copie fantôme reçoit l'air et la route comme le joueur (ces deux valeurs ne sont pas dans l'état du solveur).</summary>
    public WeatherTimeline? TireWeather
    {
        get => _run?.TireWeather;
        set { if (_run is not null) _run.TireWeather = value; }
    }

    public PlayerHistory? History => _history;
    /// <summary>Un travail étalé est en cours.</summary>
    public bool JobActive => _worker?.Active ?? false;
    public bool WorkerAlive => _worker?.IsAlive ?? false;
    public long Immediate { get; private set; }
    /// <summary>Rollbacks étalés lancés (un travail par lot de corrections).</summary>
    public long Spread { get; private set; }
    public long Restarts { get; private set; }
    public long AtPresent { get; private set; }
    public long Switches { get; private set; }
    /// <summary>Bascules d'un travail étalé, et pas écoulés entre la réception de sa première correction et la bascule (<c>k</c>) : somme et maximum.</summary>
    public long SpreadSwitches { get; private set; }
    public long LagSum { get; private set; }
    public long LagMax { get; private set; }
    /// <summary>Pas de la dernière bascule (0 si aucune) et, si la copie a rejoué au moins un pas, sa pose de fin du pas précédent (sur la ligne corrigée).</summary>
    public long LastSwitchStep { get; private set; }
    public bool SwitchHasPose { get; private set; }
    public Vector3 SwitchPosition => _run!.LastPosition;
    public Quaternion SwitchOrientation => _run!.LastOrientation;

    /// <summary>Oublie l'historique, les corrections reçues et celles en cours d'étalement (nouvelle tentative).</summary>
    public void Reset()
    {
        if (_worker is { } worker)
        {
            worker.Cancel();
            worker.WaitParked(TimeSpan.FromMilliseconds(200));
        }
        _incomingCount = 0;
        LastSwitchStep = 0;
        Array.Clear(_spread);
        _history?.Reset();
    }

    public void Dispose() => _worker?.Dispose();

    /// <summary>Correction reçue, traitée au début du pas suivant.</summary>
    public void Receive(in ContactCorrection correction)
    {
        if (_incomingCount < IncomingCapacity) _incoming[_incomingCount++] = correction;
        else { AddSpread(in correction); AtPresent++; }
    }

    /// <summary>Début du pas <paramref name="step"/>, après les commandes et avant le solveur : corrections, entrée de l'historique, bascule.</summary>
    public void BeginStep(long step, in DriverInputs command)
    {
        PlayerHistory? h = _history;
        if (h is not null && _journalThread != Environment.CurrentManagedThreadId) TakeJournalStorage();
        if (h is not null && _worker!.Active && (_worker.Faulted || !h.IsReadable(_jobStart, step))) Abandon(step);
        int batch = 0;
        bool needsJob = false;
        long start = long.MaxValue;
        for (int i = 0; i < _incomingCount; i++)
        {
            ContactCorrection c = _incoming[i];
            long depth = step - c.FirstStep;
            if (h is null || depth < 0 || depth > _maxDepth || !h.IsReadable(c.FirstStep, step)) { AddSpread(in c); AtPresent++; }
            else if (_worker!.Active) Join(in c, step);
            else if (!_worker.IsParked) { AddSpread(in c); AtPresent++; }
            else
            {
                if (batch == 0) _list!.Clear();
                if (!_list!.TryAdd(in c)) { AddSpread(in c); AtPresent++; continue; }
                batch++;
                start = Math.Min(start, c.FirstStep);
                needsJob |= depth > _immediateMax;
            }
        }
        _incomingCount = 0;
        ApplySpread();
        if (h is null) return;
        if (needsJob)
        {
            _jobStart = start;
            _jobReceivedAt = step;
            _restarts = 0;
            Spread++;
            _worker!.Start(start);
        }
        _player.SaveState(h.StateOf(step));
        h.InputsOf(step) = command;
        h.PendingOf(step) = _player.ReadPendingContact();
        if (batch > 0 && !needsJob)
        {
            if (start < step) Resimulate(start, step);
            SwitchHasPose = start < step;
            FinishSwitch(h, step);
            Immediate++;
        }
        else if (_worker!.Active && _worker.HasCaughtUp(step))
        {
            _run!.CopyState(_scratch!);
            _player.LoadState(_scratch!);
            _worker.Cancel();
            SwitchHasPose = true;
            FinishSwitch(h, step);
            long lag = step - _jobReceivedAt;
            SpreadSwitches++;
            LagSum += lag;
            if (lag > LagMax) LagMax = lag;
        }
        // Enregistré après la bascule : la copie ne prend jamais le pas p tant que la demande de repos n'est pas publiée.
        h.Commit(step);
        if (_worker!.Active) _worker.Nudge();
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

    // ---- travail étalé ---------------------------------------------------------------------------------------------

    /// <summary>Correction reçue pendant un travail : dans sa liste si la copie n'a pas atteint son pas, sinon (ou si elle précède le départ) le travail repart de là.</summary>
    private void Join(in ContactCorrection c, long step)
    {
        if (!_list!.TryAdd(in c)) { AddSpread(in c); AtPresent++; return; }
        long first = c.FirstStep;
        if (first >= _jobStart && !_worker!.HasReached(first)) return;
        if (_restarts >= RollbackBudget.MaxRestarts) { Abandon(step); return; }
        _restarts++;
        Restarts++;
        if (first < _jobStart) _jobStart = first;
        _worker!.Start(first);
    }

    /// <summary>Relances épuisées ou départ perdu : les corrections du travail vont au présent, l'historique rejoué à moitié est oublié.</summary>
    private void Abandon(long step)
    {
        for (int i = 0; i < _list!.Count; i++) AddSpread(_list[i]);
        AtPresent += _list.Count;
        _worker!.Cancel();
        _history!.ForgetBefore(step);
    }

    // ---- immédiat et bascule ---------------------------------------------------------------------------------------

    /// <summary>
    /// Les journaux de la piste sont <c>[ThreadStatic]</c> : leur stockage est alloué au premier accès d'un thread. Pris au premier pas de ce thread,
    /// pas à son premier rollback immédiat (0 octet par rollback).
    /// </summary>
    private void TakeJournalStorage()
    {
        ShadowRun.Unbind(_run!.Bind());
        _journalThread = Environment.CurrentManagedThreadId;
    }

    private void Resimulate(long start, long step)
    {
        var before = _run!.Bind();
        try
        {
            _run.Begin(start);
            for (long s = start; s < step; s++) _run.Step(s);
            _run.CopyState(_scratch!);
        }
        finally { ShadowRun.Unbind(before); }
        _player.LoadState(_scratch!);
    }

    /// <summary>L'état du joueur est celui du début du pas : son contact en attente reçoit les corrections qui le visent, et l'entrée suit la ligne corrigée.</summary>
    private void FinishSwitch(PlayerHistory history, long step)
    {
        PendingContactState pending = _list!.Apply(step, history.PendingOf(step));
        _player.WritePendingContact(in pending);
        history.PendingOf(step) = pending;
        _player.SaveState(history.StateOf(step));
        LastSwitchStep = step;
        Switches++;
    }
}
