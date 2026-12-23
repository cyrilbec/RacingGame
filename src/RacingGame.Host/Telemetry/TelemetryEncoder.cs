using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Race;
using L = RacingGame.Host.Telemetry.TelemetryLayout;

namespace RacingGame.Host.Telemetry;

/// <summary>Ce que le paquet porte en plus de <see cref="PublishedStep"/> : pause, niveaux du canal tactile, cadence et compteur.</summary>
internal readonly record struct TelemetryExtras(bool Paused, bool HapticValid, HapticLevels Haptic, int RateHz, uint Sequence);

/// <summary>
/// Écrit un <see cref="PublishedStep"/> dans le paquet de <see cref="TelemetryLayout"/>. Sans allocation après construction, appelé par le seul
/// thread de télémétrie : les accélérations sont la différence finie de la vitesse entre deux paquets consécutifs d'un même essai (moyenne sur
/// l'intervalle, sans la pesanteur), portée dans les axes de la caisse.
/// </summary>
internal sealed class TelemetryEncoder
{
    private static readonly int AbsActiveIndex = DashboardSignal.IndexOf(DashboardSignal.AbsActive);
    private static readonly int TcActiveIndex = DashboardSignal.IndexOf(DashboardSignal.TcActive);
    private static readonly int LimiterIndex = DashboardSignal.IndexOf(DashboardSignal.RevLimiter);
    private static readonly int PitLimiterIndex = DashboardSignal.IndexOf(DashboardSignal.PitLimiter);
    private static readonly int LapDeltaIndex = DashboardSignal.IndexOf(DashboardSignal.LapDeltaSeconds);

    private readonly byte[] _vehicleId = new byte[L.IdLength], _stageId = new byte[L.IdLength];
    private Vector3 _previousVelocity;
    private double _previousTime;
    private long _previousAttempt = -1;
    private Vector3 _acceleration;

    public TelemetryEncoder(string vehicleId, string stageId)
    {
        Encode(vehicleId, _vehicleId);
        Encode(stageId, _stageId);
    }

    /// <summary>Texte UTF-8 tronqué à 31 octets, terminé par un octet nul.</summary>
    private static void Encode(string text, byte[] destination)
    {
        int count = Encoding.UTF8.GetBytes(text.AsSpan(0, Math.Min(text.Length, destination.Length - 1)), destination.AsSpan(0, destination.Length - 1));
        destination.AsSpan(count).Clear();
    }

    public void Reset() => _previousAttempt = -1;

