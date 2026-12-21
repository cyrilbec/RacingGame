using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 140, prompt 01 (contrat-fil.md, section 4) : encodage binaire des trames.</summary>
[Collection("Allocations")]
public sealed class WireCodecTests
{
    private sealed class Capture : IRaceMessageSink
    {
        public CarDescriptionMessage Description; public CarStateMessage State; public ContactMessage Contact;
        public RaceEventMessage Event; public ClockMessage Clock; public PayloadMessage Payload; public byte[] PayloadBytes = [];
        public int Count;
        public void OnCarDescription(in CarDescriptionMessage m) { Description = m; Count++; }
        public void OnCarState(in CarStateMessage m) { State = m; Count++; }
        public void OnContact(in ContactMessage m) { Contact = m; Count++; }
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) { Event = m; Count++; }
        public void OnClock(in ClockMessage m) { Clock = m; Count++; }
        public void OnPayload(in PayloadMessage m, ReadOnlySpan<byte> payload) { Payload = m; PayloadBytes = payload.ToArray(); Count++; }
    }

    private sealed class Nothing : IRaceMessageSink
    {
        public int Count;
        public void OnCarDescription(in CarDescriptionMessage m) => Count++;
        public void OnCarState(in CarStateMessage m) => Count++;
        public void OnContact(in ContactMessage m) => Count++;
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) => Count++;
        public void OnClock(in ClockMessage m) => Count++;
        public void OnPayload(in PayloadMessage m, ReadOnlySpan<byte> payload) => Count++;
    }

    private static MessageHeader Header(long deliver = 0) => new(new ParticipantId(130), new ParticipantId(7), 123_456_789_012L, deliver, 4_000_000_001u);

    private static DamageZoneValues Zones()
    {
        DamageZoneValues z = default;
        for (int i = 0; i < DamageZoneValues.Length; i++) z[i] = 0.1f * i - 0.37f;
        return z;
    }

    private static CarStateMessage State() => new(
        Header(), new ParticipantId(3),
        new VehicleState(new Vector3(1.5f, -2.25f, float.NaN), new Quaternion(0.1f, -0.2f, 0.3f, 0.9f), new Vector3(-0f, 33.3f, 1e-30f), new Vector3(0.01f, 0.02f, -0.03f), 7123.5f, -1),
        new CarControls(0.25f, 0.5f, -0f, -0.125f),
        new CarAppearance(new Vector4(1, 2, 3, 4), new Vector4(-1, -2, -3, -4), new Vector4(0.01f, 0.02f, 0.03f, 0.04f), new Vector4(5, 6, 7, 8), new Vector4(.1f, .2f, .3f, .4f),
            0.75f, true, false, Zones(), 0b1010, true, false),
        4_294_967_295u, 3);

    private static bool SameBits(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

    [Fact(DisplayName = "fil : un état fait l'aller-retour au bit près (NaN et -0 compris), DeliverAtStep posé par le receveur")]
    public void StateRoundTrips()
    {
        CarStateMessage sent = State();
        byte[] frame = new byte[WireCodec.MaxFrameBytes];
        Assert.True(WireCodec.TryEncode(in sent, frame, out int written));
        Capture capture = new();
        Assert.Equal(WireResult.Ok, WireCodec.Decode(frame.AsSpan(0, written), 777, capture));
        CarStateMessage got = capture.State;
        Assert.Equal(777, got.Header.DeliverAtStep);
        Assert.Equal(sent.Header with { DeliverAtStep = 777 }, got.Header);
        Assert.Equal(sent.Car, got.Car);
        Assert.True(SameBits(float.NaN, got.State.PositionMeters.Z));
        Assert.True(SameBits(-0f, got.State.LinearVelocityMps.X));
        Assert.True(SameBits(-0f, got.Controls.Clutch01));
        Assert.Equal(sent.State.Orientation, got.State.Orientation);
        Assert.Equal(sent.State.EngineRpm, got.State.EngineRpm);
        Assert.Equal(-1, got.State.Gear);
        Assert.Equal(sent.Controls with { Clutch01 = 0 }, got.Controls with { Clutch01 = 0 });
        Assert.Equal(sent.Appearance.WheelSpeedsRadPerSec, got.Appearance.WheelSpeedsRadPerSec);
        Assert.Equal(sent.Appearance.WaterDepthMeters, got.Appearance.WaterDepthMeters);
        Assert.True(got.Appearance.CrushMeters.SameAs(sent.Appearance.CrushMeters));
        Assert.True(got.Appearance.WetTarmac);
        Assert.False(got.Appearance.BrakeLightOn);
        Assert.Equal((byte)0b1010, got.Appearance.BrokenWheelMask);
        Assert.True(got.Appearance.SplitterDetached);
        Assert.Equal(4_294_967_295u, got.AppliedContactSequence);
        Assert.Equal(3, got.SampleLagSteps);
        Assert.Equal(1 + 14 + 1 + 60 + 16 + 129 + 4 + 8, written);
    }

    [Fact(DisplayName = "fil : contact, événement et horloge font l'aller-retour")]
    public void SmallMessagesRoundTrip()
    {
        byte[] frame = new byte[WireCodec.MaxFrameBytes];
        Capture capture = new();

        ContactMessage contact = new(Header(), new ParticipantId(1), new ParticipantId(2), -99, 12u, new Vector3(1, 2, 3), new Vector3(-4, 5, -6), new Vector3(0.1f, 0.2f, 0.3f));
        Assert.True(WireCodec.TryEncode(in contact, frame, out int contactBytes));
        Assert.Equal(WireResult.Ok, WireCodec.Decode(frame.AsSpan(0, contactBytes), 5, capture));
        Assert.Equal(contact with { Header = contact.Header with { DeliverAtStep = 5 } }, capture.Contact);

        RaceEventMessage raceEvent = new(Header(), RaceEventKind.Ghosted, new ParticipantId(9), -123_456);
        Assert.True(WireCodec.TryEncode(in raceEvent, frame, out int eventBytes));
        Assert.Equal(WireResult.Ok, WireCodec.Decode(frame.AsSpan(0, eventBytes), 6, capture));
        Assert.Equal(raceEvent with { Header = raceEvent.Header with { DeliverAtStep = 6 } }, capture.Event);

        ClockMessage clock = new(Header(), ClockKind.Pong, long.MaxValue, -5);
        Assert.True(WireCodec.TryEncode(in clock, frame, out int clockBytes));
        Assert.Equal(WireResult.Ok, WireCodec.Decode(frame.AsSpan(0, clockBytes), 7, capture));
        Assert.Equal(clock with { Header = clock.Header with { DeliverAtStep = 7 } }, capture.Clock);

        Assert.Equal((50 + 15, 21, 32), (contactBytes, eventBytes, clockBytes));
    }

    private static CarDescriptionMessage Description(int spheres)
    {
        CarCollisionSphere[] list = new CarCollisionSphere[spheres];
        for (int i = 0; i < spheres; i++) list[i] = new CarCollisionSphere(new Vector3(i, -i * 0.5f, 0.25f), 0.3f + i * 0.01f, 0.4f, 0.1f);
        BodyResponseData response = new(new Vector3(1, 2, 3), new Vector3(4, 5, 6), new Vector3(7, 8, 9), new Vector3(10, 11, 12), new Vector3(13, 14, 15), new Vector3(16, 17, 18));
        return new CarDescriptionMessage(Header(), new ParticipantId(4), new CarDescription(list, in response, 2.5f, new Vector3(0.1f, 0f, -0.2f)));
    }

    [Fact(DisplayName = "fil : une description fait l'aller-retour ; 16 sphères (Porsche 992 GT3 Cup) = 492 octets")]
    public void DescriptionRoundTrips()
    {
        CarDescriptionMessage sent = Description(16);
        byte[] frame = new byte[WireCodec.MaxFrameBytes];
        Assert.True(WireCodec.TryEncode(in sent, frame, out int written));
        Assert.Equal(492, written);
        Capture capture = new();
        Assert.Equal(WireResult.Ok, WireCodec.Decode(frame.AsSpan(0, written), 3, capture));
        CarDescription got = capture.Description.Description;
        Assert.Equal(16, got.SphereCount);
        for (int i = 0; i < 16; i++) Assert.Equal(sent.Description.GetSphere(i), got.GetSphere(i));
        Assert.Equal(sent.Description.Response, got.Response);
        Assert.Equal(2.5f, got.BoundingRadiusMeters);
        Assert.Equal(sent.Description.CenterOfMassOffsetMeters, got.CenterOfMassOffsetMeters);
        Assert.Equal(4, capture.Description.Car.Value);

        CarDescriptionMessage empty = Description(0);
        Assert.True(WireCodec.TryEncode(in empty, frame, out written));
        Assert.Equal(WireResult.Ok, WireCodec.Decode(frame.AsSpan(0, written), 3, capture));
        Assert.Equal(0, capture.Description.Description.SphereCount);
    }

    [Fact(DisplayName = "fil : une charge utile fait l'aller-retour, y compris à la taille maximale")]
    public void PayloadRoundTrips()
    {
        byte[] frame = new byte[WireCodec.MaxFrameBytes];
        foreach (int size in new[] { 0, 5, PayloadMessage.MaxPayloadBytes })
        {
            byte[] payload = new byte[size];
            for (int i = 0; i < size; i++) payload[i] = (byte)(i * 31 + 7);
            PayloadMessage message = new(Header(), PayloadKind.TrackCells, 4242, size);
            Assert.True(WireCodec.TryEncode(in message, payload, frame, out int written));
            Assert.Equal(1 + 14 + 13 + size, written);
            Capture capture = new();
            Assert.Equal(WireResult.Ok, WireCodec.Decode(frame.AsSpan(0, written), 9, capture));
            Assert.Equal(message with { Header = message.Header with { DeliverAtStep = 9 } }, capture.Payload);
            Assert.Equal(payload, capture.PayloadBytes);
        }
        Assert.True(WireCodec.MaxFrameBytes >= 1 + 14 + 13 + PayloadMessage.MaxPayloadBytes + 16);
    }

    [Fact(DisplayName = "fil : trame tronquée, type inconnu, booléen à 2, charge trop longue, créneaux de pool")]
    public void BadFramesAreRejected()
    {
        byte[] frame = new byte[WireCodec.MaxFrameBytes];
        Nothing sink = new();

        CarStateMessage state = State();
        Assert.True(WireCodec.TryEncode(in state, frame, out int written));
        Assert.Equal(WireResult.Truncated, WireCodec.Decode(frame.AsSpan(0, written - 1), 0, sink));
        Assert.Equal(WireResult.Truncated, WireCodec.Decode([], 0, sink));
        Assert.Equal(WireResult.BadValue, WireCodec.Decode(frame.AsSpan(0, written + 1), 0, sink));

        byte[] unknown = frame.AsSpan(0, written).ToArray();
        unknown[0] = 99;
        Assert.Equal(WireResult.UnknownKind, WireCodec.Decode(unknown, 0, sink));

        // WetTarmac : 1 + 14 + 1 (voiture) + 60 + 16 + 80 + 4 = 176.
        byte[] badBool = frame.AsSpan(0, written).ToArray();
        badBool[176] = 2;
        Assert.Equal(WireResult.BadValue, WireCodec.Decode(badBool, 0, sink));
        Assert.Equal(0, sink.Count);

        PayloadMessage payload = new(Header(), PayloadKind.TrackCells, 1, 4);
        Assert.True(WireCodec.TryEncode(in payload, new byte[4], frame, out written));
        Span<byte> tooLong = frame.AsSpan(0, written + PayloadMessage.MaxPayloadBytes + 1);
        BitConverter.TryWriteBytes(tooLong[(1 + 14 + 1 + 8)..], PayloadMessage.MaxPayloadBytes + 1);
        Assert.Equal(WireResult.TooLong, WireCodec.Decode(tooLong, 0, sink));
        Assert.False(WireCodec.TryEncode(in payload, new byte[PayloadMessage.MaxPayloadBytes + 1], frame, out _));

        TrackEffectsMessage effects = new(Header(), 1, 2);
        Assert.False(WireCodec.TryEncode(in effects, frame, out int none));
        Assert.Equal(0, none);
        Assert.False(WireCodec.TryEncode(in state, new byte[10], out _));
    }

    [Fact(DisplayName = "fil : 10 000 allers-retours d'états n'allouent rien")]
    public void StateRoundTripDoesNotAllocate()
    {
        CarStateMessage state = State();
        Span<byte> frame = stackalloc byte[512];
        Nothing sink = new();
        for (int i = 0; i < 100; i++) { WireCodec.TryEncode(in state, frame, out int n); WireCodec.Decode(frame[..n], i, sink); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        int failures = 0;
        for (int i = 0; i < 10_000; i++)
        {
            if (!WireCodec.TryEncode(in state, frame, out int n)) failures++;
            if (WireCodec.Decode(frame[..n], i, sink) != WireResult.Ok) failures++;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, failures);
        Assert.Equal(0, allocated);
    }
}
