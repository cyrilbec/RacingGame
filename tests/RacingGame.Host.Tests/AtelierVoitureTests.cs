using System.IO.Pipes;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Host.Workshop;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Côté jeu de l'atelier voiture (<c>tools/car_workshop</c>) : échange de réglages, retour à un point et lien.</summary>
public sealed class AtelierVoitureTests
{
    private const string Vehicle = "2024_porsche_992_gt3_r";
    private const float Step = 1f / 1000f;
    private static readonly FlatTrack Track = new(SurfaceType.TarmacDry);

    private static string Manifest => Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles", Vehicle, "vehicle.json");
    private static VehicleSimulator Car(Action<JsonNode>? change = null)
    {
        JsonNode manifest = JsonNode.Parse(File.ReadAllText(Manifest))!;
        change?.Invoke(manifest["physics"]!);
        using MemoryStream json = new(Encoding.UTF8.GetBytes(manifest.ToJsonString()));
        return new VehicleSimulator(new SimulationSetup(VehicleConfigLoader.LoadPackage(json).Physics.ToVehicleSpecs(), Track));
    }

    private static WorkshopCar Workshop(List<string>? reports = null) =>
        new(Car(), new SimulationRate(1000), new WorkshopTuning(1f, null, null), text => reports?.Add(text));

    private static VehicleSpawn Spawn => new(new Vector3(0, 0, .5f), Quaternion.Identity, 1);

    /// <summary>Départ, puis virage serré en accélérant : pneus, boîte et direction travaillent.</summary>
    private static DriverInputs Inputs(int step) => new()
    {
        Throttle = step < 500 ? 0f : .8f, SteeringWheelAngleRad = step < 2500 ? 0f : .9f, RequestedGear = step < 3000 ? 1 : 2, DigitalClutch = true
    };

    private static byte[] State(ISimulationStateStore car)
    {
        byte[] state = new byte[car.StateSizeBytes];
        car.SaveState(state);
        return state;
    }

    private static void Drive(WorkshopCar car, int from, int to, Action<int, VehicleStepResult>? each = null)
    {
        for (int i = from; i < to; i++)
        {
            DriverInputs inputs = Inputs(i);
            VehicleStepResult result = car.Advance(Step, in inputs);
            each?.Invoke(i, result);
        }
    }

    [Fact(DisplayName = "atelier : échanger deux réglages identiques à chaque pas ne change pas un bit de la trajectoire")]
    public void Echange_neutre()
    {
        VehicleSimulator reference = Car();
        WorkshopCar car = Workshop();
        car.SetCar(1, Car(), new WorkshopTuning(1f, null, null));
        reference.Reset(Spawn);
        car.Reset(Spawn);
        for (int i = 0; i < 4000; i++)
        {
            DriverInputs inputs = Inputs(i);
            reference.Advance(Step, in inputs);
            car.Use(i & 1);
            car.Advance(Step, in inputs);
        }
        Assert.True(reference.ReadSnapshot().LinearVelocityMps.Length() > 8f, "l'essai doit rouler");
        Assert.Equal(State(reference), State(car));
    }

    [Fact(DisplayName = "atelier : retour au point retenu, état exact, voiture figée puis rendue sur le bon rapport")]
    public void Retour_au_point()
    {
        WorkshopCar car = Workshop();
        int gear = 0;
        car.SyncGear = g => gear = g;
        car.Reset(Spawn);
        Drive(car, 0, 2800);
        car.Mark();
        byte[] marked = State(car);
        Drive(car, 2800, 4200);
        Assert.NotEqual(marked, State(car));
        car.Return();
        int hold = (int)(WorkshopCar.HoldSeconds * 1000);
        Drive(car, 4200, 4200 + hold);
        Assert.Equal(marked, State(car));
        Assert.Equal(1, gear);
        Drive(car, 4200 + hold, 4210 + hold);
        Assert.NotEqual(marked, State(car));
    }

    [Fact(DisplayName = "atelier : retour en arrière de quelques secondes, au quart de seconde près")]
    public void Retour_en_arriere()
    {
        WorkshopCar car = Workshop();
        car.Reset(Spawn);
        List<float> x = [];
        Drive(car, 0, 2400, (_, r) => x.Add(r.State.PositionMeters.X));
        car.Rewind(1f);
        Drive(car, 2400, 2401, (_, r) => x.Add(r.State.PositionMeters.X));
        Assert.InRange(x[^1], x[2400 - 1300], x[2400 - 900]);
    }

