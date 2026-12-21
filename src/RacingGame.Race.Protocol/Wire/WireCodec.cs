using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Race.Protocol;

/// <summary>Nature d'une trame (contrat-fil.md, section 1).</summary>
public enum WireKind : byte { CarDescription = 1, CarState = 2, Contact = 3, RaceEvent = 4, Clock = 5, Payload = 6 }

/// <summary>Résultat du décodage d'une trame.</summary>
public enum WireResult : byte { Ok = 0, Truncated = 1, UnknownKind = 2, BadValue = 3, TooLong = 4 }

/// <summary>
/// Encodage binaire d'un message en une trame (contrat-fil.md) : petit-boutiste, sans quantification, sans allocation. Trame = <see cref="WireKind"/>,
/// en-tête de 14 octets (de, vers, pas d'émission, séquence), corps. <c>DeliverAtStep</c> n'est pas transmis : le receveur le pose.
/// </summary>
public static class WireCodec
{
    public const ushort ProtocolVersion = 1;

    public const int HeaderBytes = 14;

    /// <summary>Taille de la plus grosse trame, signature comprise (charge utile maximale).</summary>
    public const int MaxFrameBytes = 14 + 1 + 18 + PayloadMessage.MaxPayloadBytes + 16;

    private const int PayloadFixedBytes = 1 + 8 + 4;

    // ---- Encodage.
    private static void Begin(ref WireWriter w, WireKind kind, in MessageHeader h)
    {
        w.Byte((byte)kind);
        w.Byte(h.From.Value);
        w.Byte(h.To.Value);
        w.Int64(h.EmitStep);
        w.UInt32(h.Sequence);
    }

    private static bool End(in WireWriter w, out int written)
    {
        written = w.Failed ? 0 : w.Position;
        return !w.Failed;
    }

    public static bool TryEncode(in CarDescriptionMessage m, Span<byte> destination, out int written)
    {
        WireWriter w = new(destination);
        Begin(ref w, WireKind.CarDescription, m.Header);
        w.Byte(m.Car.Value);
        CarDescription d = m.Description;
        w.Int32(d.SphereCount);
        for (int i = 0; i < d.SphereCount; i++)
        {
            CarCollisionSphere s = d.GetSphere(i);
            w.Vector3(s.CenterMeters); w.Single(s.RadiusMeters); w.Single(s.Friction); w.Single(s.Restitution);
        }
        BodyResponseData r = d.Response;
        w.Vector3(r.InverseMass); w.Vector3(r.WheelFirstMoment);
        w.Vector3(r.InverseInertiaDiagonal); w.Vector3(r.InverseInertiaOffDiagonal);
        w.Vector3(r.InertiaDiagonal); w.Vector3(r.InertiaOffDiagonal);
        w.Single(d.BoundingRadiusMeters);
        w.Vector3(d.CenterOfMassOffsetMeters);
        return End(in w, out written);
    }

    public static bool TryEncode(in CarStateMessage m, Span<byte> destination, out int written)
    {
        WireWriter w = new(destination);
        Begin(ref w, WireKind.CarState, m.Header);
        w.Byte(m.Car.Value);
        VehicleState s = m.State;
        w.Vector3(s.PositionMeters); w.Quaternion(s.Orientation); w.Vector3(s.LinearVelocityMps); w.Vector3(s.AngularVelocityRadPerSec);
        w.Single(s.EngineRpm); w.Int32(s.Gear);
        CarControls c = m.Controls;
        w.Single(c.Throttle01); w.Single(c.Brake01); w.Single(c.Clutch01); w.Single(c.SteerRoadWheelRad);
        CarAppearance a = m.Appearance;
        w.Vector4(a.WheelSpeedsRadPerSec); w.Vector4(a.WheelSteerRad); w.Vector4(a.SuspensionMeters); w.Vector4(a.WaterSprayKgPerS); w.Vector4(a.WaterDepthMeters);
        w.Single(a.OffRoadShare01); w.Bool(a.WetTarmac); w.Bool(a.BrakeLightOn);
        w.Zones(a.CrushMeters); w.Byte(a.BrokenWheelMask); w.Bool(a.SplitterDetached); w.Bool(a.WingDetached);
        w.UInt32(m.AppliedContactSequence);
        w.Int64(m.SampleLagSteps);
        return End(in w, out written);
    }

