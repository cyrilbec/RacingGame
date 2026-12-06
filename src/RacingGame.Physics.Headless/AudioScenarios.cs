using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class AudioScenarios
{
    public static void Verify()
    {
        AudioConditioner conditioner = new();
        AudioWheelState unloaded = new(true, true, Vector3.Zero, .9f, .9f, 0f, SurfaceType.Gravel);
        AudioVehicleState stopped = new(1, 1, true, true, true, 4000f, 7000f, .8f, 1f, false,
            Vector3.Zero, Vector3.Zero, unloaded, unloaded, unloaded, unloaded);
        ConditionedAudioState state = conditioner.Process(in stopped, .1f);
        Require(float.IsFinite(state.EngineLoad01) && state.EngineLoad01 is >= 0f and <= 1f && !state.LimiterActive,
            "Conditioned load must be finite, bounded, and carry the limiter flag.");
        AudioVehicleState nonFinite = stopped with { EngineLoad01 = float.NaN, LimiterActive = true };
        state = new AudioConditioner().Process(in nonFinite, .1f);
        Require(state.EngineLoad01 == 0f && state.LimiterActive, "A non-finite load must condition to zero and keep the limiter flag.");
        AudioWheelState loaded = new(true, true, Vector3.Zero, .6f, .7f, 3000f, SurfaceType.TarmacWet,
            new Vector4(0f, .25f, .25f, .25f), new Vector3(.1f, .05f, .1f));
        AudioVehicleState moving = stopped with { VelocityMps = new Vector3(12f, 0f, 0f), FrontLeft = loaded };
        SurfaceAudioSynth soil = new(48000);
        AudioWheelState surfaceWheel = loaded with { SurfaceWeights0To3 = new Vector4(1f, 0f, 0f, 0f), SurfaceWeights4To6 = Vector3.Zero };
        AudioVehicleState surfaceVehicle = moving with { FrontLeft = surfaceWheel, FrontRight = surfaceWheel, RearLeft = surfaceWheel, RearRight = surfaceWheel };
        soil.SetVehicle(in surfaceVehicle);
        Require(soil.NextSample() == 0f, "Asphalt without chassis contact must not produce soil audio.");
        foreach (int surface in new[] { 2, 3, 4 })
        {
            AudioWheelState wheel = surfaceWheel with
            {
                SurfaceWeights0To3 = surface == 2 ? new Vector4(0f, 0f, 1f, 0f) : surface == 3 ? new Vector4(0f, 0f, 0f, 1f) : Vector4.Zero,
                SurfaceWeights4To6 = surface == 4 ? Vector3.UnitX : Vector3.Zero
            };
            AudioVehicleState v = surfaceVehicle with { FrontLeft = wheel };
            soil.SetVehicle(in v);
            float energy = 0f;
            for (int i = 0; i < 512; i++) energy += MathF.Abs(soil.NextSample());
            Require(float.IsFinite(energy) && energy > 0f, $"Soil surface {surface} must produce finite rolling sound.");
        }
        surfaceVehicle = surfaceVehicle with { ChassisSoilContact = true };
        soil.SetVehicle(in surfaceVehicle);
        Require(soil.NextSample() != 0f, "Soil chassis contact must produce scrape audio.");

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
            !recording.LatestVehicle.TelemetryAvailable && float.IsFinite(recording.LatestState.EngineLoad01),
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

        AudioProfile smoothed = new() { SmoothingSeconds = .01f };
        PublishedStep immutableStep = overrun;
        AudioRuntime smoothedRuntime = new(new RecordingAudioBackend(), smoothed);
        smoothedRuntime.Update(overrun, 2, resetQueue, in listener, .25f);
        Require(overrun.SameAs(in immutableStep) && overrun.Vehicle.SameAs(immutableStep.Vehicle) &&
            overrun.Stage == immutableStep.Stage && overrun.SimulationTimeSeconds == immutableStep.SimulationTimeSeconds &&
            Equals(overrun.Telemetry, immutableStep.Telemetry),
            "Audio must only consume the published snapshot and cannot change physics, timing, or replay data.");
        smoothedRuntime.Dispose();
        AudioConditioner loadConditioner = new(smoothed);
        AudioVehicleState throttled = moving with { EngineLoad01 = 1f };
        ConditionedAudioState loadState = loadConditioner.Process(in throttled, .01f);
        Require(loadState.EngineLoad01 > 0f && loadState.EngineLoad01 < 1f, "Engine load must be smoothed, not stepped.");
        loadState = loadConditioner.Process(in throttled, 1f);
        Require(loadState.EngineLoad01 > .99f, "Engine load must reach the commanded throttle once smoothing has elapsed.");
        loadConditioner.Reset();
        AudioVehicleState closed = moving with { EngineLoad01 = 0f };
        Require(loadConditioner.Process(in closed, .1f).EngineLoad01 == 0f, "Reset must clear the conditioned load.");

        AudioProfile generic = AudioProfile.FromVehicle(null);
        Require(generic.BankPath is null && generic.CabinVibration is null && generic.StudioCabinVibrationGain == 1f,
            "Generic profile has no Studio bank and no wheel vibration.");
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
