using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

public static class RubberScenarios
{
    public static void Verify()
    {
        RubberGrid grid = new(2f, 1f);
        for (int i = 0; i < grid.Rubber.Length; i++) { grid.Rubber[i] = (i % 17) / 16f; grid.Marbles[i] = (i % 9) / 8f; }
        using MemoryStream bytes = new(); grid.Write(bytes); bytes.Position = 0;
        RubberGrid copy = RubberGrid.Read(bytes);
        RubberGrid quantized = grid.QuantizedCopy();
        Require(copy.Rubber.SequenceEqual(quantized.Rubber) && copy.Marbles.SequenceEqual(quantized.Marbles), "quantification en mémoire identique à RRB1");
        for (int i = 0; i < grid.Rubber.Length; i++)
            Require(MathF.Abs(grid.Rubber[i] - copy.Rubber[i]) <= 1f / 65535 && MathF.Abs(grid.Marbles[i] - copy.Marbles[i]) <= 1f / 65535, "quantification");
        byte[] encoded = bytes.ToArray(); encoded[0] = 0;
        Invalid(encoded); Invalid(bytes.ToArray()[..12]);
        RubberGrid interpolation = new(2f, 1f);
        interpolation.Rubber[0] = 1;
        interpolation.Sample(.25f, -1f, out float midpoint, out _);
        interpolation.Sample(1.75f, -1f, out float wrap, out _);
        interpolation.Sample(0, 2f, out float outside, out _);
        Require(midpoint == .5f && wrap == .5f && outside == 0f, "interpolation et bouclage");
        RoadAlignment road = new([new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(2, new Vector3(2, 0, 0), Vector2.UnitX, 0, 0)], []);
        grid.Rubber.Fill(1); grid.Marbles.Clear();
        TrackRubberState state = new(road, grid, new()); grid.Rubber.Clear();
        Require(MathF.Abs(state.GripFactor(SurfaceMaterialId.Asphalt, 0, 0, 0) - 1.04f) < 1e-6f, "gomme sèche et copie");
        Require(MathF.Abs(state.GripFactor(SurfaceMaterialId.Asphalt, 1, 0, 0) - .9f) < 1e-6f, "gomme mouillée");
        Require(state.GripFactor(SurfaceMaterialId.Curb, 1, 0, 0) < state.GripFactor(SurfaceMaterialId.Asphalt, 1, 0, 0), "vibreur mouillé");
        state.Grid.Rubber.Clear(); state.Grid.Marbles.Fill(1);
        Require(MathF.Abs(state.GripFactor(SurfaceMaterialId.Asphalt, 0, 0, 0) - .65f) < 1e-6f, "billes");
        Require(state.GripFactor(SurfaceMaterialId.Grass, 0, 0, 0) == 1, "herbe");
        state.PublishIfDue(0); RubberSnapshot first = state.Latest!; state.PublishIfDue(.1);
        Require(ReferenceEquals(first, state.Latest), "intervalle de publication");
        state.PublishIfDue(.25); Require(state.Latest!.Version == first.Version + 1, "version de publication");

        // Exercise several vectors and a scalar tail, including exact midpoint rounding and clipping.
        RubberGrid channels = new(18.5f, 1.05f);
        for (int i = 0; i < channels.Rubber.Length; i++)
        {
            channels.Rubber[i] = (i % 18 - 1) / 15f;
            channels.Marbles[i] = (i % 21 - 2) / 16f;
            channels.Debris[i] = (i % 17 - 1) / 13f;
        }
        TrackRubberState colored = new(road, channels, new());
        colored.PublishIfDue(0);
        RubberSnapshot snapshot = colored.Latest!;
        for (int i = 0; i < channels.Rubber.Length; i++)
        {
            Require(snapshot.Rg8[2 * i] == Quantize(channels.Rubber[i]) &&
                snapshot.Rg8[2 * i + 1] == Quantize(channels.Marbles[i]) && snapshot.Debris8[i] == Quantize(channels.Debris[i]),
                $"octets de gomme, billes et débris identiques à la quantification scalaire à la cellule {i}");
        }

        static byte Quantize(float value) => (byte)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);
    }
    public static void Determinism(VehicleSpecs specs)
    {
        RoadAlignment road = new([new RoadFrame(0, new Vector3(-100, 0, 0), Vector2.UnitX, 0, 0), new RoadFrame(200, new Vector3(100, 0, 0), Vector2.UnitX, 0, 0)], []);
        RubberGrid grid = new(200, 20); grid.Rubber.Fill(.7f); grid.Marbles.Fill(.1f);
        VehicleSimulator a = new(new SimulationSetup(specs, new AsphaltTrack(SurfaceType.TarmacDry), Rubber: new(road, grid, new())));
        VehicleSimulator b = new(new SimulationSetup(specs, new AsphaltTrack(SurfaceType.TarmacDry), Rubber: new(road, grid, new())));
        VehicleSpawn spawn = new(new Vector3(0, 0, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        a.Reset(spawn); b.Reset(spawn);
        DriverInputs inputs = new() { RequestedGear = 2, Throttle = .6f, SteeringWheelAngleRad = .1f };
        const int warmUpSteps = 400;
        long allocatedBefore = 0;
        for (int i = 0; i < 2000; i++)
        {
            if (i == warmUpSteps) allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            VehicleFrame x = a.Step(.0025f, inputs), y = b.Step(.0025f, inputs);
            Require(x.State == y.State, "déterminisme du solveur avec gomme");
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        Require(allocated == 0, $"le solveur a alloué {allocated} octets avec la gomme");
    }
    public static void Cornering(VehicleSpecs specs)
    {
        float dry = Measure(specs, SurfaceType.TarmacDry, 0, 0, false);
        float empty = Measure(specs, SurfaceType.TarmacDry, 0, 0, true);
        float rubber = Measure(specs, SurfaceType.TarmacDry, 1, 0, true);
        float marbles = Measure(specs, SurfaceType.TarmacDry, 0, 1, true);
        float wet = Measure(specs, SurfaceType.TarmacWet, 0, 0, false);
        float wetRubber = Measure(specs, SurfaceType.TarmacWet, 1, 0, true);
        Console.WriteLine($"  virage : sec {dry:F3} g, grille vide {empty:F3} g, gomme {rubber / dry:P2}, billes {marbles / dry:P2}, pluie {wetRubber / wet:P2}");
        Require(dry == empty, "grille vide : adhérence identique");
        // Porsche guidée par cinématique : mesuré 101,9 % depuis le bloc thermique (plan 98), borne basse 101,5 %.
        Require(rubber / dry >= 1.015f && rubber / dry <= 1.05f, $"gomme sèche : {rubber / dry:P1}");
        Require(marbles / dry <= .75f, $"billes : {marbles / dry:P1}");
        Require(wetRubber / wet >= .87f && wetRubber / wet <= .93f, $"gomme mouillée : {wetRubber / wet:P1}");
    }

    private static float Measure(VehicleSpecs specs, SurfaceType surface, float rubber, float marbles, bool withState)
    {
        const float dt = .0025f, radius = 100f;
        TrackRubberState? state = null;
        if (withState)
        {
            RoadAlignment road = new([new RoadFrame(0, new Vector3(-200, 0, 0), Vector2.UnitX, 0, 0), new RoadFrame(400, new Vector3(200, 0, 0), Vector2.UnitX, 0, 0)], []);
            RubberGrid grid = new(400, 240); grid.Rubber.Fill(rubber); grid.Marbles.Fill(marbles);
            state = new(road, grid, new RubberSettings { PublishIntervalSeconds = 1000 });
        }
        VehicleSimulator sim = new(new SimulationSetup(specs, new AsphaltTrack(surface), Rubber: state));
        sim.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .07f), Quaternion.Identity));
        for (int i = 0; i < 400; i++) sim.Step(dt);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 2, Throttle = 1 });
        for (int i = 0; i < 5600 && sim.ReadSnapshot().LinearVelocityMps.X < 24; i++) sim.Step(dt);
        VehicleRenderSnapshot snapshot = sim.ReadSnapshot();
        Vector2 center = new(snapshot.PositionMeters.X, snapshot.PositionMeters.Y + radius);
        float peak = 0;
        for (int tick = 0; tick < 16000; tick++)
        {
            Vector2 radial = new(snapshot.PositionMeters.X - center.X, snapshot.PositionMeters.Y - center.Y);
            if (MathF.Abs(radial.Length() - radius) > 12) break;
            float speed = snapshot.LinearVelocityMps.Length(), target = 24 + tick * dt * .6f;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, snapshot.Orientation);
            float error = MathF.IEEERemainder(MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f + MathF.Atan((radial.Length() - radius) / 15f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 3, SteeringWheelAngleRad = (MathF.Atan(specs.WheelbaseMeters / radius) + error * .8f) * specs.SteeringRatio,
                Throttle = Math.Clamp(.25f + .3f * (target - speed), 0, 1), Brake = Math.Clamp((speed - target - 1) * .2f, 0, .5f) });
            sim.Step(dt); snapshot = sim.ReadSnapshot();
            Vector3 lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, snapshot.LinearVelocityMps));
            float g = MathF.Abs(Vector3.Dot(sim.ReadTelemetry().TotalForceNewtons, lateral)) / (specs.MassKg * 9.80665f);
            peak = MathF.Max(peak, g);
        }
        return peak;
    }

    private sealed class AsphaltTrack(SurfaceType surface) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Asphalt, Surface = surface, GripScale = 1 };
            return true;
        }
    }
    private static void Invalid(byte[] bytes)
    {
        try { RubberGrid.Read(new MemoryStream(bytes)); } catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Une carte invalide doit être rejetée.");
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