    public int Write(in PublishedStep step, in TelemetryExtras extras, byte[] packet)
    {
        Span<byte> p = packet.AsSpan(0, L.Size);
        p.Clear();
        PhysicsTelemetry t = step.Telemetry.GetValueOrDefault();
        bool diagnostics = step.Telemetry.HasValue;
        VehicleState state = step.Vehicle.State;
        VehiclePresentation presentation = step.Vehicle.Presentation;
        Quaternion orientation = state.Orientation.LengthSquared() > .5f ? Quaternion.Normalize(state.Orientation) : Quaternion.Identity;
        Quaternion inverse = Quaternion.Conjugate(orientation);

        UpdateAcceleration(in step, in state);
        Vector3 velocityBody = Vector3.Transform(state.LinearVelocityMps, inverse);
        Vector3 angularBody = Vector3.Transform(state.AngularVelocityRadPerSec, inverse);

        uint flags = L.FlagOnTrack;
        if (extras.Paused) flags |= L.FlagPaused;
        if (!diagnostics) flags |= L.FlagNoDiagnostics;
        if (diagnostics && t.Engine.Running) flags |= L.FlagEngineRunning;
        flags |= Signal(in presentation, AbsActiveIndex) ? L.FlagAbsActive : 0u;
        flags |= Signal(in presentation, TcActiveIndex) ? L.FlagTractionControlActive : 0u;
        flags |= Signal(in presentation, LimiterIndex) ? L.FlagRevLimiter : 0u;
        flags |= Signal(in presentation, PitLimiterIndex) ? L.FlagPitLimiter : 0u;
        if (step.Stage.IsRunning) flags |= L.FlagStageRunning;
        if (step.Stage.IsFinished) flags |= L.FlagStageFinished;
        if (step.Stage.DeltaSeconds is not null) flags |= L.FlagLapDeltaValid;
        if (step.Race.Active) flags |= L.FlagRaceActive;
        if (extras.HapticValid) flags |= L.FlagHapticValid;

        U32(p, L.OffMagic, L.Magic);
        U32(p, L.OffVersion, L.Version);
        U32(p, L.OffSize, L.Size);
        U32(p, L.OffSequenceStart, extras.Sequence);
        U32(p, L.OffRateHz, (uint)extras.RateHz);
        U32(p, L.OffFlags, flags);
        F64(p, L.OffSimulationTime, step.SimulationTimeSeconds);
        I64(p, L.OffTick, step.Tick);
        I64(p, L.OffAttempt, step.Attempt);

        F32(p, L.OffSpeed, state.LinearVelocityMps.Length());
        F32(p, L.OffRpm, state.EngineRpm);
        I32(p, L.OffGear, state.Gear);
        F32(p, L.OffThrottle, step.Throttle01);
        F32(p, L.OffBrake, step.Brake01);
        F32(p, L.OffClutch, step.Clutch01);
        F32(p, L.OffSteeringAngle, step.SteeringWheelAngleRad);
        float torque = step.Vehicle.ForceFeedback?.SteeringWheelTorqueNm ?? t.ForceFeedback?.SteeringWheelTorqueNm ?? 0f;
        F32(p, L.OffSteeringTorque, torque);
        F32(p, L.OffBoost, diagnostics ? Math.Max(0f, t.Engine.BoostAbsoluteBar - 1f) : 0f);
        F32(p, L.OffFuel, t.FuelLevelKg);
        F32(p, L.OffWaterTemp, t.WaterTempC);
        F32(p, L.OffOilTemp, t.OilTempC);
        F32(p, L.OffEngineTorque, t.Engine.AppliedCombustionTorqueNm);

        V3(p, L.OffAcceleration, Vector3.Transform(_acceleration, inverse));
        V3(p, L.OffAngularVelocity, angularBody);
        V3(p, L.OffAttitude, Attitude(orientation));
        V3(p, L.OffVelocityBody, velocityBody);
        V3(p, L.OffPosition, state.PositionMeters);

        Wheel(p, 0, in t.FrontLeft, in presentation);
        Wheel(p, 1, in t.FrontRight, in presentation);
        Wheel(p, 2, in t.RearLeft, in presentation);
        Wheel(p, 3, in t.RearRight, in presentation);
        Vector4 abs = diagnostics ? t.AbsBrakePressure : Vector4.One;
        for (int i = 0; i < 4; i++) F32(p, L.OffAbsPressure + 4 * i, Component(abs, i));
        F32(p, L.OffTractionFraction, diagnostics ? t.TractionTorqueFraction : 1f);
        if (t.Aero is { } aero)
        {
            F32(p, L.OffAirSpeed, aero.LocalAirVelocityMps.Length());
            F32(p, L.OffDynamicPressure, aero.DynamicPressurePa);
            F32(p, L.OffFrontDownforce, aero.FrontDownforceNewtons);
            F32(p, L.OffRearDownforce, aero.RearDownforceNewtons);
            F32(p, L.OffDrag, aero.DragNewtons);
            F32(p, L.OffAeroBeta, aero.BetaRadians);
        }

        Timing(p, in step);
        float lapDelta = 0f;
        if (step.Stage.DeltaSeconds is { } delta) lapDelta = (float)delta;
        F32(p, L.OffLapDelta, lapDelta);
        for (int i = 0; i < HapticLevels.Count; i++) F32(p, L.OffHaptic + 4 * i, extras.Haptic.Get(i));
        _vehicleId.CopyTo(p.Slice(L.OffVehicleId, L.IdLength));
        _stageId.CopyTo(p.Slice(L.OffStageId, L.IdLength));
        U32(p, L.OffSequenceEnd, extras.Sequence);
        return L.Size;
    }

    private void UpdateAcceleration(in PublishedStep step, in VehicleState state)
    {
        double time = step.SimulationTimeSeconds;
        if (step.Attempt != _previousAttempt || time <= _previousTime)
        {
            if (step.Attempt != _previousAttempt) _acceleration = Vector3.Zero;
        }
        else
        {
            double dt = time - _previousTime;
            _acceleration = dt > 1e-6 ? (state.LinearVelocityMps - _previousVelocity) / (float)dt : _acceleration;
        }
        _previousAttempt = step.Attempt;
        _previousTime = time;
        _previousVelocity = state.LinearVelocityMps;
    }

