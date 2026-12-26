using System.Collections.Concurrent;
using System.Numerics;
using RacingGame.ForceFeedback;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Host.Workshop;

/// <summary>Ce que le traitement du retour de force prend d'un réglage : poids rapporté à celui du fichier chargé, mécanique de direction, réglages du joueur imposés.</summary>
internal sealed record WorkshopTuning(float WeightRatio, SteeringSystemSpecs? System, WorkshopMix? Mix);

/// <summary>
/// La voiture du joueur dans une partie ouverte avec l'atelier : deux réglages (A, B) du même véhicule, échangés entre deux pas avec tout leur
/// état, et retour à un état retenu. Les demandes viennent d'un autre thread ; tout le reste se passe sur celui de la simulation.
/// </summary>
internal sealed class WorkshopCar : IVehicleSimulation, IVehicleStepSource, IPhysicsTelemetrySource, ISimulationStateStore, IWheelContactBody, IWindReceiver,
    ITireAmbientReceiver, IDrivelineSource, IContactSource
{
    /// <summary>Voiture figée après un retour, le temps de remettre les mains et les pieds en place.</summary>
    public const float HoldSeconds = 1.5f;
    /// <summary>Durée couverte par le retour en arrière, et pas de ses états.</summary>
    public const float HistorySeconds = 30f, HistoryStepSeconds = .25f;
    private const float TorqueBlendSeconds = .04f, TorqueReturnSeconds = .3f;
    private const int PointCapacity = 1 << 12;

    private readonly VehicleSimulator?[] _cars = new VehicleSimulator?[2];
    private readonly WorkshopTuning[] _tunings = [new(1f, null, null), new(1f, null, null)];
    private readonly ConcurrentQueue<Action> _requests = new();
    private readonly Action<string> _report;
    private readonly byte[] _swap, _mark;
    private readonly byte[][] _history;
    private readonly int _hz, _historySteps;
    private readonly WorkshopPoint[] _points = new WorkshopPoint[PointCapacity];
    private long _written, _read;

    private VehicleSimulator _car;
    private int _active;
    private bool _marked, _jumped, _torqueJump;
    private int _historyCount, _historyNext, _sinceHistory, _hold;
    private VehicleStepResult _last;
    private DriverInputs _inputs;
    private long _step;
    private float _presence = 1f, _torqueOffset, _lastTorque;
    private Vector3 _wind;
    private (float Air, float Road)? _ambient;
    private (int Index, int Hz)? _phase;
    private WorkshopTuning _tuning;
    private float _outputNm;

    /// <param name="report">Résultat d'une demande, en clair ; appelé sur le thread de simulation.</param>
    public WorkshopCar(VehicleSimulator car, SimulationRate rate, WorkshopTuning tuning, Action<string> report)
    {
        _cars[0] = _car = car;
        _tuning = _tunings[0] = tuning;
        _report = report;
        _hz = rate.FrequencyHz;
        _historySteps = Math.Max(1, (int)(HistoryStepSeconds * _hz));
        (_swap, _mark) = (new byte[car.StateSizeBytes], new byte[car.StateSizeBytes]);
        _history = [.. Enumerable.Range(0, (int)(HistorySeconds / HistoryStepSeconds)).Select(_ => new byte[car.StateSizeBytes])];
    }

    /// <summary>Remet la boîte de commande sur le rapport de l'état repris.</summary>
    public Action<int>? SyncGear { get; set; }
    public WorkshopTuning Tuning => Volatile.Read(ref _tuning);
    public int ActiveSlot => Volatile.Read(ref _active);
    /// <summary>Dernière consigne à la base (N·m), écrite par le traitement du retour de force.</summary>
    public float OutputNm { set => Volatile.Write(ref _outputNm, value); }

    // ---- demandes, de n'importe quel thread ----

    /// <summary>Installe la voiture d'un réglage ; prise en compte aussitôt si ce réglage roule.</summary>
    public void SetCar(int slot, VehicleSimulator car, WorkshopTuning tuning) => _requests.Enqueue(() =>
    {
        if (car.StateSizeBytes != _swap.Length)
        {
            _report("Ce changement modifie la structure de la voiture : relance la partie pour l'essayer.");
            return;
        }
        (_cars[slot], _tunings[slot]) = (car, tuning);
        if (slot == _active) Swap(slot);
    });

    public void Use(int slot) => _requests.Enqueue(() => { if (_cars[slot] is not null && slot != _active) Swap(slot); });

    public void Mark() => _requests.Enqueue(() =>
    {
        _car.SaveState(_mark);
        _marked = true;
        _report("Point de retour retenu");
    });

    public void Return() => _requests.Enqueue(() =>
    {
        if (_marked) Restore(_mark);
        else _report("Aucun point de retour retenu");
    });

    public void Rewind(float seconds) => _requests.Enqueue(() =>
    {
        int back = Math.Min(_historyCount, Math.Max(1, (int)MathF.Round(seconds / HistoryStepSeconds)));
        if (back == 0) return;
        _historyNext = (_historyNext - back + _history.Length) % _history.Length;
        _historyCount -= back;
        Restore(_history[_historyNext]);
    });

    /// <summary>Relevés parus depuis la dernière lecture (un seul lecteur) ; les plus anciens se perdent si le lecteur tarde.</summary>
    public int ReadPoints(Span<WorkshopPoint> destination)
    {
        long written = Volatile.Read(ref _written);
        // Marge : l'écrivain peut avancer pendant la copie.
        _read = Math.Max(_read, written - PointCapacity * 3 / 4);
        int count = (int)Math.Min(written - _read, destination.Length);
        for (int i = 0; i < count; i++) destination[i] = _points[(_read + i) % PointCapacity];
        _read += count;
        return count;
    }

    // ---- thread de simulation ----

    private void Swap(int slot)
    {
        VehicleSimulator next = _cars[slot]!;
        if (!ReferenceEquals(next, _car))
        {
            _car.SaveState(_swap);
            next.LoadState(_swap);
            _car = next;
            Inform();
        }
        Volatile.Write(ref _active, slot);
        Volatile.Write(ref _tuning, _tunings[slot]);
        _torqueJump = true;
    }

    /// <summary>Conditions que la session ne redonne pas à chaque pas et que l'état ne porte pas.</summary>
    private void Inform()
    {
        _car.SetWind(_wind);
        if (_ambient is { } ambient) _car.SetTireAmbient(ambient.Air, ambient.Road);
        if (_phase is { } phase) _car.SetTireSubRatePhase(phase.Index, phase.Hz);
    }

    private void Restore(byte[] state)
    {
        _car.LoadState(state);
        VehicleFrame frame = _car.ReadFrame();
        _last = VehicleStepResult.From(in frame);
        SyncGear?.Invoke(_last.State.Gear);
        _hold = (int)(HoldSeconds * _hz);
        _jumped = _torqueJump = true;
        _presence = 0f;
        _sinceHistory = 0;
    }

    private bool BeginStep()
    {
        while (_requests.TryDequeue(out Action? request)) request();
        if (_hold > 0)
        {
            _hold--;
            return false;
        }
        if (++_sinceHistory >= _historySteps)
        {
            _sinceHistory = 0;
            _car.SaveState(_history[_historyNext]);
            _historyNext = (_historyNext + 1) % _history.Length;
            _historyCount = Math.Min(_historyCount + 1, _history.Length);
        }
        return true;
    }

    private VehicleStepResult EndStep(in VehicleStepResult result, in DriverInputs inputs, float dt)
    {
        _step++;
        _inputs = inputs;
        _last = result;
        if (_hold == 0) _presence = MathF.Min(1f, _presence + dt / TorqueReturnSeconds);
        if (result.ForceFeedback is not { IsValid: true } torque) return result;
        // Le couple passe d'un réglage ou d'un état à l'autre en fondu : jamais de marche dans les mains.
        float wanted = torque.SteeringWheelTorqueNm * _presence;
        if (_torqueJump) _torqueOffset = _lastTorque - wanted;
        _torqueJump = false;
        _lastTorque = wanted + _torqueOffset;
        VehicleStepResult smooth = result with
        {
            ForceFeedback = torque with
            {
                SteeringWheelTorqueNm = _lastTorque, LateralNm = torque.LateralNm * _presence + _torqueOffset,
                VerticalNm = torque.VerticalNm * _presence, LongitudinalNm = torque.LongitudinalNm * _presence
            }
        };
        _torqueOffset *= MathF.Exp(-dt / TorqueBlendSeconds);
        return smooth;
    }

    public VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command) =>
        EndStep(BeginStep() ? _car.Advance(fixedDeltaSeconds, in command) : _last, in command, fixedDeltaSeconds);

    public VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command, in AeroWake wake) =>
        EndStep(BeginStep() ? _car.Advance(fixedDeltaSeconds, in command, in wake) : _last, in command, fixedDeltaSeconds);

    public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
    {
        Advance(fixedDeltaSeconds, in command);
        return _car.ReadFrame();
    }

    public VehicleFrame Reset(in VehicleSpawn spawn)
    {
        (_hold, _historyCount, _sinceHistory, _presence, _torqueOffset, _lastTorque, _jumped) = (0, 0, 0, 1f, 0f, 0f, false);
        VehicleFrame frame = _car.Reset(in spawn);
        Inform();
        return frame;
    }

    /// <summary>Télémétrie du pas ; absente une fois après un saut, pour que traces et chocs ne relient pas les deux endroits.</summary>
    public bool TryReadTelemetry(out PhysicsTelemetry telemetry)
    {
        telemetry = _car.ReadTelemetry();
        if (_step > 0 && _hold == 0)
        {
            ForceFeedbackOutput torque = _last.ForceFeedback.GetValueOrDefault();
            WorkshopPoint point = WorkshopPoint.Read(in torque, in telemetry, _last.State.Orientation, in _inputs, Volatile.Read(ref _outputNm), _step / (float)_hz);
            point.Slot = _active;
            _points[_written % PointCapacity] = point;
            Volatile.Write(ref _written, _written + 1);
        }
        if (!_jumped) return true;
        _jumped = false;
        return false;
    }

    public int StateSizeBytes => _car.StateSizeBytes;
    public void SaveState(Span<byte> destination) => _car.SaveState(destination);
    public void LoadState(ReadOnlySpan<byte> source) => _car.LoadState(source);
    public VehicleFrame ReadFrame() => _car.ReadFrame();
    public void ReadFootprint(out WheelFootprint footprint) => _car.ReadFootprint(out footprint);
    public bool TryReadWakeGeometry(out float bodyAreaM2, out float frontAxleMeters, out float rearAxleMeters) =>
        _car.TryReadWakeGeometry(out bodyAreaM2, out frontAxleMeters, out rearAxleMeters);
    public void ReadDriveline(out DrivelineSample sample) => _car.ReadDriveline(out sample);
    public void TakeContacts(out ContactSample sample) => _car.TakeContacts(out sample);
    public void SetWind(Vector3 velocityMps) => _car.SetWind(_wind = velocityMps);

    public void SetTireAmbient(float airC, float roadC)
    {
        _ambient = (airC, roadC);
        _car.SetTireAmbient(airC, roadC);
    }

    public void SetTireSubRatePhase(int gridIndex, int playerHz)
    {
        _phase = (gridIndex, playerHz);
        _car.SetTireSubRatePhase(gridIndex, playerHz);
    }

    public void ApplyContactImpulse(Vector3 worldPointMeters, Vector3 impulseNs) => _car.ApplyContactImpulse(worldPointMeters, impulseNs);
    public int CollisionSphereCount => _car.CollisionSphereCount;
    public void GetBoundingSphere(out Vector3 centerMeters, out float radiusMeters) => _car.GetBoundingSphere(out centerMeters, out radiusMeters);
    public void GetCollisionSphere(int index, out Vector3 centerMeters, out float radiusMeters, out float friction, out float restitution) =>
        _car.GetCollisionSphere(index, out centerMeters, out radiusMeters, out friction, out restitution);
    public Vector3 ContactVelocityAt(Vector3 worldPointMeters) => _car.ContactVelocityAt(worldPointMeters);
    public float InverseContactMass(Vector3 worldPointMeters, Vector3 direction) => _car.InverseContactMass(worldPointMeters, direction);
    public void ApplyContactPositionShift(Vector3 shiftMeters) => _car.ApplyContactPositionShift(shiftMeters);
    public int WheelContactCount => _car.WheelContactCount;
    public void GetWheelContact(int index, out Vector3 centerMeters, out Vector3 axle, out float radiusMeters, out float halfWidthMeters) =>
        _car.GetWheelContact(index, out centerMeters, out axle, out radiusMeters, out halfWidthMeters);
}
