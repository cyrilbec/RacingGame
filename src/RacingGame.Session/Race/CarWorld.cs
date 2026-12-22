using System.Numerics;
using RacingGame.Physics.Components.Aero;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>
/// The cars stepped after the player: their solvers, drivers and last results, the scheduler of the new physics mode, the workers and the
/// water journals. Owned by a <see cref="PhysicsSession"/>, which delegates every opponent operation to it. The track states (water, rubber) are shared, not owned.
/// </summary>
public sealed partial class CarWorld(SimulationRate rate, ITrackQuery? assistTrack = null) : IDisposable
{
    /// <summary>Maximum number of cars.</summary>
    public const int MaxCars = 31;

    // Arrays allocated by the first Add (composition), never per step.
    private IVehicleSimulation[] _opponentSolvers = [];
    private IDriverCommandSource[] _opponentSources = [];
    private VehicleSpawn[] _opponentSpawns = [];
    private VehicleStepResult[] _opponentResults = [];
    private DriverInputs[] _lastCommands = [];
    private IVehicleStepSource?[] _opponentStepSources = [];
    private IChassisCollisionBody?[] _bodies = [];
    private Vector3[] _boundCenters = [];
    private float[] _boundRadii = [];
    private int[] _stepCounts = [];
    private int _opponentCount;
    private long _attempt;
    // Aero wake of each car (index 0 is the player), owned by the session; read by the light step.
    private AeroWake[] _wakes = [];
    private TrackWaterState? _trackWater;
    private TrackRubberState? _trackRubber;

    // Planification à 550 Hz des adversaires du mode nouveau (C2) ; null tant qu'aucun adversaire n'en est : la session est alors celle d'avant.
    private OpponentScheduler? _scheduler;

    /// <summary>Planification des adversaires du mode nouveau, null sans eux (contrôles).</summary>
    internal OpponentScheduler? Scheduler => _scheduler;

    /// <summary>Last command of the driver of car <paramref name="i"/> (published with its state, for the prediction of the clients).</summary>
    public ref readonly DriverInputs LastCommand(int i) => ref _lastCommands[i];

    /// <summary>Number of cars.</summary>
    public int Count => _opponentCount;

    /// <summary>Simulation rate of the world.</summary>
    public SimulationRate Rate => rate;

    /// <summary>
    /// True: the cars never write into the shared water and rubber; their wheel passes and deposits go to the journals of the batch given by
    /// <see cref="UseEffectsBatch"/> (the server's world). False: they write as before, the session solo.
    /// </summary>
    public bool DeferTrackEffects { get; set; }

    /// <summary>True when a water or rubber state is shared with the cars.</summary>
    public bool HasTrackState => _trackWater is not null || _trackRubber is not null;

    /// <summary>The batch that receives the journals of the next steps; set between two steps.</summary>
    public void UseEffectsBatch(TrackEffectsBatch? batch) => _effects = batch;

    private TrackEffectsBatch? _effects;

    /// <summary>Adds a car stepped after the player, in the order of addition. Its solver must share the track of the player with <c>AdvancesTrackState = false</c>.</summary>
    public void Add(IVehicleSimulation solver, IDriverCommandSource driver, in VehicleSpawn spawn)
    {
        ArgumentNullException.ThrowIfNull(solver);
        ArgumentNullException.ThrowIfNull(driver);
        if (_opponentCount >= MaxCars) throw new InvalidOperationException($"At most {MaxCars} opponents.");
        // A world without session (the server of the race) reads clean air; a session replaces it by its own wakes (UseWakes).
        if (_wakes.Length == 0) { _wakes = new AeroWake[MaxCars + 1]; Array.Fill(_wakes, AeroWake.CleanAir); }
        if (_opponentSolvers.Length == 0)
        {
            _opponentSolvers = new IVehicleSimulation[MaxCars];
            _opponentSources = new IDriverCommandSource[MaxCars];
            _opponentSpawns = new VehicleSpawn[MaxCars];
            _opponentResults = new VehicleStepResult[MaxCars];
            _lastCommands = new DriverInputs[MaxCars];
            _opponentStepSources = new IVehicleStepSource?[MaxCars];
            _bodies = new IChassisCollisionBody?[MaxCars];
            _boundCenters = new Vector3[MaxCars];
            _boundRadii = new float[MaxCars];
            _stepCounts = new int[MaxCars];
            AllocateBuffers();
        }
        _bodies[_opponentCount] = solver as IChassisCollisionBody;
        _opponentSolvers[_opponentCount] = solver;
        _opponentStepSources[_opponentCount] = solver as IVehicleStepSource;
        _opponentSources[_opponentCount] = driver;
        if (_trackWater is not null) driver.BindTrackState(_trackWater);
        if (_raceView is not null) driver.BindRaceView(_raceView, _firstViewId + _opponentCount);
        _opponentSpawns[_opponentCount] = spawn;
        ScheduleIfNewMode(solver, _opponentCount);
        _opponentCount++;
    }