    [Fact(DisplayName = "atelier : le couple passe d'un réglage à l'autre et reprend après un retour sans à-coup")]
    public void Couple_sans_marche()
    {
        List<string> reports = [];
        WorkshopCar car = Workshop(reports);
        car.SetCar(1, Car(physics => physics["steering"]!["assist"]!["lowSlope"] = 0f), new WorkshopTuning(1f, null, null));
        car.Reset(Spawn);
        float before = 0f, step = 0f, last = 0f;
        void Watch(int i, VehicleStepResult r)
        {
            float torque = r.ForceFeedback!.Value.SteeringWheelTorqueNm;
            if (i > 2600) step = Math.Max(step, Math.Abs(torque - last));
            last = torque;
        }
        Drive(car, 0, 3600, Watch);
        before = last;
        float usual = step;
        car.Use(1);
        Drive(car, 3600, 4000, Watch);
        Assert.True(Math.Abs(last - before) > 2f, $"l'assistance retirée doit se sentir : {before} puis {last} N·m");
        car.Rewind(.5f);
        Drive(car, 4000, 6500, Watch);
        Assert.True(step < Math.Max(usual, .6f), $"marche de {step} N·m en un pas ({usual} avant l'échange)");
        Assert.Empty(reports);
    }

    [Fact(DisplayName = "atelier : une partie se relie, reçoit un réglage, bascule et renvoie ses relevés ")]
    public void Lien_de_bout_en_bout()
    {
        string pipeName = HeadlessEnvironment.UniqueName("rg-atelier-"), userData = Path.Combine(Path.GetTempPath(), pipeName);
        Directory.CreateDirectory(userData);
        HostOptions Options(SteppedHost pace) => new()
        {
            LoopOptions = pace.LoopOptions, Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), userData, HostEngine.Godot),
            VehicleId = Vehicle, StageId = "sebring", SimulatedControls = true, WorkshopPipe = pipeName
        };
        try
        {
            Assert.Null(VehicleWorkshop.TryConnect(pipeName, default, _ => default));
            using NamedPipeServerStream server = new(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            Task accepted = server.WaitForConnectionAsync(TestContext.Current.CancellationToken);
            using SteppedHost pace = new();
            using GameHost host = GameHost.Create(Options(pace));
            HeadlessEnvironment.Until(() => accepted.IsCompletedSuccessfully, "la partie doit se relier à l'atelier");
            pace.Start(host);
            using StreamReader reader = new(server, leaveOpen: true);
            using StreamWriter writer = new(server, leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
            FrameView view = default;

            WorkshopMessage Next(WorkshopVerb verb)
            {
                for (int i = 0; i < 2000; i++)
                {
                    Task<string?> line = reader.ReadLineAsync(TestContext.Current.CancellationToken).AsTask();
                    HeadlessEnvironment.Until(() =>
                    {
                        if (!line.IsCompleted) pace.Image(1d / 60d, ref view);
                        return line.IsCompleted;
                    }, $"{verb} attendu");
                    if (WorkshopMessage.Parse(line.GetAwaiter().GetResult() ?? throw new EndOfStreamException()) is { } message && message.Verb == verb) return message;
                }
                throw new TimeoutException($"{verb} jamais reçu");
            }

            WorkshopMessage hello = Next(WorkshopVerb.Hello);
            Assert.Equal((Vehicle, "sebring"), (hello.Vehicle, hello.Stage));
            string text = File.ReadAllText(hello.Manifest!);
            writer.WriteLine(new WorkshopMessage(WorkshopVerb.Car) { Slot = 1, Manifest = "{}" }.ToLine());
            Assert.NotEqual("", (Next(WorkshopVerb.Car)).Text ?? "");
            writer.WriteLine(new WorkshopMessage(WorkshopVerb.Car) { Slot = 1, Manifest = text }.ToLine());
            Assert.Equal("", (Next(WorkshopVerb.Car)).Text ?? "");
            writer.WriteLine(new WorkshopMessage(WorkshopVerb.Use) { Slot = 1 }.ToLine());
            Assert.Equal(1, (Next(WorkshopVerb.Use)).Slot);
            WorkshopMessage points = Next(WorkshopVerb.Points);
            WorkshopPoint[] read = MemoryMarshal.Cast<byte, WorkshopPoint>(points.Points!).ToArray();
            Assert.All(read.Zip(read.Skip(1)), p => Assert.Equal(1f / hello.Rate, p.Second.Time - p.First.Time, 3));
            Assert.False(host.Loop!.HasFailed);
        }
        finally { Directory.Delete(userData, true); }
    }
}
