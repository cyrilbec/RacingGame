using System.Collections.Concurrent;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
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
    /// <summary>Comparaison : durée de chaque son en alternance, niveau visé et amplification maximale de la différence seule.</summary>
    private const double Turn = .7, EffectLevel = .1, MostBoost = 12;
    private static readonly double BlinkAlpha = 1 - Math.Exp(-1 / (.008 * AudioOut.Rate)), PowerAlpha = 1 - Math.Exp(-1 / (.2 * AudioOut.Rate));

    /// <summary>Les voix montées comme dans le moteur audio du jeu : le moteur à tubes et le reste de la voiture.</summary>
    private sealed class Voices
    {
        public readonly PipeEngineVoice Engine;
        public readonly CarSynth Car;
        public readonly DrivelineQueue Queue = new(GameCar.Hz);
        public readonly CarSynthSpec Place;

        public Voices(GameVehicle vehicle, Tuned tuned)
        {
            // Une copie : l'interface continue de modifier ses réglages.
            Tuned own = tuned.Copy();
            AudioProfile profile = vehicle.Profile(Place = own.Car);
            own.Pipes.Realism = own.Extra;
            Engine = new PipeEngineVoice(own.Pipes, profile, AudioOut.Rate);
            Car = new CarSynth(profile, AudioOut.Rate) { Driveline = Engine.DrivelineSound, Gears = !Engine.PlaysGears };
            Engine.Attach(Queue);
        }

        public void Next(out float left, out float right, out float carLeft, out float carRight)
        {
            Engine.NextSample(out left, out right);
            Car.NextSample(out carLeft, out carRight);
        }
    }

    /// <summary>
    /// Ce que l'on écoute : la voiture seule, ou comparée à la même voiture dont un réglage diffère. Les deux jeux de voix partent
    /// ensemble avec les mêmes tirages : leur différence est ce que le réglage fait entendre.
    /// </summary>
    private sealed record Heard(Voices With, Voices? Without, bool Alone)
    {
        public IEnumerable<Voices> All => Without is null ? [With] : [With, Without];
    }

    private readonly ConcurrentQueue<Action> _commands = new();
    private readonly object _gate = new();
    private GameCar? _car;
    private Heard? _heard, _leaving;
    private DrivelineQueue[] _queues = [];
    private AudioProfile _profile = new();
    private float[] _effect = [];
    private double _turn, _blink, _boost = 1, _power;
    private SimulatorState _state;
    private List<float>? _record;
    private double _frame;
    private int _fade, _gear;

    /// <summary>Sol, bosses et pluie, commandés à la main.</summary>
    public RoadEffects Road { get; } = new();
    /// <summary>Pneus et carrosserie calculés depuis la physique.</summary>
    public ContactPlayer Contacts { get; } = new();
    public DriverInput Input { get; } = new();
    public Listening Listening { get; } = new();
    /// <summary>Volume d'écoute ; 1 : le niveau du jeu.</summary>
    public double Volume = 1;
    public SimulatorState State { get { lock (_gate) return _state; } }
    /// <summary>Vrai pendant la moitié de l'alternance qui joue la valeur opposée.</summary>
    public bool Opposed => _blink > .5;
    public bool Recording => _record is not null;
    /// <summary>Son joué, pour les instruments.</summary>
    public SoundTap Tap { get; } = new();

    /// <summary>Ce que le réglage comparé fait entendre, seul ; muet sans comparaison.</summary>
    public SoundTap Effect { get; } = new();

    /// <summary>Charge un véhicule ; ses voix sont calées hors du thread audio.</summary>
    public void Load(GameVehicle vehicle)
    {
        GameCar car = new(vehicle.Physics);
        Heard heard = new(new Voices(vehicle, vehicle.Tuned with { Extra = new PipeRealism() }), null, false);
        AudioProfile profile = vehicle.Profile(vehicle.Tuned.Car);
        ContactVoice contacts = new(ContactAcoustics.From(vehicle.Specs, vehicle.Tuned.Car.OpenCockpit, vehicle.Tuned.Car.TireRoll), vehicle.Contacts, AudioOut.Rate, ContactVoice.ShareFor(profile));
        CabinVibrationSynth? cabin = vehicle.CabinVibration is { } spec ? new(spec, AudioOut.Rate) : null;
        _commands.Enqueue(() =>
        {
            (_car, _profile, _frame, _gear) = (car, profile, 0, 0);
            Contacts.Load(vehicle, contacts, cabin);
            Play(heard, null);
        });
    }

    /// <summary>Remonte les voix avec d'autres réglages, comme le jeu à son lancement, et fond des anciennes aux nouvelles.</summary>
    /// <param name="without">Réglages opposés à <paramref name="tuned"/> ; nul : pas de comparaison.</param>
    /// <param name="alone">Vrai : seule la différence s'entend. Faux : les deux sons alternent.</param>
    public void Tune(GameVehicle vehicle, Tuned tuned, Tuned? without = null, bool alone = false)
    {
        Voices? other = null;
        Voices with = null!;
        Parallel.Invoke(() => with = new Voices(vehicle, tuned), () => other = without is null ? null : new Voices(vehicle, without));
        Heard heard = new(with, other, alone);
        float roll = (float)tuned.Car.TireRoll;
        EngineIrregularitySpecs defects = tuned.Copy().Defects;
        _commands.Enqueue(() =>
        {
            Contacts.SetRoll(roll);
            _car?.Spoil(defects);
            Play(heard, _heard);
        });
    }

    private void Play(Heard heard, Heard? leaving)
    {
        (_heard, _leaving, _fade) = (heard, leaving, Fade);
        if (leaving?.Without is null) (_turn, _blink, _boost, _power) = (0, 0, 1, 0);
        _queues = [.. heard.All.Concat(leaving?.All ?? []).Select(v => v.Queue)];
    }

    public void Restart() => _commands.Enqueue(() => _car?.Restart());
    public void Shift(int direction) => _commands.Enqueue(() => _car?.Shift(direction));
    /// <summary>Joue un essai de contact, calculé par le solveur du jeu.</summary>
    public void Try(int trial) => Contacts.Play(trial, _commands.Enqueue);
    public void EndTrial() => Contacts.Stop(_commands.Enqueue);
    public void Pop() => _commands.Enqueue(() => Pop(.9f));

    private void Pop(float strength)
    {
        foreach (Voices v in _heard?.All ?? []) v.Engine.Pop(strength);
    }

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
        if (_effect.Length != buffer.Length) _effect = new float[buffer.Length];
        for (int at = 0; at < buffer.Length; at += 2 * Chunk)
        {
            int length = Math.Min(2 * Chunk, buffer.Length - at);
            peak = Math.Max(peak, Block(car, _heard, buffer.AsSpan(at, length), _effect.AsSpan(at, length)));
        }
        Tap.Write(buffer);
        Effect.Write(_effect);
        if (_record is not null && _record.Count < AudioOut.Rate * 2 * 600) _record.AddRange(buffer);
        Publish(car, peak);
    }

    /// <summary>Une tranche : le conducteur, la physique, puis les voix ; rend sa crête.</summary>
    private double Block(GameCar car, Heard heard, Span<float> samples, Span<float> effect)
    {
        int frames = samples.Length / 2;
        double seconds = (double)frames / AudioOut.Rate, peak = 0;
        _frame += seconds;
        if (_frame >= Frame)
        {
            _frame -= Frame;
            car.Drive(Input, Frame);
        }
        Listening.Advance((Contacts.TrialMps ?? car.Speed) * seconds);
        car.SetGround(Road.Left, Road.Right, Road.KerbPitch, Road.KerbHeightMm / 1000);
        car.Advance(seconds, _queues, Contacts);
        // Ce que le jeu annonce à part : retour de flamme de la physique, et passage de rapport.
        if (car.Backfired) Pop(1f);
        int gear = car.TargetGear;
        if (gear != 0 && gear != _gear)
        {
            foreach (Voices v in heard.All) v.Car.Shift(gear < _gear);
            _gear = gear;
        }
        AudioVehicleState state = Road.Vehicle(car, _profile);
        Prepare(heard, in state, frames);
        if (_leaving is { } old) Prepare(old, in state, frames);
        Road.BeginBlock(car.Speed, Listening.Inside);
        Contacts.BeginBlock(frames, Listening);
        _turn = (_turn + seconds / (2 * Turn)) % 1;
        _boost += (Math.Clamp(EffectLevel / Math.Sqrt(_power + 1e-9), 1, MostBoost) - _boost) * Math.Min(1, seconds / .3);
        for (int i = 0; i < samples.Length; i += 2)
        {
            _blink += ((_turn >= .5 ? 1 : 0) - _blink) * BlinkAlpha;
            Mix(heard, out float left, out float right, out float carLeft, out float carRight, out (float Left, float Right) alone);
            float road = heard.Alone ? 0 : 1;
            (effect[i], effect[i + 1]) = alone;
            _power += (.5 * (alone.Left * alone.Left + alone.Right * alone.Right) - _power) * PowerAlpha;
            if (_leaving is { } fading)
            {
                Mix(fading, out float oldLeft, out float oldRight, out float oldCarLeft, out float oldCarRight, out _);
                float keep = (float)_fade / Fade;
                (left, right) = (left + (oldLeft - left) * keep, right + (oldRight - right) * keep);
                (carLeft, carRight) = (carLeft + (oldCarLeft - carLeft) * keep, carRight + (oldCarRight - carRight) * keep);
                road += ((fading.Alone ? 0 : 1) - road) * keep;
                if (--_fade <= 0) (_leaving, _queues) = (null, [.. heard.All.Select(v => v.Queue)]);
            }
            var (addedLeft, addedRight) = Road.Extras();
            var (contactLeft, contactRight) = Contacts.Next();
            (addedLeft, addedRight) = (addedLeft + contactLeft, addedRight + contactRight);
            if (Road.Enabled) Road.Join(ref left, ref right, carLeft + addedLeft * road, carRight + addedRight * road);
            (samples[i], samples[i + 1]) = ((float)(left * Volume), (float)(right * Volume));
            peak = Math.Max(peak, Math.Max(Math.Abs(samples[i]), Math.Abs(samples[i + 1])));
        }
        return peak;
    }

    /// <summary>La voiture ; ou en alternance avec et sans le réglage comparé ; ou leur seule différence, amplifiée si elle est faible.</summary>
    private void Mix(Heard heard, out float left, out float right, out float carLeft, out float carRight, out (float Left, float Right) alone)
    {
        heard.With.Next(out left, out right, out carLeft, out carRight);
        alone = default;
        if (heard.Without is not { } without) return;
        without.Next(out float l, out float r, out float cl, out float cr);
        alone = (left - l + (Road.Enabled ? carLeft - cl : 0), right - r + (Road.Enabled ? carRight - cr : 0));
        if (heard.Alone)
        {
            float gain = (float)_boost;
            (left, right, carLeft, carRight) = ((left - l) * gain, (right - r) * gain, (carLeft - cl) * gain, (carRight - cr) * gain);
            return;
        }
        float other = (float)_blink;
        (left, right, carLeft, carRight) = (left + (l - left) * other, right + (r - right) * other, carLeft + (cl - carLeft) * other, carRight + (cr - carRight) * other);
    }

    private void Prepare(Heard heard, in AudioVehicleState state, int frames)
    {
        foreach (Voices v in heard.All)
        {
            Listening.Place(v.Engine, v.Car, v.Place);
            v.Car.SetVehicle(in state);
            v.Engine.BeginBlock(frames);
        }
    }

    private void Publish(GameCar car, double peak)
    {
        var sample = car.Sample;
        double slip = sample.Gear > 0 ? sample.EngineRpm - sample.InputRpm : 0;
        SimulatorState state = new(sample.EngineRpm, car.Speed, car.Gear, car.Throttle, car.Brake, car.Clutch, sample.Combustion01, sample.Cut,
            sample.Running, Listening.Inside ? 0 : Listening.Trackside ? Listening.PostMeters : Listening.Radius, peak, Math.Max(0, sample.BoostAbsoluteBar - 1), car.TractionLimited,
            sample.ShaftTorqueNm / 600, slip, sample.Gear > 0 && Math.Abs(slip) < 5);
        lock (_gate) _state = state;
    }
}