    public static bool TryEncode(in ContactMessage m, Span<byte> destination, out int written)
    {
        WireWriter w = new(destination);
        Begin(ref w, WireKind.Contact, m.Header);
        w.Byte(m.Resolver.Value); w.Byte(m.Target.Value);
        w.Int64(m.ContactStep); w.UInt32(m.ContactSequence);
        w.Vector3(m.LinearImpulseNs); w.Vector3(m.AngularImpulseNms); w.Vector3(m.PositionShiftMeters);
        return End(in w, out written);
    }

    public static bool TryEncode(in RaceEventMessage m, Span<byte> destination, out int written)
    {
        WireWriter w = new(destination);
        Begin(ref w, WireKind.RaceEvent, m.Header);
        w.Byte((byte)m.Kind); w.Byte(m.Subject.Value); w.Int32(m.Value);
        return End(in w, out written);
    }

    public static bool TryEncode(in ClockMessage m, Span<byte> destination, out int written)
    {
        WireWriter w = new(destination);
        Begin(ref w, WireKind.Clock, m.Header);
        w.Byte((byte)m.Kind); w.Int64(m.ClientStep); w.Int64(m.ServerStep);
        return End(in w, out written);
    }

    /// <summary>Pas de trame pour le créneau de pool : le mode réseau ne le poste pas.</summary>
    public static bool TryEncode(in TrackEffectsMessage m, Span<byte> destination, out int written) { written = 0; return false; }

    /// <summary>Pas de trame pour le créneau de pool : le mode réseau ne le poste pas.</summary>
    public static bool TryEncode(in StandingsMessage m, Span<byte> destination, out int written) { written = 0; return false; }

    public static bool TryEncode(in PayloadMessage m, ReadOnlySpan<byte> payload, Span<byte> destination, out int written)
    {
        written = 0;
        if (payload.Length > PayloadMessage.MaxPayloadBytes) return false;
        WireWriter w = new(destination);
        Begin(ref w, WireKind.Payload, m.Header);
        w.Byte((byte)m.Kind); w.Int64(m.Step); w.Int32(payload.Length);
        w.Bytes(payload);
        return End(in w, out written);
    }

    // ---- Décodage.
    public static WireResult Decode(ReadOnlySpan<byte> frame, long deliverAtStep, IRaceMessageSink sink)
    {
        if (frame.IsEmpty) return WireResult.Truncated;
        WireReader r = new(frame);
        byte kind = r.Byte();
        if (kind is < (byte)WireKind.CarDescription or > (byte)WireKind.Payload) return WireResult.UnknownKind;
        MessageHeader h = new(new ParticipantId(r.Byte()), new ParticipantId(r.Byte()), r.Int64(), deliverAtStep, 0);
        h = h with { Sequence = r.UInt32() };
        if (r.Truncated) return WireResult.Truncated;
        WireResult result = (WireKind)kind switch
        {
            WireKind.CarDescription => DecodeDescription(ref r, h, sink),
            WireKind.CarState => DecodeState(ref r, h, sink),
            WireKind.Contact => DecodeContact(ref r, h, sink),
            WireKind.RaceEvent => DecodeEvent(ref r, h, sink),
            WireKind.Clock => DecodeClock(ref r, h, sink),
            _ => DecodePayload(ref r, h, sink),
        };
        return result;
    }

    private static WireResult Finish(in WireReader r) =>
        r.Truncated ? WireResult.Truncated : r.BadBool || r.Remaining != 0 ? WireResult.BadValue : WireResult.Ok;

