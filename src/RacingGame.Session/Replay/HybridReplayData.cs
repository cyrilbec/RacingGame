using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Replay;

/// <summary>A car of the recorded race: identity and geometry (raw bytes of its <see cref="CarDescription"/>).</summary>
public sealed record HybridParticipant(byte ParticipantId, string VehicleId, string LiveryId, string VehicleConfigSha256, byte[] CarDescription)
{
    public static byte[] ToBytes(in CarDescription description) =>
        MemoryMarshal_AsBytes(in description);

    public static CarDescription FromBytes(ReadOnlySpan<byte> bytes) =>
        bytes.Length == Unsafe.SizeOf<CarDescription>()
            ? System.Runtime.InteropServices.MemoryMarshal.Read<CarDescription>(bytes)
            : throw new InvalidDataException("Description de voiture de taille inattendue.");

    private static byte[] MemoryMarshal_AsBytes(in CarDescription description)
    {
        byte[] bytes = new byte[Unsafe.SizeOf<CarDescription>()];
        System.Runtime.InteropServices.MemoryMarshal.Write(bytes, in description);
        return bytes;
    }
}

[InlineArray(Fields)]
public struct HybridShortFields
{
    public const int Fields = 43;
    private short _element0;
}

/// <summary>
/// One car at one sampled step, quantized: position in 1/1 024 m, then in <see cref="Rest"/> the quaternion (x 32 767), the linear velocity (x 100),
/// the angular velocity (x 1 000), the wheel speed (x 10), steer (x 10 000), suspension (x 10 000), spray (x 100), water depth (x 10 000),
/// off-road share (x 255), flags, broken-wheel mask and crush of the ten zones (x 10 000).
/// </summary>
public struct HybridStateSample
{
    public const int QuaternionAt = 0, LinearAt = 4, AngularAt = 7, WheelSpeedAt = 10, SteerAt = 14, SuspensionAt = 18, SprayAt = 22, DepthAt = 26,
        OffRoadAt = 30, FlagsAt = 31, BrokenAt = 32, CrushAt = 33;
    // Scales (units per SI unit): the revision of the quantization that keeps the pose well under 1 cm and a replay under the size thresholds.
    public const float QuaternionScale = 8191f, LinearScale = 20f, AngularScale = 100f, WheelSpeedScale = 2f, SteerScale = 1000f, SuspensionScale = 1000f,
        SprayScale = 10f, DepthScale = 1000f, OffRoadScale = 255f, CrushScale = 1000f, PositionScale = 1024f;
    public const byte WetFlag = 1, BrakeLightFlag = 2, SplitterFlag = 4, WingFlag = 8;

    public int Step;
    public byte Car;
    /// <summary>Station of the car along the road when it was sampled (m), NaN if unknown; not written in the file, it serves the selection of the track effects.</summary>
    public float Station;
    public int PositionX, PositionY, PositionZ;
    public HybridShortFields Rest;

