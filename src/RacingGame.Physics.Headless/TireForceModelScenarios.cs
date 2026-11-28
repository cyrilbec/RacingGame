using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Seam between the solver and the tire force law (<see cref="ITireForceModel"/>): the brush adapter is the
/// bit-exact default, and a different model injected through <see cref="SimulationSetup.TireForceModel"/> changes the
/// simulation, so two force laws can be compared in the same scenario.</summary>
internal static class TireForceModelScenarios
{
    public static void Seam(VehicleSpecs specs)
    {
        SurfacePhysicsProfile profile = specs.GetSurfaceProfile(SurfaceType.TarmacDry);

        // The adapter is the brush model, value for value.
        ITireForceModel brush = BrushTireForceModel.Instance;
        foreach (bool braking in new[] { false, true })
        {
            Require(brush.LongitudinalSlope(profile, braking) == 3f / BrushTireModel.LongitudinalSaturationSlip(profile, braking),
                "la pente longitudinale de l’adaptateur doit valoir 3 / kappa*");
            for (int i = -20; i <= 20; i++)
            {
                float slip = i * .02f, sideSlip = MathF.Tan(i * .006f);
                BrushForce expected = BrushTireModel.Evaluate(profile, slip, braking, sideSlip, 12f);
                NormalizedTireForce actual = brush.Evaluate(profile, slip, braking, sideSlip, 12f);
                Require(actual.X == expected.X && actual.Y == expected.Y && actual.Saturation == expected.Saturation,
                    $"l’adaptateur doit reproduire BrushTireModel.Evaluate (slip {slip}, freinage {braking})");
            }
        }
        Require(brush.LateralSlope(profile) == 3f / MathF.Tan(MathF.Max(profile.PeakSlipAngleRadians, .01f)),
            "la pente latérale de l’adaptateur doit valoir 3 / tan(alpha*)");

        // Default model and explicit brush model give the same simulation bit for bit, on grip and on gravel.
        foreach (SurfaceType surface in new[] { SurfaceType.TarmacDry, SurfaceType.Gravel })
            Require(Launch(specs, surface, null) == Launch(specs, surface, brush),
                $"le modèle à brosses explicite doit reproduire le modèle par défaut à l’identique ({surface})");

        // A different force law is honoured: it is called, and a weaker one gives a slower launch.
        CountingModel weak = new(.5f);
        var reference = Launch(specs, SurfaceType.TarmacDry, null);
        var weakened = Launch(specs, SurfaceType.TarmacDry, weak);
        Require(weak.EvaluateCalls > 0 && weak.TrailCalls > 0 && weak.SlopeCalls > 0,
            "un modèle injecté doit servir aux forces, à la chasse pneumatique et aux raideurs");
        Require(weakened != reference && weakened.Velocity.Length() < reference.Velocity.Length() * .9f,
            $"un modèle à forces réduites de moitié doit ralentir le départ ({weakened.Velocity.Length():F1} contre {reference.Velocity.Length():F1} m/s)");
    }

    /// <summary>Brush model with forces scaled by a constant, counting the calls it receives.</summary>
    private sealed class CountingModel(float scale) : ITireForceModel
    {
        public int EvaluateCalls, TrailCalls, SlopeCalls;

        public float LongitudinalSlope(in SurfacePhysicsProfile profile, bool braking)
        {
            SlopeCalls++;
            return BrushTireForceModel.Instance.LongitudinalSlope(profile, braking);
        }

        public float LateralSlope(in SurfacePhysicsProfile profile)
        {
            SlopeCalls++;
            return BrushTireForceModel.Instance.LateralSlope(profile);
        }

        public NormalizedTireForce Evaluate(in SurfacePhysicsProfile profile, float slip, bool braking, float sideSlip, float slideSpeed)
        {
            EvaluateCalls++;
            NormalizedTireForce force = BrushTireForceModel.Instance.Evaluate(profile, slip, braking, sideSlip, slideSpeed);
            return force with { X = force.X * scale, Y = force.Y * scale };
        }

        public float TrailShape(float saturation, float exponent, float slidingFraction)
        {
            TrailCalls++;
            return BrushTireForceModel.Instance.TrailShape(saturation, exponent, slidingFraction);
        }
    }

    internal static (Vector3 Position, Vector3 Velocity, Vector4 Wheels, float Rpm) Launch(
        VehicleSpecs specs, SurfaceType surface, ITireForceModel? model)
    {
        IVehicleSimulation solver = new VehicleSimulator(
            new SimulationSetup(specs, new FlatTrack(surface), TireForceModel: model));
        VehicleSpawn spawn = new(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        VehicleFrame frame = solver.Reset(in spawn);
        for (int step = 1; step <= 1200; step++)
        {
            DriverInputs command = new()
            {
                RequestedGear = step < 800 ? 1 : 2,
                Throttle = step < 1000 ? 1f : 0f,
                Brake = step >= 1000 ? .5f : 0f,
                SteeringWheelAngleRad = step > 500 ? .3f : 0f
            };
            frame = solver.Step(Session.PhysicsSession.ReferenceStepDeltaSeconds, in command);
        }
        return (frame.State.PositionMeters, frame.State.LinearVelocityMps,
            frame.Presentation.WheelSpeedsRadPerSec ?? Vector4.Zero, frame.State.EngineRpm);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