    private static WireResult DecodeDescription(ref WireReader r, in MessageHeader h, IRaceMessageSink sink)
    {
        ParticipantId car = new(r.Byte());
        int count = r.Int32();
        if (r.Truncated) return WireResult.Truncated;
        if ((uint)count > CarDescription.MaxSpheres) return WireResult.BadValue;
        Span<CarCollisionSphere> spheres = stackalloc CarCollisionSphere[CarDescription.MaxSpheres];
        for (int i = 0; i < count; i++) spheres[i] = new CarCollisionSphere(r.Vector3(), r.Single(), r.Single(), r.Single());
        BodyResponseData response = new(r.Vector3(), r.Vector3(), r.Vector3(), r.Vector3(), r.Vector3(), r.Vector3());
        float radius = r.Single();
        Vector3 offset = r.Vector3();
        WireResult result = Finish(in r);
        if (result != WireResult.Ok) return result;
        CarDescriptionMessage message = new(h, car, new CarDescription(spheres[..count], in response, radius, offset));
        sink.OnCarDescription(in message);
        return WireResult.Ok;
    }

    private static WireResult DecodeState(ref WireReader r, in MessageHeader h, IRaceMessageSink sink)
    {
        ParticipantId car = new(r.Byte());
        VehicleState state = new(r.Vector3(), r.Quaternion(), r.Vector3(), r.Vector3(), r.Single(), r.Int32());
        CarControls controls = new(r.Single(), r.Single(), r.Single(), r.Single());
        CarAppearance appearance = new(r.Vector4(), r.Vector4(), r.Vector4(), r.Vector4(), r.Vector4(), r.Single(), r.Bool(), r.Bool(), r.Zones(), r.Byte(), r.Bool(), r.Bool());
        uint applied = r.UInt32();
        long lag = r.Int64();
        WireResult result = Finish(in r);
        if (result != WireResult.Ok) return result;
        CarStateMessage message = new(h, car, state, controls, appearance, applied, lag);
        sink.OnCarState(in message);
        return WireResult.Ok;
    }

    private static WireResult DecodeContact(ref WireReader r, in MessageHeader h, IRaceMessageSink sink)
    {
        ContactMessage message = new(h, new ParticipantId(r.Byte()), new ParticipantId(r.Byte()), r.Int64(), r.UInt32(), r.Vector3(), r.Vector3(), r.Vector3());
        WireResult result = Finish(in r);
        if (result != WireResult.Ok) return result;
        sink.OnContact(in message);
        return WireResult.Ok;
    }

    private static WireResult DecodeEvent(ref WireReader r, in MessageHeader h, IRaceMessageSink sink)
    {
        RaceEventMessage message = new(h, (RaceEventKind)r.Byte(), new ParticipantId(r.Byte()), r.Int32());
        WireResult result = Finish(in r);
        if (result != WireResult.Ok) return result;
        sink.OnRaceEvent(in message);
        return WireResult.Ok;
    }

    private static WireResult DecodeClock(ref WireReader r, in MessageHeader h, IRaceMessageSink sink)
    {
        byte kind = r.Byte();
        ClockMessage message = new(h, (ClockKind)kind, r.Int64(), r.Int64());
        WireResult result = Finish(in r);
        if (result != WireResult.Ok) return result;
        if (kind is not ((byte)ClockKind.Ping or (byte)ClockKind.Pong)) return WireResult.BadValue;
        sink.OnClock(in message);
        return WireResult.Ok;
    }

    private static WireResult DecodePayload(ref WireReader r, in MessageHeader h, IRaceMessageSink sink)
    {
        PayloadKind kind = (PayloadKind)r.Byte();
        long step = r.Int64();
        int length = r.Int32();
        if (r.Truncated) return WireResult.Truncated;
        if (length < 0) return WireResult.BadValue;
        if (length > PayloadMessage.MaxPayloadBytes) return WireResult.TooLong;
        ReadOnlySpan<byte> payload = r.Bytes(length);
        WireResult result = Finish(in r);
        if (result != WireResult.Ok) return result;
        PayloadMessage message = new(h, kind, step, length);
        sink.OnPayload(in message, payload);
        return WireResult.Ok;
    }
}