    public static HybridStateSample Quantize(int step, byte car, in OpponentState state, Vector3 angularVelocity)
    {
        HybridStateSample s = default;
        s.Step = step;
        s.Car = car;
        s.PositionX = Position(state.PositionMeters.X);
        s.PositionY = Position(state.PositionMeters.Y);
        s.PositionZ = Position(state.PositionMeters.Z);
        Quaternion q = state.Orientation;
        s.Rest[QuaternionAt] = Q(q.X, QuaternionScale); s.Rest[QuaternionAt + 1] = Q(q.Y, QuaternionScale);
        s.Rest[QuaternionAt + 2] = Q(q.Z, QuaternionScale); s.Rest[QuaternionAt + 3] = Q(q.W, QuaternionScale);
        Vector3 v = state.LinearVelocityMps;
        s.Rest[LinearAt] = Q(v.X, LinearScale); s.Rest[LinearAt + 1] = Q(v.Y, LinearScale); s.Rest[LinearAt + 2] = Q(v.Z, LinearScale);
        s.Rest[AngularAt] = Q(angularVelocity.X, AngularScale); s.Rest[AngularAt + 1] = Q(angularVelocity.Y, AngularScale); s.Rest[AngularAt + 2] = Q(angularVelocity.Z, AngularScale);
        Four(ref s, WheelSpeedAt, state.WheelSpeedsRadPerSec, WheelSpeedScale);
        Four(ref s, SteerAt, state.WheelSteerRad, SteerScale);
        Four(ref s, SuspensionAt, state.SuspensionMeters, SuspensionScale);
        Four(ref s, SprayAt, state.WaterSprayKgPerS, SprayScale);
        Four(ref s, DepthAt, state.WaterDepthMeters, DepthScale);
        s.Rest[OffRoadAt] = Q(Math.Clamp(state.OffRoadShare01, 0f, 1f), OffRoadScale);
        s.Rest[FlagsAt] = (short)((state.WetTarmac ? WetFlag : 0) | (state.BrakeLightOn ? BrakeLightFlag : 0) |
            (state.SplitterDetached ? SplitterFlag : 0) | (state.WingDetached ? WingFlag : 0));
        s.Rest[BrokenAt] = state.BrokenWheelMask;
        for (int zone = 0; zone < DamageZoneValues.Length; zone++) s.Rest[CrushAt + zone] = Q(state.CrushMeters[zone], CrushScale);
        return s;
    }

    /// <summary>The state back from the quantized values (quaternion renormalized); the angular velocity is returned apart.</summary>
    public readonly OpponentState Dequantize(out Vector3 angularVelocity)
    {
        Quaternion q = new(Rest[QuaternionAt] / QuaternionScale, Rest[QuaternionAt + 1] / QuaternionScale, Rest[QuaternionAt + 2] / QuaternionScale, Rest[QuaternionAt + 3] / QuaternionScale);
        float length = q.Length();
        q = length > 1e-6f ? new Quaternion(q.X / length, q.Y / length, q.Z / length, q.W / length) : Quaternion.Identity;
        angularVelocity = new Vector3(Rest[AngularAt], Rest[AngularAt + 1], Rest[AngularAt + 2]) / AngularScale;
        DamageZoneValues crush = default;
        for (int zone = 0; zone < DamageZoneValues.Length; zone++) crush[zone] = Rest[CrushAt + zone] / CrushScale;
        int flags = Rest[FlagsAt];
        return new OpponentState(
            new Vector3(PositionX, PositionY, PositionZ) / PositionScale, q, new Vector3(Rest[LinearAt], Rest[LinearAt + 1], Rest[LinearAt + 2]) / LinearScale,
            Read4(WheelSpeedAt, WheelSpeedScale), Read4(SteerAt, SteerScale), Read4(SuspensionAt, SuspensionScale))
        {
            WaterSprayKgPerS = Read4(SprayAt, SprayScale),
            WaterDepthMeters = Read4(DepthAt, DepthScale),
            OffRoadShare01 = Rest[OffRoadAt] / OffRoadScale,
            WetTarmac = (flags & WetFlag) != 0,
            BrakeLightOn = (flags & BrakeLightFlag) != 0,
            SplitterDetached = (flags & SplitterFlag) != 0,
            WingDetached = (flags & WingFlag) != 0,
            CrushMeters = crush,
            BrokenWheelMask = (byte)Rest[BrokenAt],
        };
    }

    private readonly Vector4 Read4(int at, float scale) => new(Rest[at] / scale, Rest[at + 1] / scale, Rest[at + 2] / scale, Rest[at + 3] / scale);

    private static void Four(ref HybridStateSample s, int at, Vector4 v, float scale)
    {
        s.Rest[at] = Q(v.X, scale); s.Rest[at + 1] = Q(v.Y, scale); s.Rest[at + 2] = Q(v.Z, scale); s.Rest[at + 3] = Q(v.W, scale);
    }

    private static int Position(float meters) => (int)Math.Clamp(MathF.Round(meters * PositionScale), int.MinValue, int.MaxValue);

