using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Driving;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Mesure de latence du volant, volant virtuel d'après la dernière lecture, extrapolation de l'interpolateur.</summary>
public sealed class InputLatencyTests
{
    [Fact(DisplayName = "latence : le pas, le couple et l'image retrouvent l'instant de lecture du volant par le numéro du pas")]
    public void InputLatencyTracker_Stages()
    {
        InputLatencyTracker tracker = new() { Frequency = 1000 };
        for (int tick = 1; tick <= 50; tick++)
        {
            long read = tick * 10L;
            tracker.NoteStep(1, tick, read, read + 2);
            tracker.RecordTorqueSent(1, tick, read + 3);
            tracker.RecordImageBuilt(1, tick, read + 8);
        }
        LatencyStats physics = tracker.Read(LatencyStage.WheelToPhysics), torque = tracker.Read(LatencyStage.WheelToTorque), image = tracker.Read(LatencyStage.WheelToImage);
        Assert.Equal(2f, physics.AverageMs, 3);
        Assert.Equal(3f, torque.AverageMs, 3);
        Assert.Equal(8f, image.AverageMs, 3);
        Assert.Equal(8f, image.MaxMs, 3);
        Assert.InRange(image.P99Ms, 8f, 8.2f);
        Assert.Equal(50, image.Samples);
    }

    [Fact(DisplayName = "latence : un pas sans lecture du volant, un autre essai ou un pas écrasé de l'anneau ne donnent aucune mesure")]
    public void InputLatencyTracker_IgnoresUnknownSteps()
    {
        InputLatencyTracker tracker = new() { Frequency = 1000 };
        tracker.NoteStep(1, 5, 0, 100);
        tracker.RecordImageBuilt(1, 5, 110);
        tracker.NoteStep(1, 6, 90, 100);
        tracker.RecordImageBuilt(2, 6, 110);
        tracker.RecordImageBuilt(1, 6 + 256, 110);
        Assert.Equal(0, tracker.Read(LatencyStage.WheelToImage).Samples);
        Assert.Equal(1, tracker.ReadSession(LatencyStage.WheelToPhysics).Samples);
    }

    private static PublishedStep Step(long tick, double time, Vector3 velocity) =>
        new(1, tick, time, new VehicleFrame(new VehicleState(new Vector3((float)(time * 10d), 0f, 0f), Quaternion.Identity, velocity, Vector3.Zero, 3000f, 3)), default);

    [Fact(DisplayName = "interpolateur : extrapolation désactivée par défaut, bornée à 8 ms, coupée après un choc")]
    public void VehiclePresentationInterpolator_Extrapolation()
    {
        Vector3 v = new(10f, 0f, 0f);
        VehiclePresentationInterpolator off = new(), on = new() { ExtrapolationEnabled = true };
        foreach (VehiclePresentationInterpolator interpolator in new[] { off, on })
        {
            Assert.True(interpolator.TrySample(1, Step(1, 0.0, v), 0.016, out _));
            Assert.True(interpolator.TrySample(1, Step(300, 0.3, v), 0.016, out _));
        }
        Assert.True(off.TrySample(1, null, 0.016, out InterpolatedPresentation held));
        Assert.True(on.TrySample(1, null, 0.016, out InterpolatedPresentation ahead));
        Assert.Equal(3f, held.Vehicle.State.PositionMeters.X, 3);
        Assert.Equal(3.08f, ahead.Vehicle.State.PositionMeters.X, 3);
        Assert.Equal(0f, off.ExtrapolatedSeconds);
        Assert.InRange(on.ExtrapolatedSeconds, 0.0079f, 0.0081f);

        VehiclePresentationInterpolator shocked = new() { ExtrapolationEnabled = true };
        shocked.TrySample(1, Step(1, 0.0, v), 0.016, out _);
        shocked.TrySample(1, Step(300, 0.3, v), 0.016, out _);
        shocked.TrySample(1, Step(301, 0.301, Vector3.Zero), 0.016, out _);
        Assert.True(shocked.TrySample(1, null, 0.016, out InterpolatedPresentation after));
        Assert.Equal(0f, shocked.ExtrapolatedSeconds);
        Assert.Equal(3.01f, after.Vehicle.State.PositionMeters.X, 3);
    }

    [Fact(DisplayName = "volant virtuel : suit la lecture fraîche d'un volant analogique, retombe sur la physique sinon")]
    public void LiveWheelAngle_FollowsFreshReading()
    {
        const long frequency = 1000;
        FastAxisChannel channel = new();
        LiveWheelAngle live = new();
        channel.Publish(new FastAxes(100, 7, FastAxisMask.Steering, 0.5f, 0f, 0f, 0f));
        float angle = 0f;
        for (int i = 0; i < 60; i++) angle = live.Resolve(channel, 7, true, 0f, 900f, 7f, 120, frequency, 0.01f);
        Assert.Equal(0.5f * MathF.PI * 900f / 360f, angle, 3);

        LiveWheelAngle other = new();
        for (int i = 0; i < 60; i++) angle = other.Resolve(channel, 8, true, 1.25f, 900f, 7f, 120, frequency, 0.01f);
        Assert.Equal(1.25f, angle);
        LiveWheelAngle digital = new();
        for (int i = 0; i < 60; i++) angle = digital.Resolve(channel, 7, false, 1.25f, 900f, 7f, 120, frequency, 0.01f);
        Assert.Equal(1.25f, angle);

        for (int i = 0; i < 200; i++) angle = live.Resolve(channel, 7, true, 1.25f, 900f, 7f, 10_000, frequency, 0.01f);
        Assert.Equal(1.25f, angle, 3);
        Assert.Equal(0f, live.Weight);
    }
}
