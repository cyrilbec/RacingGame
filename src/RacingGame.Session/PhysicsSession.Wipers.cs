using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;

namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    private const float WiperForceCutoffHz = 25f;

    private void AdvanceWipers(WiperSystem wipers, in DriverInputs command)
    {
        float dt = Rate.StepDeltaSeconds;
        VehicleState state = _playerStep.State;
        System.Numerics.Quaternion toBody = System.Numerics.Quaternion.Inverse(state.Orientation);
        System.Numerics.Vector3 velocity = state.LinearVelocityMps;
        System.Numerics.Vector3 air = -System.Numerics.Vector3.Transform(velocity, toBody);
        if (_wiperHasPreviousVelocity)
        {
            // Specific force = acceleration minus gravity, low-passed: contact jitter would otherwise shake the blades at the physics rate.
            System.Numerics.Vector3 world = (velocity - _wiperPreviousVelocity) / dt + new System.Numerics.Vector3(0f, 0f, 9.80665f);
            System.Numerics.Vector3 raw = System.Numerics.Vector3.Transform(world, toBody);
            float alpha = 1f - MathF.Exp(-MathF.Tau * WiperForceCutoffHz * dt);
            _wiperForce += (raw - _wiperForce) * alpha;
        }
        _wiperPreviousVelocity = velocity;
        _wiperHasPreviousVelocity = true;
        wipers.Step(dt, command.Wipers, command.WiperSweep, air, _wiperForce);
        if (_wiperAudio is { } queue)
        {
            WiperAudioSample sample = WiperAudioSample.From(Attempt, _tick, wipers);
            queue.TryWrite(in sample);
        }
    }
}
