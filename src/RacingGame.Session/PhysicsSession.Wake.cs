using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Aero;

namespace RacingGame.Session;

/// <summary>Wake of the cars on each other (plan 110, contract "Sillage"): computed in the serial phase, before the cars step.</summary>
public sealed partial class PhysicsSession
{
    /// <summary>Wake sub-cadence target (Hz): above it, the wakes are computed every <c>Rate / 250</c> steps and held in between.</summary>
    internal const int WakeFrequencyHz = 250;

    // Index 0 is the player, then the opponents. Allocated once by the first AddOpponent.
    private AeroWake[] _wakes = [];
    private float[] _wakeAreaM2 = [], _wakeFrontAxleM = [], _wakeRearAxleM = [];
    private bool[] _wakeGeometryKnown = [];
    private bool _wakesStale = true;
    private Vector3[] _wakeWind = [];
    private Vector3[] _wakePosition = [], _wakeForward = [], _wakeAxis = [];
    private float[] _wakeRoot = [];

    /// <summary>Wake field settings; the defaults of the contract. Call before the loop runs.</summary>
    internal AeroWakeSettings WakeSettings { get; set; }

    /// <summary>Steps between two wake computations: 1 up to 250 Hz, then <c>Rate / 250</c> (phase 0 on the session step index).</summary>
    private int WakeInterval => Math.Max(1, Rate.FrequencyHz / WakeFrequencyHz);

    /// <summary>Wind of each car, advected by the mean wind from the position of its previous step (contract "vent advecté"); the wake reads it too.</summary>
    private void ApplyWind(long tick)
    {
        if (_wind is not { } wind) return;
        double t = tick / (double)Rate.FrequencyHz;
        System.Numerics.Vector3 velocity = wind.EvaluateAt(t, _playerStep.State.PositionMeters).VelocityMps;
        if (_wakeWind.Length > 0) _wakeWind[0] = velocity;
        if (solver is IWindReceiver player) player.SetWind(velocity);
        for (int i = 0; i < _opponentCount; i++)
        {
            Vector3 local = wind.EvaluateAt(t, _opponentResults[i].State.PositionMeters).VelocityMps;
            _wakeWind[i + 1] = local;
            if (_opponentSolvers[i] is IWindReceiver opponent) opponent.SetWind(local);
        }
    }

    /// <summary>Wake held for car <paramref name="car"/> (0 the player, then the opponents): controls and diagnostics.</summary>
    internal AeroWake WakeOf(int car) => _wakes[car];

    private void AllocateWakeBuffers()
    {
        _wakes = new AeroWake[MaxOpponents + 1];
        _wakeAreaM2 = new float[MaxOpponents + 1];
        _wakeFrontAxleM = new float[MaxOpponents + 1];
        _wakeRearAxleM = new float[MaxOpponents + 1];
        _wakeGeometryKnown = new bool[MaxOpponents + 1];
        _wakePosition = new Vector3[MaxOpponents + 1];
        _wakeForward = new Vector3[MaxOpponents + 1];
        _wakeAxis = new Vector3[MaxOpponents + 1];
        _wakeRoot = new float[MaxOpponents + 1];
        _wakeWind = new Vector3[MaxOpponents + 1];
        Array.Fill(_wakes, AeroWake.CleanAir);
    }

    /// <summary>Constants of each car (body area, axle abscissas from the centre of mass), read once at <see cref="Reset"/>.</summary>
    private void RefreshWakeGeometry()
    {
        if (_opponentCount == 0) return;
        ReadWakeGeometry(0, _stepSource);
        for (int i = 0; i < _opponentCount; i++) ReadWakeGeometry(i + 1, _opponentStepSources[i]);
    }

    private void ReadWakeGeometry(int car, IVehicleStepSource? source)
    {
        _wakeGeometryKnown[car] = source is not null && source.TryReadWakeGeometry(out _wakeAreaM2[car], out _wakeFrontAxleM[car], out _wakeRearAxleM[car]);
    }

    private void ResetWakes()
    {
        if (_wakes.Length > 0) Array.Fill(_wakes, AeroWake.CleanAir);
        _wakesStale = true;
        RefreshWakeGeometry();
    }