    private void ScheduleIfNewMode(IVehicleSimulation opponentSolver, int index)
    {
        if (opponentSolver is IPhysicsModelSource { PhysicsModelRevision: > PhysicsModelRevision.Historical })
            (_scheduler ??= new OpponentScheduler(rate.FrequencyHz, MaxCars)).Schedule(index);
        // Phase de la sous-cadence thermique : indice de grille (le joueur est 0) modulo N (C2). Le joueur garde la phase 0.
        if (opponentSolver is ITireAmbientReceiver receiver) receiver.SetTireSubRatePhase(index + 1, rate.FrequencyHz);
    }

    /// <summary>Registers the water and rubber of the stage, shared with the player; the cluster geometry is derived from them.</summary>
    public void ConfigureTrack(TrackWaterState? water, TrackRubberState? rubber)
    {
        _trackWater = water;
        _trackRubber = rubber;
        for (int i = 0; i < _opponentCount; i++) _opponentSources[i].BindTrackState(water);
        RefreshClusterGeometry();
    }

    private RaceView? _raceView;
    private int _firstViewId = 1;

    /// <summary>True when a driver reads the view of the race (<see cref="IDriverCommandSource.UsesRaceView"/>): the server then builds it.</summary>
    public bool WantsRaceView
    {
        get
        {
            for (int i = 0; i < _opponentCount; i++)
                if (_opponentSources[i].UsesRaceView) return true;
            return false;
        }
    }

    /// <summary>Hands the view of the race to the drivers, the car <c>i</c> being the participant <paramref name="firstParticipantId"/> + <c>i</c>; a driver added later receives it at its addition.</summary>
    public void UseRaceView(RaceView? view, int firstParticipantId = 1)
    {
        _raceView = view;
        _firstViewId = firstParticipantId;
        for (int i = 0; i < _opponentCount; i++) _opponentSources[i].BindRaceView(view, firstParticipantId + i);
    }

    /// <summary>Wake of each car, owned by the session (index 0 is the player): set once, when the first car is added.</summary>
    internal void UseWakes(AeroWake[] wakes) => _wakes = wakes;

    /// <summary>Steps every car to <paramref name="nextTick"/> with the same observation as the player (same step, same assist track).</summary>
    public void Advance(long nextTick) => AdvanceOpponents(nextTick);

    /// <summary>Puts every car at its spawn for the attempt <paramref name="attempt"/>. Creates the worker threads on the first call.</summary>
    public void Reset(long attempt)
    {
        _footprintsStale = true;
        EnsureWorkerThreads();
        _attempt = attempt;
        ContactCount = 0;
        for (int i = 0; i < _opponentCount; i++)
        {
            _opponentSources[i].Reset();
            VehicleFrame opponentFrame = _opponentSolvers[i].Reset(in _opponentSpawns[i]);
            _opponentResults[i] = VehicleStepResult.From(in opponentFrame);
        }
        _scheduler?.Reset();
    }

    /// <summary>Marks the footprints stale after a restored snapshot and rereads the held state of the scheduled cars.</summary>
    internal void AfterLoad()
    {
        _footprintsStale = true;
        RefreshScheduledOpponents();
    }

    // Un adversaire du mode nouveau garde son dernier état publié entre deux de ses pas : il se relit du solveur restauré.
    private void RefreshScheduledOpponents()
    {
        for (int i = 0; i < _opponentCount; i++)
            if (_scheduler?.IsScheduled(i) == true && _opponentStepSources[i] is { } stepSource)
            {
                VehicleFrame frame = stepSource.ReadFrame();
                _opponentResults[i] = VehicleStepResult.From(in frame);
            }
    }

