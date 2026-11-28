using System.IO.Compression;
using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

internal static class TrackDebrisScenarios
{
    private const float Dt = .0025f;

    public static void DepositAndSweep(VehicleSpecs specs)
    {
        RoadAlignment road = Road(800);
        RubberSettings settings = new() { DebrisSweepPerMeter = 0f, PublishIntervalSeconds = 1000f };
        TrackRubberState state = new(road, new RubberGrid(800, 8), settings);
        SwitchTrack track = new();
        VehicleSimulator sim = new(new SimulationSetup(specs, track, Rubber: state));
        sim.Reset(new VehicleSpawn(new Vector3(50, 0, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        DriverInputs command = new() { RequestedGear = 2, Throttle = .7f };
        for (int i = 0; i < 1200; i++) sim.Step(Dt, command);
        float start = Contamination(sim.ReadTelemetry());
        float x0 = sim.ReadSnapshot().PositionMeters.X;
        track.Grass = false;
        for (int i = 0; i < 48000 && sim.ReadSnapshot().PositionMeters.X - x0 < 300f; i++) sim.Step(Dt, command);
        Require(sim.ReadSnapshot().PositionMeters.X - x0 >= 300f, "300 m d'asphalte non parcourus");
        float end = Contamination(sim.ReadTelemetry());
        float sum = 0f, peak = 0f; int peakRow = 0;
        for (int row = 0; row < state.Grid.StationCells; row++)
        {
            float rowSum = 0f;
            for (int col = 0; col < state.Grid.LateralCells; col++) rowSum += state.Grid.Debris[row * state.Grid.LateralCells + col];
            sum += rowSum;
            if (rowSum > peak) { peak = rowSum; peakRow = row; }
        }
        Require(start > end && sum > 0f && MathF.Abs(sum - (start - end)) < .1f + .1f * start,
            "la somme déposée doit correspondre à la contamination perdue");
        Require(MathF.Abs(peakRow * .5f - x0) < 100f, "le maximum doit rester près du retour sur piste");

        TrackRubberState swept = new(Road(10), new RubberGrid(10, 2), new());
        swept.Grid.Debris.Fill(1f);
        for (int i = 0; i < 20; i++) swept.DepositFromWheel(1, 0, 0, 0, 1000, 1, Dt);
        swept.Grid.Sample(1, 0, out _, out _, out float remaining);
        Require(remaining <= .2f, "vingt passages doivent éliminer au moins 80 % des débris");
        TrackRubberState rain = new(Road(10), new RubberGrid(10, 2), new());
        rain.Grid.Debris.Fill(1f);
        rain.DepositFromWheel(1, 0, 0, 0, 1000, 0, 1f, wet: true);
        rain.Grid.Sample(1, 0, out _, out _, out float washed);
        Require(washed < 1f, "la pluie doit lessiver les débris sous la roue");
    }

    public static void Cornering(VehicleSpecs specs)
    {
        float clean = MeasureCorner(specs, 0f), dirty = MeasureCorner(specs, 1f);
        float ratio = dirty / clean;
        Require(ratio is >= .55f and <= .70f, $"adhérence latérale sur débris : {ratio:P1}");
    }

    public static void FormatAndReplay(VehicleSpecs specs)
    {
        using MemoryStream old = new();
        using (BinaryWriter header = new(old, System.Text.Encoding.UTF8, true))
        {
            RubberGrid legacy = new(2, 1);
            header.Write("RRB1"u8); header.Write((ushort)1); header.Write(2f); header.Write(1f);
            header.Write(legacy.StationCells); header.Write(legacy.LateralCells);
            using BrotliStream compressed = new(old, CompressionLevel.Optimal, true);
            using BinaryWriter payload = new(compressed);
            for (int i = 0; i < legacy.Rubber.Length * 2; i++) payload.Write((ushort)0);
        }
        old.Position = 0;
        RubberGrid v1 = RubberGrid.Read(old);
        foreach (float value in v1.Debris) Require(value == 0f, "les cartes RRB1 v1 n'ont pas de débris");
        TrackRubberState clean = new(Road(2), v1, new());
        clean.Grid.Rubber.Fill(.4f); clean.Grid.Marbles.Fill(.2f);
        float expected = Math.Clamp(1f + .04f * .4f - .35f * .2f, .5f, 1.2f);
        Require(clean.GripFactor(SurfaceMaterialId.Asphalt, 0, 0, 0) == expected,
            "sans débris la formule de gomme doit rester identique");

        RubberGrid initial = new(200, 20); initial.Debris.Fill(.8f);
        using MemoryStream bytes = new(); initial.Write(bytes); bytes.Position = 0;
        RubberGrid restored = RubberGrid.Read(bytes);
        Require(initial.ContentHash().AsSpan().SequenceEqual(restored.ContentHash()), "la carte de débris doit survivre au rejeu");
        VehicleSpawn spawn = new(new Vector3(20, 0, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        string replayPath = Path.GetTempFileName();
        try
        {
            ReplayFile replay = new(new ReplayHeader { VehicleId = "debris", StageId = "debris", PhysicsHz = 400 }, spawn, [], initial);
            replay.Save(replayPath);
            restored = ReplayFile.Load(replayPath).RubberStart ?? throw new Exception("annexe du rejeu absente");
        }
        finally { File.Delete(replayPath); File.Delete(replayPath + ".rubber.bin"); }
        RoadAlignment road = Road(200);
        TrackRubberState a = new(road, initial.QuantizedCopy(), new()), b = new(road, restored, new());
        VehicleSimulator first = new(new SimulationSetup(specs, new SwitchTrack { Grass = false }, Rubber: a));
        VehicleSimulator second = new(new SimulationSetup(specs, new SwitchTrack { Grass = false }, Rubber: b));
        first.Reset(spawn); second.Reset(spawn);
        DriverInputs command = new() { RequestedGear = 2, Throttle = .6f, SteeringWheelAngleRad = .1f };
        for (int i = 0; i < 2000; i++)
            Require(first.Step(Dt, command).State == second.Step(Dt, command).State, "rejeu avec débris non déterministe");
        Require(a.Grid.ContentHash().AsSpan().SequenceEqual(b.Grid.ContentHash()), "les cartes du rejeu divergent");
    }

    private static float MeasureCorner(VehicleSpecs specs, float debris)
    {
        TrackRubberState state = new(Road(400), new RubberGrid(400, 240), new RubberSettings { DebrisSweepPerMeter = 0, PublishIntervalSeconds = 1000 });
        state.Grid.Debris.Fill(debris);
        VehicleSimulator sim = new(new SimulationSetup(specs, new SwitchTrack { Grass = false }, Rubber: state));
        sim.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .07f), Quaternion.Identity));
        for (int i = 0; i < 400; i++) sim.Step(Dt);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 2, Throttle = 1 });
        for (int i = 0; i < 5600 && sim.ReadSnapshot().LinearVelocityMps.X < 24; i++) sim.Step(Dt);
        VehicleRenderSnapshot snapshot = sim.ReadSnapshot();
        Vector2 center = new(snapshot.PositionMeters.X, snapshot.PositionMeters.Y + 100f);
        float peak = 0f;
        for (int tick = 0; tick < 16000; tick++)
        {
            Vector2 radial = new(snapshot.PositionMeters.X - center.X, snapshot.PositionMeters.Y - center.Y);
            if (MathF.Abs(radial.Length() - 100f) > 12f) break;
            float speed = snapshot.LinearVelocityMps.Length(), target = 24f + tick * Dt * .6f;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, snapshot.Orientation);
            float error = MathF.IEEERemainder(MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f + MathF.Atan((radial.Length() - 100f) / 15f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 3, SteeringWheelAngleRad = (MathF.Atan(specs.WheelbaseMeters / 100f) + error * .8f) * specs.SteeringRatio,
                Throttle = Math.Clamp(.25f + .3f * (target - speed), 0, 1), Brake = Math.Clamp((speed - target - 1) * .2f, 0, .5f) });
            sim.Step(Dt); snapshot = sim.ReadSnapshot();
            Vector3 lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, snapshot.LinearVelocityMps));
            peak = MathF.Max(peak, MathF.Abs(Vector3.Dot(sim.ReadTelemetry().TotalForceNewtons, lateral)) / (specs.MassKg * 9.80665f));
        }
        return peak;
    }

    private static float Contamination(PhysicsTelemetry t) => t.FrontLeft.TireContamination + t.FrontRight.TireContamination + t.RearLeft.TireContamination + t.RearRight.TireContamination;
    private static RoadAlignment Road(float length) => new([new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(length, new Vector3(length, 0, 0), Vector2.UnitX, 0, 0)], []);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    private sealed class SwitchTrack : ITrackQuery
    {
        public bool Grass = true;
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f,
                MaterialId = Grass ? SurfaceMaterialId.Grass : SurfaceMaterialId.Asphalt,
                Surface = Grass ? SurfaceType.Grass : SurfaceType.TarmacDry };
            return true;
        }
    }
}