    /// <summary>
    /// Wake of every car from the state of the previous step (player, then opponents by index): far-wake field of each other car at the
    /// front axle, the centre of mass and the rear axle of the follower, folded in index order. Serial, 0 allocation.
    /// </summary>
    internal void ComputeWakes()
    {
        int cars = _opponentCount + 1;
        AeroWakeSettings settings = WakeSettings;
        // Per car, once: position, forward axis, and for a leader the unit air velocity (zero when it casts no wake).
        for (int car = 0; car < cars; car++)
        {
            ref readonly VehicleStepResult result = ref FieldOf(car);
            VehicleState state = result.State;
            _wakePosition[car] = state.PositionMeters;
            _wakeForward[car] = Vector3.Transform(Vector3.UnitX, state.Orientation);
            Vector3 air = state.LinearVelocityMps - _wakeWind[car];
            float speedSquared = air.LengthSquared();
            bool casts = _wakeGeometryKnown[car] && result.DragAreaM2 > 0f && speedSquared >= settings.MinSpeedMps * settings.MinSpeedMps;
            _wakeRoot[car] = _wakeGeometryKnown[car] ? MathF.Sqrt(_wakeAreaM2[car]) : 0f;
            _wakeAxis[car] = casts ? air / MathF.Sqrt(speedSquared) : Vector3.Zero;
        }
        // Cheap rejection of a pair on the centre of mass: behind the leader within the range (with the axle reach), and within ten
        // far-wake widths of its axis (exp(-50) of the central deficit). The three points go through the pure field otherwise.
        float root = 1f; // widest leader (largest body area) bounds the lateral reach
        for (int car = 0; car < cars; car++) root = MathF.Max(root, _wakeRoot[car]);
        float sigmaMax = settings.WidthFactor * root * MathF.Cbrt(1f + settings.RangeMeters / (settings.VirtualOriginFactor * root));
        float lateral2 = 100f * sigmaMax * sigmaMax;
        for (int follower = 0; follower < cars; follower++)
        {
            if (!_wakeGeometryKnown[follower]) { _wakes[follower] = AeroWake.CleanAir; continue; }
            Vector3 center = _wakePosition[follower], forward = _wakeForward[follower];
            float reach = MathF.Max(MathF.Abs(_wakeFrontAxleM[follower]), MathF.Abs(_wakeRearAxleM[follower])) + 1f;
            Vector3 front = center + forward * _wakeFrontAxleM[follower], rear = center + forward * _wakeRearAxleM[follower];
            float dFront = 0f, dCenter = 0f, dRear = 0f;
            for (int leader = 0; leader < cars; leader++)
            {
                Vector3 axis = _wakeAxis[leader];
                if (leader == follower || axis == Vector3.Zero) continue;
                Vector3 position = _wakePosition[leader];
                Vector3 delta = center - position;
                float x = -Vector3.Dot(delta, axis);
                if (x < -reach || x > settings.RangeMeters + reach) continue;
                if (delta.LengthSquared() - x * x > lateral2) continue;
                float leaderRoot = _wakeRoot[leader], drag = FieldOf(leader).DragAreaM2;
                dFront = AeroWakeField.Combine(settings.MaxDeficit, dFront, AeroWakeField.DeficitAlongAxis(front, position, axis, leaderRoot, drag, settings));
                dCenter = AeroWakeField.Combine(settings.MaxDeficit, dCenter, AeroWakeField.DeficitAlongAxis(center, position, axis, leaderRoot, drag, settings));
                dRear = AeroWakeField.Combine(settings.MaxDeficit, dRear, AeroWakeField.DeficitAlongAxis(rear, position, axis, leaderRoot, drag, settings));
            }
            _wakes[follower] = dFront > 0f || dCenter > 0f || dRear > 0f ? new AeroWake(1f, 1f, dFront, dCenter, dRear) : AeroWake.CleanAir;
        }
        _wakesStale = false;
    }

    private ref readonly VehicleStepResult FieldOf(int car) =>
        ref car == 0 ? ref _playerStep : ref _opponentResults[car - 1];

    /// <summary>Computes the wakes at the start of a step: every step up to 250 Hz, then at phase 0 of the sub-cadence (held in between).</summary>
    private void ComputeWakesIfDue()
    {
        if (_opponentCount == 0) return;
        if (_wakesStale || _tick % WakeInterval == 0) ComputeWakes();
    }
}
