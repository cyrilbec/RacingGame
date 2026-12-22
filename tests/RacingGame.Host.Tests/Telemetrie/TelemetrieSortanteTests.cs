using System.Buffers.Binary;
using System.Numerics;
using RacingGame.Audio;
using RacingGame.Host;
using RacingGame.Host.Telemetry;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using Xunit;
using L = RacingGame.Host.Telemetry.TelemetryLayout;

namespace RacingGame.Host.Tests;

/// <summary>Paquet de télémétrie sortante : disposition fixe, compteurs de séquence, valeurs écrites ; réglages éteints par défaut.</summary>
public sealed class TelemetrieSortanteTests
{
    private static PublishedStep Step() => new(3, 120, 1.25, new VehicleFrame(new VehicleState(new Vector3(1f, 2f, 3f), Quaternion.Identity,
        new Vector3(30f, 0f, 0f), new Vector3(0f, 0f, .2f), 6500f, 4)), default)
    { Throttle01 = .75f, Brake01 = .1f, Clutch01 = 0f, SteeringWheelAngleRad = -.3f };

    [Fact(DisplayName = "télémétrie sortante : disposition de 600 octets, en-tête et compteurs avant et après égaux")]
    public void Paquet_EnTete()
    {
        TelemetryEncoder encoder = new("porsche_992_gt3_cup", "sebring");
        byte[] packet = new byte[L.Size];
        TelemetryExtras extras = new(false, false, default, 60, 7u);
        Assert.Equal(L.Size, encoder.Write(Step(), in extras, packet));
        Assert.Equal(L.Magic, BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(L.OffMagic)));
        Assert.Equal(L.Version, BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(L.OffVersion)));
        Assert.Equal((uint)L.Size, BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(L.OffSize)));
        Assert.Equal(7u, BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(L.OffSequenceStart)));
        Assert.Equal(7u, BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(L.OffSequenceEnd)));
        Assert.Equal(L.Size, L.OffSequenceEnd + 4);
        Assert.Equal("porsche_992_gt3_cup", System.Text.Encoding.UTF8.GetString(packet, L.OffVehicleId, 19));
    }

    [Fact(DisplayName = "télémétrie sortante : vitesse, rapport, pédales, repère de la caisse et indicateur sans diagnostics")]
    public void Paquet_Valeurs()
    {
        TelemetryEncoder encoder = new("v", "s");
        byte[] packet = new byte[L.Size];
        TelemetryExtras extras = new(true, false, default, 120, 1u);
        encoder.Write(Step(), in extras, packet);
        Assert.Equal(30f, BinaryPrimitives.ReadSingleLittleEndian(packet.AsSpan(L.OffSpeed)));
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(L.OffGear)));
        Assert.Equal(.75f, BinaryPrimitives.ReadSingleLittleEndian(packet.AsSpan(L.OffThrottle)));
        Assert.Equal(.1f, BinaryPrimitives.ReadSingleLittleEndian(packet.AsSpan(L.OffBrake)));
        Assert.Equal(30f, BinaryPrimitives.ReadSingleLittleEndian(packet.AsSpan(L.OffVelocityBody)));
        Assert.Equal(.2f, BinaryPrimitives.ReadSingleLittleEndian(packet.AsSpan(L.OffAngularVelocity + 8)));
        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(L.OffFlags));
        Assert.NotEqual(0u, flags & L.FlagPaused);
        Assert.NotEqual(0u, flags & L.FlagNoDiagnostics);
        Assert.Equal(0u, flags & L.FlagHapticValid);
    }

    [Fact(DisplayName = "télémétrie sortante : accélération par différence finie entre deux paquets, remise à zéro à un nouvel essai")]
    public void Paquet_Acceleration()
    {
        TelemetryEncoder encoder = new("v", "s");
        byte[] packet = new byte[L.Size];
        TelemetryExtras extras = new(false, false, default, 60, 1u);
        PublishedStep first = Step();
        encoder.Write(first, in extras, packet);
        VehicleState moved = first.Vehicle.State with { LinearVelocityMps = new Vector3(32f, 0f, 0f) };
        PublishedStep later = new(first.Attempt, 140, first.SimulationTimeSeconds + 1d, new VehicleFrame(moved), default);
        encoder.Write(later, in extras, packet);
        Assert.Equal(2f, BinaryPrimitives.ReadSingleLittleEndian(packet.AsSpan(L.OffAcceleration)), 3);
        PublishedStep otherAttempt = new(first.Attempt + 1, 1, 0d, new VehicleFrame(moved), default);
        encoder.Write(otherAttempt, in extras, packet);
        Assert.Equal(0f, BinaryPrimitives.ReadSingleLittleEndian(packet.AsSpan(L.OffAcceleration)));
    }

    [Fact(DisplayName = "sorties de ressenti : éteintes par défaut, bornes de cadence, de port et de gain")]
    public void Reglages_Defauts()
    {
        OutputSettings d = OutputSettings.Default;
        Assert.False(d.SharedMemory || d.Udp || d.Haptic || d.TelemetryEnabled);
        Assert.Equal("127.0.0.1", d.UdpAddress);
        Assert.Equal(60, d.RateHz);
        OutputSettings bounded = new OutputSettings(Udp: true, UdpAddress: " ", UdpPort: 5, RateHz: 9999, HapticGainPercent: 900).Normalized();
        Assert.Equal(360, bounded.RateHz);
        Assert.Equal(OutputSettings.MinPort, bounded.UdpPort);
        Assert.Equal("127.0.0.1", bounded.UdpAddress);
        Assert.Equal(2f, bounded.HapticGain);
    }
}