    private static void Timing(Span<byte> p, in PublishedStep step)
    {
        int laps = -1, total = 0;
        float progress = step.Stage.Progress;
        RaceStatus race = step.Race;
        uint raceState = 0;
        if (race.Active)
        {
            ReadOnlySpan<StandingsEntry> entries = race.Entries;
            for (int i = 0; i < Math.Min((int)race.Count, entries.Length); i++)
            {
                if (entries[i].Participant != 0) continue;
                laps = entries[i].LapsCompleted;
                progress = entries[i].LapProgress01;
                break;
            }
            total = race.TotalLaps;
            raceState = race.LocalFlags | ((uint)race.Phase << 8) | ((uint)race.LightsOn << 16);
        }
        I32(p, L.OffLapsCompleted, laps);
        I32(p, L.OffTotalLaps, total);
        F32(p, L.OffLapProgress, progress);
        F64(p, L.OffStageElapsed, step.Stage.ElapsedSeconds);
        F64(p, L.OffStageBest, step.Stage.BestSeconds ?? -1d);
        U32(p, L.OffRaceState, raceState);
    }

    private static void Wheel(Span<byte> p, int index, in WheelTelemetry w, in VehiclePresentation presentation)
    {
        int o = L.OffWheels + index * L.WheelStride;
        F32(p, o + L.WheelCompression, w.SuspensionCompressionMeters);
        F32(p, o + L.WheelSuspensionSpeed, w.SuspensionSpeedMps);
        F32(p, o + L.WheelLoad, w.NormalLoadNewtons);
        F32(p, o + L.WheelSlipRatio, w.LongitudinalSlipRatio);
        F32(p, o + L.WheelSlipAngle, w.SlipAngleRadians);
        F32(p, o + L.WheelSaturation, w.TireSaturation);
        F32(p, o + L.WheelTireTemp, Component(presentation.TireTemperatureC, index));
        F32(p, o + L.WheelTirePressure, Component(presentation.TirePressureBar, index));
        F32(p, o + L.WheelTireWear, Component(presentation.TireWear01, index));
        F32(p, o + L.WheelBrakeTemp, Component(presentation.BrakeDiscTemperatureC, index));
        F32(p, o + L.WheelSpin, Component(presentation.WheelSpeedsRadPerSec, index));
        F32(p, o + L.WheelSlideSpeed, w.SlideSpeedMps);
        F32(p, o + L.WheelLateralForce, w.LateralForceNewtons);
        F32(p, o + L.WheelLongitudinalForce, w.LongitudinalForceNewtons);
        I32(p, o + L.WheelSurface, (int)w.Surface);
        U32(p, o + L.WheelFlags, w.HasContact ? L.WheelFlagContact : 0u);
    }

    /// <summary>Lacet, tangage et roulis (rad) de la caisse dans le repère ISO 8855 : lacet positif vers la gauche, tangage positif nez vers le bas, roulis positif côté droit vers le bas.</summary>
    internal static Vector3 Attitude(Quaternion q)
    {
        float yaw = MathF.Atan2(2f * (q.W * q.Z + q.X * q.Y), 1f - 2f * (q.Y * q.Y + q.Z * q.Z));
        float pitch = MathF.Asin(Math.Clamp(2f * (q.W * q.Y - q.Z * q.X), -1f, 1f));
        float roll = MathF.Atan2(2f * (q.W * q.X + q.Y * q.Z), 1f - 2f * (q.X * q.X + q.Y * q.Y));
        return new Vector3(yaw, pitch, roll);
    }

    private static bool Signal(in VehiclePresentation presentation, int index) => presentation.Dashboard.TryGet(index, out float value) && value >= .5f;
    private static float Component(Vector4? v, int i) => v is { } value ? Component(value, i) : 0f;
    private static float Component(Vector4 v, int i) => i switch { 0 => v.X, 1 => v.Y, 2 => v.Z, _ => v.W };

    private static float Finite(float v) => float.IsFinite(v) ? v : 0f;
    private static void F32(Span<byte> p, int o, float v) => BinaryPrimitives.WriteSingleLittleEndian(p[o..], Finite(v));
    private static void F64(Span<byte> p, int o, double v) => BinaryPrimitives.WriteDoubleLittleEndian(p[o..], double.IsFinite(v) ? v : 0d);
    private static void I32(Span<byte> p, int o, int v) => BinaryPrimitives.WriteInt32LittleEndian(p[o..], v);
    private static void I64(Span<byte> p, int o, long v) => BinaryPrimitives.WriteInt64LittleEndian(p[o..], v);
    private static void U32(Span<byte> p, int o, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(p[o..], v);
    private static void V3(Span<byte> p, int o, Vector3 v)
    {
        F32(p, o, v.X); F32(p, o + 4, v.Y); F32(p, o + 8, v.Z);
    }
}