    private static short Q(float value, float scale) =>
        float.IsFinite(value) ? (short)Math.Clamp(MathF.Round(value * scale), short.MinValue, short.MaxValue) : (short)0;
}

/// <summary>The waiting contact of the player after the resolution of the step <see cref="Step"/>.</summary>
public readonly record struct HybridContactEntry(long Step, PendingContactState State);

/// <summary>The cells the other cars wrote when a batch of track effects was applied at <see cref="Step"/>, read after the application.</summary>
public sealed record HybridEffectEntry(long Step, int[] RubberCells, RubberCell[] Rubber, int[] WaterCells, WaterCell[] Water);

/// <summary>The wake the player is in (drag and downforce factors, deficits), held from <see cref="Step"/> until the next entry. It comes from the other cars at the 1 kHz step, which the sampled states do not give back.</summary>
public readonly record struct HybridWakeEntry(long Step, AeroWake Wake);

/// <summary>The state of the solver of the player, after a rollback switch at the start of the step <see cref="Step"/> (loaded, waiting contact rewritten): the replay loads it there, before the step.</summary>
public readonly record struct HybridCorrectionEntry(long Step, byte[] State);

/// <summary>
/// A mobile object the other cars touched at <see cref="Step"/>, as it stands after their contacts and before the update of the world (format 9): the velocities and the
/// normal impulse the contacts of every car added up. The pose does not change in a contact; the body is awake, its rest time zero.
/// </summary>
public readonly record struct HybridMobileEntry(long Step, int Index, Vector3 Velocity, Vector3 AngularVelocity, float NormalImpulse);

/// <summary>
/// A tire barrier resolved at <see cref="Step"/> with the contact of another car (format 9): the compression and the peak it ends with and, when the player took part in the
/// support, the impulse it received at <see cref="Point"/>. The replay applies them instead of resolving the barrier. Entries are in the order of the resolution.
/// </summary>
public readonly record struct HybridBarrierEntry(long Step, int Index, float Compression, float Peak, bool HasPlayerImpulse, Vector3 Point, Vector3 Impulse);

/// <summary>What a hybrid replay holds besides the commands of the player: participants, sampled states, contacts of the player, effects on the track, wake of the player.</summary>
public sealed class HybridReplayData(int stateIntervalSteps, IReadOnlyList<HybridParticipant> participants, HybridStateSample[] states,
    HybridContactEntry[] contacts, HybridEffectEntry[] effects, HybridWakeEntry[]? wakes = null, HybridCorrectionEntry[]? corrections = null,
    HybridMobileEntry[]? mobiles = null, HybridBarrierEntry[]? barriers = null)
{
    public int StateIntervalSteps { get; } = stateIntervalSteps;
    public IReadOnlyList<HybridParticipant> Participants { get; } = participants;
    public HybridStateSample[] States { get; } = states;
    public HybridContactEntry[] Contacts { get; } = contacts;
    public HybridEffectEntry[] Effects { get; } = effects;
    public HybridWakeEntry[] Wakes { get; } = wakes ?? [];
    /// <summary>Format 8: the rollback switches of the player, in step order.</summary>
    public HybridCorrectionEntry[] Corrections { get; } = corrections ?? [];
    /// <summary>Format 9: the mobile objects the other cars touched, in step order.</summary>
    public HybridMobileEntry[] Mobiles { get; } = mobiles ?? [];
    /// <summary>Format 9: the tire barriers the other cars took part in, in step then resolution order.</summary>
    public HybridBarrierEntry[] Barriers { get; } = barriers ?? [];

    public bool IsEmpty => Participants.Count == 0 && States.Length == 0 && Contacts.Length == 0 && Effects.Length == 0 && Wakes.Length == 0 && Corrections.Length == 0 && Mobiles.Length == 0 && Barriers.Length == 0;

    /// <summary>One sample of the player every round(Hz / 60) steps; the other cars are sampled as their motion asks.</summary>
    public static int IntervalFor(int hz) => Math.Max(1, (int)MathF.Round(hz / 60f));
}
