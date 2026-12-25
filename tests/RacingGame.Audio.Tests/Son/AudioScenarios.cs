using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Audio.Tests;

internal static class AudioScenarios
{
    public static void Verify()
    {
        foreach (int pollHz in new[] { 30, 60 })
        {
            SimulationAudioEventQueue queue = new(256);
            int consumed = 0;
            int lastPoll = 0;
            for (int tick = 1; tick <= 400; tick++)
            {
                Require(queue.TryWrite(new SimulationAudioEvent(1, tick, SimulationAudioEventKind.GearShift, 1f)),
                    "Queue unexpectedly overflowed within its capacity.");
                int currentPoll = tick * pollHz / 400;
                if (currentPoll == lastPoll) continue;
                lastPoll = currentPoll;
                while (queue.TryRead(out _)) consumed++;
            }
            Require(consumed == 400, $"{pollHz} Hz polling lost events produced at 400 Hz.");
        }
        SimulationAudioEventQueue full = new(2);
        Require(full.TryWrite(new(1, 1, SimulationAudioEventKind.GearShift, 1f)) &&
                full.TryWrite(new(1, 2, SimulationAudioEventKind.Backfire, 1f)) &&
                !full.TryWrite(new(1, 3, SimulationAudioEventKind.Impact, 1f)) && full.DroppedCount == 1,
            "Overflow must drop the newest item and count it.");

        RecordingAudioBackend recording = new();
        AudioRuntime runtime = new(recording);
        SimulationAudioEventQueue resetQueue = new(8);
        resetQueue.TryWrite(new(1, 4, SimulationAudioEventKind.Backfire, 1f));
        PublishedStep fresh = new(2, 0, 0, default, default);
        AudioListener listener = new(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY, Vector3.Zero);
        runtime.Update(fresh, 2, resetQueue, in listener, 1f / 60f);
        Require(recording.EventCount == 0 && recording.LatestVehicle.Attempt == 2 &&
            !recording.LatestVehicle.TelemetryAvailable && float.IsFinite(recording.LatestVehicle.EngineLoad01),
            "Reset must discard stale events and preserve an explicit legacy telemetry fallback.");

        VehicleFrame inGearFrame = fresh.Vehicle with
        {
            State = fresh.Vehicle.State with
            {
                LinearVelocityMps = new Vector3(12f, 0f, 0f),
                EngineRpm = 4000f,
                Gear = 3
            }
        };
        PhysicsTelemetry overrunTelemetry = new()
        {
            EngineRpm = 4000f,
            Engine = new EngineTelemetry(true, EngineLimiterState.Ready, CombustionCutCause.None,
                0f, 0f, -40f, 1f, false)
        };
        PublishedStep overrun = fresh with
        {
            Vehicle = inGearFrame,
            Telemetry = overrunTelemetry,
            Throttle01 = 0f
        };
        runtime.Update(overrun, 2, resetQueue, in listener, .25f);
        Require(recording.LatestVehicle.EngineBrake01 > .6f,
            "Closed-throttle, in-gear engine drag must produce an overrun signal.");
        runtime.Update(overrun with { Throttle01 = .5f }, 2, resetQueue, in listener, .25f);
        Require(recording.LatestVehicle.EngineBrake01 == 0f,
            "Engine braking audio must stop when the throttle is reopened.");

        PublishedStep immutableStep = overrun;
        AudioRuntime readingRuntime = new(new RecordingAudioBackend());
        readingRuntime.Update(overrun, 2, resetQueue, in listener, .25f);
        Require(overrun.SameAs(in immutableStep) && overrun.Vehicle.SameAs(immutableStep.Vehicle) &&
            overrun.Stage == immutableStep.Stage && overrun.SimulationTimeSeconds == immutableStep.SimulationTimeSeconds &&
            Equals(overrun.Telemetry, immutableStep.Telemetry),
            "Audio must only consume the published snapshot and cannot change physics, timing, or replay data.");
        readingRuntime.Dispose();
        AudioProfile generic = AudioProfile.FromVehicle(null);
        Require(generic.PipeEngine is null && generic.CabinVibration is null && generic.CabinVibrationGain == 1f,
            "Generic profile has no engine and no wheel vibration.");
        NullAudioBackend nullBackend = new();
        runtime.Dispose();
        AudioRuntime silentRuntime = new(nullBackend);
        silentRuntime.Update(fresh, 2, resetQueue, in listener, 1f / 60f);
        Require(!nullBackend.IsAvailable, "Null backend must remain usable when audio is unavailable.");
        silentRuntime.Dispose();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
