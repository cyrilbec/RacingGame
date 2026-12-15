using RacingGame.Session;
using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using static RacingGame.Harness.DamageImpacts;

namespace RacingGame.DevTools;

/// <summary>Outil <c>--damage-report</c> ; les chocs de référence sont dans <see cref="DamageImpacts"/>.</summary>
internal static class DamageScenariosTool
{
    /// <summary>Choc : énergie d'événement par zone, impulsion m·Δv (N·s) et charge normale maximale d'un pneu.</summary>
    private static void ReportImpact(VehicleSpecs specs, string label, Impact impact)
    {
        VehicleSimulator solver = Launch(specs, DamageMode.Full, impact, out VehicleFrame frame);
        Vector3 start = frame.State.LinearVelocityMps;
        float maxLoad = 0, maxEnergy = 0, maxSpeedLoss = 0;
        float[] peak = new float[DamageZoneValues.Length];
        for (int i = 0; i < (int)(impact.Seconds * Hz); i++)
        {
            frame = solver.Step(1f / Hz, new DriverInputs());
            PhysicsTelemetry t = solver.ReadTelemetry();
            maxLoad = MathF.Max(maxLoad, MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons)));
            maxSpeedLoss = MathF.Max(maxSpeedLoss, (start - frame.State.LinearVelocityMps).Length());
            for (int z = 0; z < peak.Length; z++) peak[z] = MathF.Max(peak[z], frame.Presentation.Damage!.Value.LastEventEnergyJ[z]);
        }
        maxEnergy = peak.Max();
        string zones = string.Join(" ", AllZones.Where(z => peak[(int)z] > 0).Select(z => $"{z}={peak[(int)z]:F0}"));
        Console.WriteLine($"  Dégâts : {label} : énergie max par zone (J) {zones}, impulsion {specs.MassKg * maxSpeedLoss:F0} N·s, charge normale max d'un pneu {maxLoad:F0} N, écrasement {Describe(frame.Presentation.Damage!.Value)}");
    }

    /// <summary>Atterrissage d'un saut de vibreur : chute libre de 0,15 m sur sol plat, sans mur.</summary>
    private static void ReportLanding(VehicleSpecs specs, float dropMeters)
    {
        Impact none = new(0f, 0f, 0f, new Vector2(1000f, 0f), new Vector2(-1f, 0f), 1f);
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), new StraightBarrier(none.WallPoint, none.WallNormal), Damage: DamageMode.Full));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        VehicleFrame frame = solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag + dropMeters), Quaternion.Identity));
        float maxLoad = 0;
        float[] peak = new float[DamageZoneValues.Length];
        for (int i = 0; i < (int)(1.5f * Hz); i++)
        {
            frame = solver.Step(1f / Hz, new DriverInputs());
            PhysicsTelemetry t = solver.ReadTelemetry();
            maxLoad = MathF.Max(maxLoad, MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons)));
            for (int z = 0; z < peak.Length; z++) peak[z] = MathF.Max(peak[z], frame.Presentation.Damage!.Value.LastEventEnergyJ[z]);
        }
        string zones = string.Join(" ", AllZones.Where(z => peak[(int)z] > 0).Select(z => $"{z}={peak[(int)z]:F0}"));
        Console.WriteLine($"  Dégâts : atterrissage après {dropMeters * 100:F0} cm de chute : énergie max par zone (J) {(zones.Length == 0 ? "aucune" : zones)}, " +
            $"charge normale max d'un pneu {maxLoad:F0} N, {Describe(frame.Presentation.Damage!.Value)}");
    }

    /// <summary>Outil <c>--damage-report</c> : tour propre par circuit livré et chocs de référence.</summary>
    public static void Report(StageSetup stage, string stageName, string vehicleId, VehicleSpecs specs)
    {
        DamageImpacts.MeasureLap(stage, specs, vehicleId, stageName);
        ReportImpact(specs, "choc frontal 30 km/h", Frontal(30f));
        ReportImpact(specs, "choc frontal 60 km/h", Frontal(60f));
        ReportImpact(specs, "choc frontal 100 km/h", Frontal(100f));
        ReportImpact(specs, "choc latéral perpendiculaire 60 km/h", new(60f, 0f, MathF.PI / 2f, new Vector2(0f, 1.35f), new Vector2(0f, -1f), 2f));
        ReportLanding(specs, .05f);
        ReportLanding(specs, .10f);
        ReportLanding(specs, .15f);
    }
}
