using RacingGame.Physics.Setup;
using RacingGame.Session.Replay;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Réglage de garage porté par l'en-tête du rejeu.</summary>
public sealed class SetupReplayCodecTests
{
    private static readonly ReplayHeader Plain = new() { VehicleId = "v", StageId = "s", PhysicsHz = 1000 };

    [Fact(DisplayName = "rejeu : le réglage de garage fait l'aller-retour, l'origine n'ajoute rien")]
    public void Aller_retour()
    {
        Assert.Same(Plain, Plain.WithSetup(VehicleSetup.Origin));
        Assert.True(SetupReplayCodec.Read(Plain).IsOrigin);
        VehicleSetup setup = VehicleSetup.Of([new("springFrontNPerMm", 220.5), new("camberFrontDeg", -3.1)]);
        Assert.Equal(setup.Values, SetupReplayCodec.Read(Plain.WithSetup(setup)).Values);
    }

    [Fact(DisplayName = "rejeu : un réglage illisible est refusé")]
    public void Illisible() => Assert.Throws<InvalidDataException>(() =>
        SetupReplayCodec.Read(Plain with { DriverParameters = new Dictionary<string, string> { ["setup.x"] = "abc" } }));
}
