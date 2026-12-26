using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Setup;
using RacingGame.Session;
using RacingGame.Session.Driving;

namespace RacingGame.Host.Workshop;

/// <summary>
/// Lien d'une partie en solo avec l'atelier voiture (<c>tools/car_workshop</c>) : il reçoit les réglages A et B, les installe en roulant et renvoie les
/// relevés. Sans atelier ouvert, <see cref="TryConnect"/> rend null et la partie est composée comme d'habitude.
/// </summary>
internal sealed class VehicleWorkshop : IDisposable
{
    private const int SendPeriodMilliseconds = 40;

    private readonly NamedPipeClientStream _pipe;
    private readonly Func<string, VehicleSpecs> _read;
    private readonly VehicleSpecs _origin;
    private readonly BlockingCollection<WorkshopMessage> _outgoing = new(256);
    private readonly ConcurrentQueue<string> _notices = new();
    private readonly WorkshopPoint[] _points = new WorkshopPoint[1024];
    private SimulationSetup _setup;
    private WorkshopCar? _car;
    private int _announcedSlot;
    private volatile bool _closed;

    private VehicleWorkshop(NamedPipeClientStream pipe, in VehicleSpecs origin, Func<string, VehicleSpecs> read) => (_pipe, _origin, _read) = (pipe, origin, read);

    /// <param name="origin">Voiture chargée par la partie : le réglage A de départ.</param>
    /// <param name="read">Spécifications d'un texte de <c>vehicle.json</c>, avec l'essence, le pilote, le composé et le réglage de garage de la partie.</param>
    public static VehicleWorkshop? TryConnect(string pipeName, in VehicleSpecs origin, Func<string, VehicleSpecs> read)
    {
        NamedPipeClientStream pipe = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try { pipe.Connect(0); }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            pipe.Dispose();
            return null;
        }
        return new VehicleWorkshop(pipe, in origin, read);
    }

    /// <summary>Solveur du joueur ; les autres voitures de la partie n'en font pas partie.</summary>
    public IVehicleSimulation CreateCar(SimulationSetup setup, SimulationRate rate)
    {
        _setup = setup;
        return _car = new WorkshopCar(new VehicleSimulator(setup), rate, Tuning(in _origin, null), text => Post(new(WorkshopVerb.Notice) { Text = text }));
    }

    public ForceFeedbackProcessorCatalog CreateProcessors() => ForceFeedbackProcessorCatalog.CreateDefault(
        (settings, gain, rate, system) => new WorkshopSteering(new ForceFeedbackProcessor(settings, gain, rate, system), settings, () => _car));

    /// <summary>La partie est composée : salue l'atelier et commence à l'écouter.</summary>
    public void Start(ConfiguredDriver? driver, WorkshopMessage hello)
    {
        _car!.SyncGear = driver is null ? null : driver.SyncGear;
        Post(hello);
        new Thread(Read) { IsBackground = true, Name = "Workshop link (read)" }.Start();
        new Thread(Write) { IsBackground = true, Name = "Workshop link (write)" }.Start();
    }

    /// <summary>Appui sur un bouton ou une touche pendant la conduite, transmis à l'atelier (raccourcis).</summary>
    public void OnPress(DevicePress press) =>
        Post(new(WorkshopVerb.Press) { Text = $"{press.Device.Name} · {(press.Device.Backend == DeviceIdentity.KeyboardBackend ? KeyName(press.Input.Code) : $"{press.Input.Kind} {press.Input.Code}")}" });

    private static string KeyName(int code) => HostKeyboard.Elements.FirstOrDefault(e => e.Code == code)?.Name ?? $"{code}";

    /// <summary>Avis de l'atelier, montrés par le thread principal.</summary>
    public void Tick(Action<string> notice)
    {
        while (_notices.TryDequeue(out string? text)) notice(text);
    }

    public void Dispose()
    {
        _closed = true;
        _pipe.Dispose();
    }

    /// <summary>File bornée : un atelier qui ne lit plus ne retient jamais la partie.</summary>
    private void Post(WorkshopMessage message)
    {
        if (!_closed) _outgoing.TryAdd(message);
    }

    private WorkshopTuning Tuning(in VehicleSpecs specs, WorkshopMix? mix)
    {
        float origin = _origin.Cockpit?.SteeringWeight ?? new ForceFeedbackSettings().NominalGain, weight = specs.Cockpit?.SteeringWeight ?? origin;
        return new WorkshopTuning(origin > 0f ? weight / origin : 1f, specs.Steering?.System, mix);
    }

    private void Read()
    {
        try
        {
            using StreamReader reader = new(_pipe, new UTF8Encoding(false), false, 1 << 16, leaveOpen: true);
            while (!_closed && reader.ReadLine() is { } line)
                if (WorkshopMessage.Parse(line) is { } message) Handle(message);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException) { }
        _closed = true;
    }

    private void Handle(WorkshopMessage message)
    {
        WorkshopCar car = _car!;
        int slot = message.Slot == 1 ? 1 : 0;
        switch (message.Verb)
        {
            case WorkshopVerb.Car:
                string error = "";
                try
                {
                    VehicleSpecs specs = _read(message.Manifest ?? "");
                    car.SetCar(slot, new VehicleSimulator(_setup with { Specs = specs }), Tuning(in specs, message.Mix));
                }
                catch (Exception e) when (e is InvalidDataException or JsonException or ArgumentException) { error = e.Message; }
                Post(new(WorkshopVerb.Car) { Slot = slot, Text = error });
                break;
            case WorkshopVerb.Use: car.Use(slot); break;
            case WorkshopVerb.Mark: car.Mark(); break;
            case WorkshopVerb.Return: car.Return(); break;
            case WorkshopVerb.Rewind when float.IsFinite(message.Seconds): car.Rewind(message.Seconds); break;
        }
        if (message.Text is { Length: > 0 } text && _notices.Count < 32) _notices.Enqueue(text);
    }

    private void Write()
    {
        try
        {
            using StreamWriter writer = new(_pipe, new UTF8Encoding(false), 1 << 16, leaveOpen: true) { NewLine = "\n" };
            while (!_closed)
            {
                if (_outgoing.TryTake(out WorkshopMessage? message, SendPeriodMilliseconds)) writer.WriteLine(message.ToLine());
                if (_car!.ActiveSlot is int slot && slot != _announcedSlot) writer.WriteLine(new WorkshopMessage(WorkshopVerb.Use) { Slot = _announcedSlot = slot }.ToLine());
                if (_car.ReadPoints(_points) is int count and > 0)
                    writer.WriteLine(new WorkshopMessage(WorkshopVerb.Points) { Points = MemoryMarshal.AsBytes(_points.AsSpan(0, count)).ToArray() }.ToLine());
                writer.Flush();
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException) { }
        _closed = true;
    }

    /// <summary>Lecteur des essais d'une partie : même chemin que son chargement.</summary>
    public static Func<string, VehicleSpecs> Reader(HostOptions options, VehicleSetup? setup, string? compound) => text =>
    {
        using MemoryStream json = new(Encoding.UTF8.GetBytes(text));
        return VehicleConfigLoader.LoadPackage(json, setup, new List<string>()).Physics.ToVehicleSpecs(options.FuelLoadKg, options.DriverMassKg, compound);
    };
}
