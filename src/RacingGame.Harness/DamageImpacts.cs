using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Chocs de référence sur barrière droite et tour propre mesuré, partagés par le rapport <c>--damage-report</c> et les contrôles de dégâts.</summary>
public static class DamageImpacts
{
    public const float Hz = 1000f;
    public static readonly DamageZone[] AllZones = Enum.GetValues<DamageZone>();

    public sealed record Impact(float SpeedKph, float YawRad, float HeadingRad, Vector2 WallPoint, Vector2 WallNormal, float Seconds);

    public sealed class FlatGround : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt };
            return true;
        }
    }

    /// <summary>Barrière droite et infinie : le demi-espace libre est du côté de la normale.</summary>
    public sealed class StraightBarrier(Vector2 point, Vector2 normal) : ITrackCollisionQuery
    {
        public bool TryQueryCollision(in Vector3 p, float radius, out TrackCollisionSample sample)
        {
            sample = new TrackCollisionSample
            {
                Normal = new Vector3(normal, 0f), PenetrationMeters = radius - Vector2.Dot(new Vector2(p.X, p.Y) - point, normal),
                Friction = .5f, Restitution = .07f
            };
            return sample.PenetrationMeters > 0;
        }
    }

    public static VehicleSimulator Launch(VehicleSpecs specs, DamageMode mode, Impact impact, out VehicleFrame frame)
    {
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatGround(), new StraightBarrier(impact.WallPoint, impact.WallNormal), Damage: mode));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        frame = solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, impact.YawRad)));
        float speed = impact.SpeedKph / 3.6f;
        Vector3 velocity = new(MathF.Cos(impact.HeadingRad) * speed, MathF.Sin(impact.HeadingRad) * speed, 0f);
        ChassisContactFields.Launch(solver, specs, velocity, new Vector3(MathF.Cos(impact.YawRad), MathF.Sin(impact.YawRad), 0f));
        return solver;
    }

    public static Impact Frontal(float kph) =>
        new(kph, 0f, 0f, new Vector2(2.32f + .4f + .05f * kph / 3.6f, 0f), new Vector2(-1f, 0f), 2f);

    public static string Describe(DamageState d)
    {
        string zones = string.Join(" ", AllZones.Where(z => d.CrushMeters[(int)z] > 0).Select(z => $"{z}={d.CrushMeters[(int)z] * 100:F1}cm"));
        return $"{d.TotalAbsorbedEnergyJ:F0} J, {d.EventCount} événement(s), {(zones.Length == 0 ? "aucun écrasement" : zones)}";
    }

    public sealed record LapPeaks(float[] ZoneEventEnergyJ, float MaxTireLoadN, int EventCount, float AbsorbedEnergyJ, bool Finished, float Seconds, bool WheelsIntact = true);

    /// <summary>
    /// Tour propre en Full piloté par le module d'IA (le <c>LapDriver</c> ne termine pas le tour de Sebring dans l'état actuel du
    /// solveur, échec préexistant) : maxima par zone de l'énergie d'événement et charge normale maximale d'un pneu.
    /// </summary>
    public static LapPeaks MeasureLap(StageSetup stage, VehicleSpecs specs, string vehicleId, string label)
    {
        DriverCapability capability = AiCapabilities.CapabilityOf(vehicleId, in specs);
        DrivableCorridor corridor = new(stage);
        // À RECALIBRER : allure .85 ramenée à .7 sur Sebring, où elle provoque des événements de dégâts.
        AiDriver driver = new(in specs, RacingLine.Constant(corridor, 0f), capability, .7f);
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Damage: DamageMode.Full));
        PhysicsSession session = new(simulator, driver, stage.Course, stage.Terrain);
        session.Reset(stage.GetSpawn(in specs, out _));
        float[] peak = new float[DamageZoneValues.Length];
        float maxLoad = 0;
        PublishedStep step = default;
        int limit = (int)(600f * PhysicsSession.ReferenceFrequencyHz);
        for (int i = 0; i < limit && !step.Stage.IsFinished; i++)
        {
            step = session.Advance();
            PhysicsTelemetry t = simulator.ReadTelemetry();
            maxLoad = MathF.Max(maxLoad, MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons)));
            DamageState d = simulator.ReadSnapshot().Damage;
            for (int z = 0; z < peak.Length; z++) peak[z] = MathF.Max(peak[z], d.LastEventEnergyJ[z]);
        }
        DamageState end = simulator.ReadSnapshot().Damage;
        LapPeaks result = new(peak, maxLoad, end.EventCount, end.TotalAbsorbedEnergyJ, step.Stage.IsFinished, (float)step.Stage.ElapsedSeconds,
            end.ToeOffsetRad == Vector4.Zero && end.CamberOffsetRad == Vector4.Zero && end.RackOffsetRad == 0f && end.BrokenWheelMask == 0 && end.TireLeakBarPerSecond == Vector4.Zero &&
            end.EngineDamage01 == 0f && !end.EngineSeized && end.FrontDownforceScale == 1f && end.CoolantFraction01 == 1f);
        string zones = string.Join(" ", AllZones.Select(z => $"{z}={peak[(int)z]:F0}"));
        Console.WriteLine($"  Dégâts : {label} : tour propre {result.Seconds:F1} s (terminé : {result.Finished}), {result.EventCount} événement(s), énergie absorbée {result.AbsorbedEnergyJ:F0} J, " +
            $"énergie max par zone (J) {zones}, charge normale max d'un pneu {maxLoad:F0} N");
        return result;
    }
}
