using System.Collections.Concurrent;
using RacingGame.Audio;
using RacingGame.Session;

namespace EngineSound.Sim;

/// <summary>État publié à l'écran, lu sans verrou.</summary>
public readonly record struct SimulatorState(double Rpm, double Speed, int Gear, double Throttle, double Brake, double Clutch,
    double Load, bool Cut, bool Running, double Distance, double Peak, double Boost, bool Traction, double Torque, double ClutchSlip, bool ClutchStuck);

/// <summary>Fait avancer la physique et les voix du jeu sur le thread audio ; l'interface poste des commandes.</summary>
public sealed class SimulatorAudio
{
    private const int Chunk = 128, Fade = AudioOut.Rate / 20;
    /// <summary>Durée d'une image du conducteur, en secondes.</summary>
    private const double Frame = 1 / 60.0;

    /// <summary>Les voix montées comme dans le moteur audio du jeu : le moteur à tubes et le reste de la voiture.</summary>
    private sealed class Voices
    {
        public readonly PipeEngineVoice Engine;
        public readonly CarSynth Car;
        public readonly DrivelineQueue Queue = new(GameCar.Hz);

        public Voices(PipeEngineSpec pipes, AudioProfile profile)
        {
            Engine = new PipeEngineVoice(pipes, profile, AudioOut.Rate);
            Car = new CarSynth(profile, AudioOut.Rate) { Driveline = Engine.DrivelineSound, Gears = !Engine.PlaysGears };
            Engine.Attach(Queue);
        }
    }

    private readonly ConcurrentQueue<Action> _commands = new();
    private readonly object _gate = new();
    private GameCar? _car;
    private Voices? _heard, _leaving;
    private AudioProfile _profile = new();
    private SimulatorState _state;
    private List<float>? _record;
    private double _frame;
    private int _fade, _gear;

    /// <summary>Sol, glisse, chocs et pluie, commandés à la main.</summary>
    public RoadEffects Road { get; } = new();
    public DriverInput Input { get; } = new();
    public Listening Listening { get; } = new();
    /// <summary>Volume d'écoute ; 1 : le niveau du jeu.</summary>
    public double Volume = 1;
    public SimulatorState State { get { lock (_gate) return _state; } }
    public bool Recording => _record is not null;
    /// <summary>Son joué, pour les instruments.</summary>
    public SoundTap Tap { get; } = new();

    /// <summary>Charge un véhicule ; ses voix sont calées hors du thread audio.</summary>
    public void Load(GameVehicle vehicle)
    {
        GameCar car = new(vehicle.Physics);
        Voices voices = new(vehicle.Pipes, vehicle.Profile);
        _commands.Enqueue(() => (_car, _heard, _leaving, _profile, _frame, _gear) = (car, voices, null, vehicle.Profile, 0, 0));
    }

    /// <summary>Remonte les voix avec d'autres réglages, comme le jeu à son lancement, et fond des anciennes aux nouvelles.</summary>
    public void Tune(GameVehicle vehicle, PipeEngineSpec pipes)
    {
        Voices voices = new(pipes, vehicle.Profile);
        _commands.Enqueue(() => (_leaving, _heard, _fade) = (_heard, voices, Fade));
    }

    public void Restart() => _commands.Enqueue(() => _car?.Restart());
    public void Shift(int direction) => _commands.Enqueue(() => _car?.Shift(direction));
    public void Pop() => _commands.Enqueue(() => _heard?.Engine.Pop(.9f));

    public void StartRecording() => _commands.Enqueue(() => _record = new List<float>(AudioOut.Rate * 60));

    /// <summary>Arrête l'enregistrement et rend les échantillons stéréo entrelacés.</summary>
    public Task<float[]> StopRecording()
    {
        TaskCompletionSource<float[]> done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _commands.Enqueue(() => { done.SetResult(_record?.ToArray() ?? []); _record = null; });
        return done.Task;
    }