    /// <summary>Collision body of car <paramref name="i"/>, null for a solver without chassis spheres.</summary>
    public IChassisCollisionBody? Body(int i) => _bodies[i];

    /// <summary>Center of the bounding sphere of car <paramref name="i"/> as of the last resolution.</summary>
    public Vector3 BoundCenter(int i) => _boundCenters[i];

    /// <summary>Radius of the bounding sphere of car <paramref name="i"/> as of the last resolution; negative for a body without spheres.</summary>
    public float BoundRadius(int i) => _boundRadii[i];

    /// <summary>Number of physics steps car <paramref name="i"/> has really done (a scheduled car skips some ticks): an impulse applied to it is included in its state once this count has moved.</summary>
    public int StepCount(int i) => _stepCounts[i];

    /// <summary>Hands an impulse sent by another resolver to car <paramref name="i"/>; it acts at the start of the car's next step. False when the car cannot take it.</summary>
    public bool ApplyExternalImpulse(int i, Vector3 linearNs, Vector3 angularNms, Vector3 shiftMeters)
    {
        if ((uint)i >= (uint)_opponentCount || _opponentSolvers[i] is not IExternalImpulseTarget target) return false;
        target.ApplyExternalImpulse(linearNs, angularNms, shiftMeters);
        return true;
    }

    /// <summary>Number of car pairs in closing contact resolved since the last <see cref="Reset"/>.</summary>
    public long ContactCount { get; private set; }

    /// <summary>Resolves the contacts between the cars of the world only (the player is not part of it); returns the pairs in closing contact.</summary>
    public int ResolveContacts()
    {
        if (_opponentCount < 2) return 0;
        int pairs = CarContactSolver.Resolve(_bodies, _boundCenters, _boundRadii, _opponentCount);
        ContactCount += pairs;
        return pairs;
    }

    internal IVehicleSimulation Solver(int i) => _opponentSolvers[i];
    internal IVehicleStepSource? StepSource(int i) => _opponentStepSources[i];
    public ref VehicleStepResult Result(int i) => ref _opponentResults[i];

    /// <summary>Writes the published state of each car, in order of addition.</summary>
    public void FillStates(Span<OpponentState> destination)
    {
        for (int i = 0; i < _opponentCount; i++) destination[i] = OpponentState.From(in _opponentResults[i]);
    }

    // Snapshot parts: the solvers by index, then the scheduler. A part that does not implement the contract writes nothing.

    /// <summary>Size of the solvers' state.</summary>
    public int SolversStateSize
    {
        get
        {
            int size = 0;
            for (int i = 0; i < _opponentCount; i++) if (_opponentSolvers[i] is ISimulationStateStore store) size += store.StateSizeBytes;
            return size;
        }
    }

    /// <summary>Writes the solvers' state; returns the bytes written.</summary>
    public int SaveSolvers(Span<byte> destination)
    {
        int offset = 0;
        for (int i = 0; i < _opponentCount; i++)
        {
            if (_opponentSolvers[i] is not ISimulationStateStore store) continue;
            store.SaveState(destination[offset..]);
            offset += store.StateSizeBytes;
        }
        return offset;
    }

    /// <summary>Reads the solvers' state; returns the bytes read.</summary>
    public int LoadSolvers(ReadOnlySpan<byte> source)
    {
        int offset = 0;
        for (int i = 0; i < _opponentCount; i++)
        {
            if (_opponentSolvers[i] is not ISimulationStateStore store) continue;
            store.LoadState(source[offset..]);
            offset += store.StateSizeBytes;
        }
        return offset;
    }

    /// <summary>Size of the scheduler's state, 0 without a scheduled car.</summary>
    public int SchedulerStateSize => _scheduler?.StateSizeBytes ?? 0;

    /// <summary>Writes the scheduler's state; returns the bytes written.</summary>
    public int SaveScheduler(Span<byte> destination)
    {
        if (_scheduler is not { } scheduler) return 0;
        scheduler.SaveState(destination);
        return scheduler.StateSizeBytes;
    }

    /// <summary>Reads the scheduler's state; returns the bytes read.</summary>
    public int LoadScheduler(ReadOnlySpan<byte> source)
    {
        if (_scheduler is not { } scheduler) return 0;
        scheduler.LoadState(source);
        return scheduler.StateSizeBytes;
    }
}
