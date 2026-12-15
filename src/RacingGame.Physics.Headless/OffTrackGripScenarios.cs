using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Track;
using System.Numerics;

namespace RacingGame.Physics.Headless;

internal static class OffTrackGripScenarios
{
    private const float Dt = 1f / 400f;

    public static void ReportCalibration(VehicleSpecs specs)
    {
        VehicleSpecs unit = Factors(specs, 1f), reduced = Factors(specs, .85f);
        foreach (SurfaceType surface in new[] { SurfaceType.Grass, SurfaceType.Gravel, SurfaceType.Sand, SurfaceType.Dirt })
            Console.WriteLine($"lateral;{surface};{Corner(unit, surface, false, false):F3}");
        float dry = Corner(unit, SurfaceType.TarmacDry, false, false);
        float curbDry = Corner(unit, SurfaceType.Curb, false, true);
        float wet = Corner(unit, SurfaceType.TarmacWet, true, false);
        float curbWet = Corner(unit, SurfaceType.Curb, true, true);
        float grip1 = Brake(unit, SurfaceType.Grass);
        float grip085 = Brake(reduced, SurfaceType.Grass);
        Console.WriteLine($"curb-dry;{curbDry / dry:F3}");
        Console.WriteLine($"curb-wet;{curbWet / wet:F3}");
        Console.WriteLine($"porsche-factor-grass-0.85;{grip085 / grip1:F3}");
        OffTrackGripFactors front = specs.GetTireModel(true).OffTrackGrip ?? new OffTrackGripFactors();
        OffTrackGripFactors rear = specs.GetTireModel(false).OffTrackGrip ?? new OffTrackGripFactors();
        Console.WriteLine($"porsche-factors-front;{front.Grass:F3};{front.Gravel:F3};{front.Sand:F3};{front.Dirt:F3};{front.Curb:F3}");
        Console.WriteLine($"porsche-factors-rear;{rear.Grass:F3};{rear.Gravel:F3};{rear.Sand:F3};{rear.Dirt:F3};{rear.Curb:F3}");
    }

    private static VehicleSpecs Factors(VehicleSpecs specs, float grass)
    {
        var factors = new OffTrackGripFactors(Grass: grass);
        specs.FrontTireModel = specs.GetTireModel(true) with { OffTrackGrip = factors };
        specs.RearTireModel = specs.GetTireModel(false) with { OffTrackGrip = factors };
        return specs;
    }

    private static VehicleSimulator AtSpeed(VehicleSpecs specs, float speed)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, 400);
        AbsModulatorScenarios.Drive(sim, specs, speed, 400);
        return sim;
    }

    private static float Brake(VehicleSpecs specs, SurfaceType surface, bool wet = false)
    {
        VehicleSimulator sim = AtSpeed(specs, 100f / 3.6f);
        sim.SetTrackQuery(new FlatTrack(surface, waterDepthMeters: wet ? .002f : 0f));
        Vector3 start = sim.ReadSnapshot().PositionMeters;
        for (int i = 0; i < 400 * 60; i++)
        {
            sim.Step(Dt, new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = 1 } });
            VehicleRenderSnapshot snapshot = sim.ReadSnapshot();
            if (surface == SurfaceType.TarmacDry)
                Require(sim.ReadTelemetry().FrontLeft.TireContamination == 0f, "contamination sans contact hors piste");
            if (snapshot.LinearVelocityMps.Length() < .5f) return Vector3.Distance(start, snapshot.PositionMeters);
        }
        throw new Exception("Freinage hors piste non terminé.");
    }

    private static float Corner(VehicleSpecs specs, SurfaceType surface, bool wet, bool halfCurb, float speedKmh = 60f)
    {
        float speed = speedKmh / 3.6f;
        float radius = surface == SurfaceType.Dirt ? 45f : 24f;
        VehicleSimulator sim = AtSpeed(specs, speed);
        sim.SetTrackQuery(new GripTrack(surface, wet, halfCurb));
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
        Vector2 center = new(s.PositionMeters.X - heading.Y * radius, s.PositionMeters.Y + heading.X * radius);
        float peak = 0f;
        for (int tick = 0; tick < 4000; tick++)
        {
            Vector2 radial = new(s.PositionMeters.X - center.X, s.PositionMeters.Y - center.Y);
            float error = MathF.IEEERemainder(MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f +
                MathF.Atan((radial.Length() - radius) / 15f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            float current = s.LinearVelocityMps.Length();
            sim.Step(Dt, new DriverInputs { RequestedGear = 3,
                SteeringWheelAngleRad = (MathF.Atan(specs.WheelbaseMeters / radius) + error * .8f) * specs.SteeringRatio,
                Throttle = Math.Clamp(.25f + .3f * (speed - current), 0f, 1f), Brake = Math.Clamp((current - speed) * .2f, 0f, .5f) });
            s = sim.ReadSnapshot(); heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            if (tick < 400 || current < speed * .9f) continue;
            Vector3 lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, s.LinearVelocityMps));
            peak = MathF.Max(peak, MathF.Abs(Vector3.Dot(sim.ReadTelemetry().TotalForceNewtons, lateral)) / (specs.MassKg * 9.80665f));
        }
        return peak;
    }

    private sealed class GripTrack(SurfaceType surface, bool wet, bool halfCurb, bool rightGrass = false) : ITrackQuery
    {
        public bool TryQuery(in Vector3 position, out TrackSurfaceSample sample)
        {
            SurfaceType type = rightGrass && position.Y >= 0f ? SurfaceType.TarmacDry : surface;
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, Surface = type, GripScale = 1f,
                WaterDepthMeters = wet ? .002f : 0f, MaterialId = type == SurfaceType.Curb ? SurfaceMaterialId.Curb : SurfaceMaterialId.Asphalt,
                SecondarySurface = wet ? SurfaceType.TarmacWet : SurfaceType.TarmacDry, SecondarySurfaceWeight = halfCurb ? .5f : 0f };
            return true;
        }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    public static void Contamination()
    {
        var model = new TireContaminationModel();
        TireContaminationSpec spec = SurfaceCatalog.Default.Contamination;
        model.Step(0, 1f, 0f, 0f, 0f, 0f, 10f, 0f, 0f, spec);
        float before = model.Amount(0), shed = 0f;
        for (int i = 0; i < 500; i++)
        {
            model.Step(0, 0f, 0f, 0f, 0f, 1f, 1f, 0f, 0f, spec);
            shed += model.TakeShed(0, out SurfaceType origin);
            if (origin != SurfaceType.Grass) throw new Exception("Origine de contamination incorrecte.");
        }
        float after = model.Amount(0);
        if (MathF.Abs(shed - (before - after)) > .01f * before || after >= .05f * before)
            throw new Exception("Nettoyage ou bilan de contamination incorrect.");
        if (model.Amount(1) != 0f || model.TakeShed(0, out _) != 0f)
            throw new Exception("Contamination inattendue ou dépôt non remis à zéro.");
        if (!new OffTrackGripFactors().IsValid || new OffTrackGripFactors(Grass: .49f).IsValid)
            throw new Exception("Bornes des facteurs de pneu incorrectes.");
    }
}