    /// <summary>Remplit un tampon stéréo entrelacé.</summary>
    public void Render(float[] buffer)
    {
        while (_commands.TryDequeue(out Action? command)) command();
        if (_car is not { } car || _heard is null) { Array.Clear(buffer); return; }
        double peak = 0;
        for (int at = 0; at < buffer.Length; at += 2 * Chunk)
            peak = Math.Max(peak, Block(car, _heard, buffer.AsSpan(at, Math.Min(2 * Chunk, buffer.Length - at))));
        Tap.Write(buffer);
        if (_record is not null && _record.Count < AudioOut.Rate * 2 * 600) _record.AddRange(buffer);
        Publish(car, peak);
    }

    /// <summary>Une tranche : le conducteur, la physique, puis les voix ; rend sa crête.</summary>
    private double Block(GameCar car, Voices heard, Span<float> samples)
    {
        int frames = samples.Length / 2;
        double seconds = (double)frames / AudioOut.Rate, peak = 0;
        _frame += seconds;
        if (_frame >= Frame)
        {
            _frame -= Frame;
            car.Drive(Input, Frame);
        }
        car.Advance(seconds, heard.Queue, _leaving?.Queue);
        // Ce que le jeu annonce à part : retour de flamme de la physique, et passage de rapport.
        if (car.Backfired) heard.Engine.Pop(1f);
        int gear = car.TargetGear;
        if (gear != 0 && gear != _gear)
        {
            heard.Car.Shift(gear < _gear);
            _gear = gear;
        }
        AudioVehicleState state = Road.Vehicle(car, _profile);
        Prepare(heard, in state, frames);
        if (_leaving is { } old) Prepare(old, in state, frames);
        Road.BeginBlock(car.Speed, Listening.Inside);
        for (int i = 0; i < samples.Length; i += 2)
        {
            heard.Engine.NextSample(out float left, out float right);
            heard.Car.NextSample(out float carLeft, out float carRight);
            if (_leaving is { } fading)
            {
                fading.Engine.NextSample(out float oldLeft, out float oldRight);
                fading.Car.NextSample(out float oldCarLeft, out float oldCarRight);
                float keep = (float)_fade / Fade;
                (left, right) = (left + (oldLeft - left) * keep, right + (oldRight - right) * keep);
                (carLeft, carRight) = (carLeft + (oldCarLeft - carLeft) * keep, carRight + (oldCarRight - carRight) * keep);
                if (--_fade <= 0) _leaving = null;
            }
            var (addedLeft, addedRight) = Road.Extras();
            if (Road.Enabled) Road.Join(ref left, ref right, carLeft + addedLeft, carRight + addedRight);
            (samples[i], samples[i + 1]) = ((float)(left * Volume), (float)(right * Volume));
            peak = Math.Max(peak, Math.Max(Math.Abs(samples[i]), Math.Abs(samples[i + 1])));
        }
        return peak;
    }

    private void Prepare(Voices voices, in AudioVehicleState state, int frames)
    {
        Listening.Place(voices.Engine, voices.Car, _profile.CarSynth);
        voices.Car.SetVehicle(in state);
        voices.Engine.BeginBlock(frames);
    }

    private void Publish(GameCar car, double peak)
    {
        var sample = car.Sample;
        double slip = sample.Gear > 0 ? sample.EngineRpm - sample.InputRpm : 0;
        SimulatorState state = new(sample.EngineRpm, car.Speed, car.Gear, car.Throttle, car.Brake, car.Clutch, sample.Combustion01, sample.Cut,
            sample.Running, Listening.Inside ? 0 : Listening.Radius, peak, Math.Max(0, sample.BoostAbsoluteBar - 1), car.TractionLimited,
            sample.ShaftTorqueNm / 600, slip, sample.Gear > 0 && Math.Abs(slip) < 5);
        lock (_gate) _state = state;
    }
}
