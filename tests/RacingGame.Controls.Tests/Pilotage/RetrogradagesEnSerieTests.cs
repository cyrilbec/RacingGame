using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Driving;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Controls.Tests;

/// <summary>Palettes : quand la boîte accepte la demande suivante pendant qu'un passage s'achève.</summary>
public sealed class RetrogradagesEnSerieTests
{
    private const long ApresAntiRebond = 1000;

    [Theory(DisplayName = "palettes : un rétrogradage est accepté dès que le rapport précédent est engagé, une montée attend la fin du passage")]
    [InlineData(GearShiftPhase.Synchronization, -1, ShiftRefusal.ShiftCooldown)]
    [InlineData(GearShiftPhase.Engagement, -1, ShiftRefusal.ShiftCooldown)]
    [InlineData(GearShiftPhase.TorqueRecovery, -1, ShiftRefusal.None)]
    [InlineData(GearShiftPhase.TorqueRecovery, 1, ShiftRefusal.ShiftCooldown)]
    [InlineData(GearShiftPhase.Idle, 1, ShiftRefusal.None)]
    public void Demande_pendant_un_passage(GearShiftPhase phase, int sens, ShiftRefusal attendu)
    {
        GearboxConfiguration boite = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest("porsche_992_gt3_cup")).Physics.Gearbox;
        DriverTransmission transmission = new(boite, false);
        transmission.Reset(4);
        DriverObservation vue = new() { SpeedMps = 40f, ForwardSpeedMps = 40f, EngineRpm = 6000f, GearChange = new GearChangeTelemetry(4, 4, phase, GearEngagementRefusal.None, 0f, 6000f) };
        Assert.Equal(attendu, transmission.RequestManualGear(ApresAntiRebond, 4 + sens, in vue, 0f, false));
        Assert.Equal(attendu == ShiftRefusal.None ? 4 + sens : 4, transmission.Gear);
    }
}
