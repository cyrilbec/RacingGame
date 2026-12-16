using RacingGame.Physics;
using System.Numerics;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Audio.Tests;

/// <summary>physics.tires.wheelInertiaKgM2, staticStiffness, staticVelocityDamping and longitudinalSlipStiffness: absent
/// keeps the historical solver values bit for bit, invalid values are refused, and an override changes the simulation.</summary>
internal static class TireConstantsScenarios
{
    private const float DefaultWheelInertia = 1.35f, DefaultStaticStiffness = 95f, DefaultStaticDamping = .85f,
        DefaultSlipStiffness = 5.2f;

    public static void Verify(string manifestPath)
    {
        string manifest = File.ReadAllText(manifestPath);
        VehicleSpecs shipped = Load(manifest, null, null);
        Require(shipped is { WheelInertiaKgM2: null, TireStaticStiffness: null, TireStaticVelocityDamping: null,
            TireLongitudinalSlipStiffness: null }, "le vehicle.json livré ne doit pas renseigner les constantes physiques des pneus (défauts du solveur)");

        // Explicit defaults must reproduce the unset behaviour bit for bit on asphalt and gravel.
        VehicleSpecs explicitDefaults = shipped;
        explicitDefaults.WheelInertiaKgM2 = DefaultWheelInertia;
        explicitDefaults.TireStaticStiffness = DefaultStaticStiffness;
        explicitDefaults.TireStaticVelocityDamping = DefaultStaticDamping;
        explicitDefaults.TireLongitudinalSlipStiffness = DefaultSlipStiffness;
        foreach (SurfaceType surface in new[] { SurfaceType.TarmacDry, SurfaceType.Gravel })
            Require(Launch(shipped, surface) == Launch(explicitDefaults, surface),
                $"les valeurs par défaut explicites doivent reproduire la simulation à l’identique ({surface})");

        // Each override must be honoured: the trajectory differs from the shipped one.
        Overridden("wheelInertiaKgM2", s => { s.WheelInertiaKgM2 = 2.7f; return s; }, SurfaceType.TarmacDry);
        Overridden("staticStiffness", s => { s.TireStaticStiffness = 40f; return s; }, SurfaceType.TarmacDry);
        Overridden("staticVelocityDamping", s => { s.TireStaticVelocityDamping = 2.5f; return s; }, SurfaceType.TarmacDry);
        VehicleSpecs gravelOverride = shipped;
        gravelOverride.TireLongitudinalSlipStiffness = 20f;
        Require(Launch(shipped, SurfaceType.Gravel) == Launch(gravelOverride, SurfaceType.Gravel),
            "le pic de glissement du catalogue reste prioritaire sur la raideur du véhicule");

        // The manifest fields reach the specs.
        VehicleSpecs loaded = Load(manifest, "wheelInertiaKgM2", 2.7);
        Require(loaded.WheelInertiaKgM2 == 2.7f && loaded.TireStaticStiffness is null,
            "physics.tires.wheelInertiaKgM2 n’atteint pas les specs");
        loaded = Load(manifest, "staticStiffness", 40);
        Require(loaded.TireStaticStiffness == 40f, "physics.tires.staticStiffness n’atteint pas les specs");
        loaded = Load(manifest, "staticVelocityDamping", 2.5);
        Require(loaded.TireStaticVelocityDamping == 2.5f, "physics.tires.staticVelocityDamping n’atteint pas les specs");
        loaded = Load(manifest, "longitudinalSlipStiffness", 20);
        Require(loaded.TireLongitudinalSlipStiffness == 20f, "physics.tires.longitudinalSlipStiffness n’atteint pas les specs");

        // Negative, zero and non-finite values are refused, by the manifest loader and by the specs themselves.
        foreach (string field in new[] { "wheelInertiaKgM2", "staticStiffness", "staticVelocityDamping", "longitudinalSlipStiffness" })
            foreach (double bad in new[] { -1.0, 0.0 })
                Require(Refused(manifest, field, bad), $"physics.tires.{field} = {bad} doit être refusé");
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, 0f })
        {
            VehicleSpecs[] invalid = [shipped, shipped, shipped, shipped];
            invalid[0].WheelInertiaKgM2 = bad;
            invalid[1].TireStaticStiffness = bad;
            invalid[2].TireStaticVelocityDamping = bad;
            invalid[3].TireLongitudinalSlipStiffness = bad;
            foreach (VehicleSpecs specs in invalid)
                Require(!specs.IsValid, $"des specs avec une constante de pneu égale à {bad} doivent être invalides");
        }

        void Overridden(string name, Func<VehicleSpecs, VehicleSpecs> change, SurfaceType surface) =>
            Require(Launch(shipped, surface) != Launch(change(shipped), surface),
                $"la surcharge de physics.tires.{name} n’est pas prise en compte par le solveur ({surface})");
    }

    private static VehicleSpecs Load(string manifest, string? field, double? value)
    {
        JsonNode root = JsonNode.Parse(manifest)!;
        if (field is not null) root["physics"]!["tires"]![field] = value;
        return VehicleConfigLoader.LoadPackage(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(root.ToJsonString())))
            .Physics.ToVehicleSpecs();
    }

    private static bool Refused(string manifest, string field, double value)
    {
        try { Load(manifest, field, value); return false; }
        catch (InvalidDataException) { return true; }
    }

    /// <summary>Launch and corner on a flat surface; returns the exact end state so two runs compare bit for bit.</summary>
    internal static (Vector3 Position, Vector3 Velocity, Vector4 Wheels, float Rpm) Launch(VehicleSpecs specs, SurfaceType surface)
    {
        IVehicleSimulation solver = new VehicleSimulator(new SimulationSetup(specs, new FlatTrack(surface)));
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
