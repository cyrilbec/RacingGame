using System.Collections.Concurrent;
using RacingGame.Audio;

namespace EngineSound.Sim;

/// <summary>État publié à l'écran, lu sans verrou.</summary>
public readonly record struct SimulatorState(double Rpm, double Speed, int Gear, double Throttle, double Brake, double Clutch,
    double Load, bool Cut, bool Running, double Distance, double Peak, double Boost, double Valve, bool Traction, int Pops, double Torque = 0,
    double ClutchSlip = 0, bool ClutchStuck = false);

/// <summary>Relie mécanique, synthétiseur et écoute sur le thread audio ; l'interface poste des commandes.</summary>
public sealed class SimulatorAudio
{
    private readonly ConcurrentQueue<Action> _commands = new();
    private EngineSynthCore? _synth;
    private EngineSynthSpec _spec = new();
    private Drivetrain? _car;
    private CarSynthSpec _place = new();
    private CarSoundCore? _body;
    private readonly DrivelineFeel _driveline = new(LoopSet.Rate);
    private double _gain = 1, _cabinGain = 1, _popChance, _box, _torque, _knock, _steady, _shake;
    private bool _wasReal;
    private List<float>? _record;
    private readonly object _gate = new();
    private SimulatorState _state;
    private bool _wasCut;
    private PipeRunner? _pipe;
    private int _pops;
    private EngineNoise _noise = new(5);

    /// <summary>Température du moteur (0 froid, 1 chaud).</summary>
    public double Warmth = 1;

    /// <summary>Sol, glisse, chocs et pluie, commandés à la main.</summary>
    public RoadEffects Road { get; } = new();

    /// <summary>Volume d'une voiture de référence ; 1 : le niveau du site.</summary>
    public double PipeVolume = 1;

    public DriverInput Input { get; } = new();
    public Listening Listening { get; } = new(LoopSet.Rate);
    public SimulatorState State { get { lock (_gate) return _state; } }
    public bool Recording => _record is not null;
    /// <summary>Son joué, pour les instruments.</summary>
    public SoundTap Tap { get; } = new();

    /// <summary>Charge un moteur ; <paramref name="keepCar"/> garde la voiture en marche et ne change que le moteur entendu.</summary>
    public void Load(EnginePreset preset, DrivetrainData data, bool keepCar = false)
    {
        // Le gain est mesuré hors du thread audio.
        var (outside, cabin) = EngineSynthCore.Calibrate(preset.Spec, LoopSet.Rate, data.IdleRpm, data.RedlineRpm, .6);
        CarSoundCore body = new(preset.Car, new GearboxRatios(data.Ratios, 3, data.FinalDrive), LoopSet.Rate);
        EngineSynthCore synth = new(preset.Spec, LoopSet.Rate, data.IdleRpm, data.RedlineRpm);
        Drivetrain car = new(data, LoopSet.Rate);
        _commands.Enqueue(() =>
        {
            _pipe = null;
            (_synth, _spec, _body, _place) = (synth, preset.Spec, body, preset.Car);
            (_gain, _cabinGain) = (outside * preset.Spec.Gain, cabin * preset.Spec.Gain);
            if (!keepCar || _car is null) _car = car;
        });
    }

    /// <summary>Charge une voiture de référence, entendue par le modèle à tubes jusqu'au prochain chargement.</summary>
    public void Load(PipeEngineSpec spec)
    {
        PipeRunner runner = new(spec);
        _commands.Enqueue(() => _pipe = runner);
    }

    /// <summary>Change un réglage de la voiture de référence entre deux tampons.</summary>
    public void ChangePipe(Action<PipeEngineSpec> change) => _commands.Enqueue(() =>
    {
        if (_pipe is null) return;
        change(_pipe.Spec);
        _pipe.Apply();
    });

    public bool Launching => _pipe?.Launching ?? false;
    public void ToggleLaunch() => _commands.Enqueue(() => _pipe?.ToggleLaunch());

    /// <summary>Change une donnée de la voiture entre deux tampons, et accorde le synthétiseur aux régimes.</summary>
    public void Change(Action<DrivetrainData> change) => _commands.Enqueue(() =>
    {
        if (_car is null) return;
        change(_car.Data);
        _synth?.SetRange(_car.Data.IdleRpm, _car.Data.RedlineRpm);
    });

    public void Reconfigure() => _commands.Enqueue(() => _synth?.Configure());
    public void ToggleEngine() => _commands.Enqueue(() => { if (_pipe is not null) { _pipe.ToggleEngine(); return; } if (_car is null) return; if (_car.Running) _car.Stop(); else _car.Start(); });
    public void Shift(int direction) => _commands.Enqueue(() => { if (_pipe is not null) _pipe.Shift(direction); else _car?.Shift(direction); });
    public void Pop() => _commands.Enqueue(() => { if (_pipe is not null) _pipe.Pop(); else Bang(.9); });

    public void StartRecording() => _commands.Enqueue(() => _record = new List<float>(LoopSet.Rate * 60));

    /// <summary>Arrête l'enregistrement et rend les échantillons stéréo entrelacés.</summary>
    public Task<float[]> StopRecording()
    {
        TaskCompletionSource<float[]> done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _commands.Enqueue(() => { done.SetResult(_record?.ToArray() ?? []); _record = null; });
        return done.Task;
    }

    /// <summary>Détonation commandée par le simulateur, comptée pour la chronologie.</summary>
    private void Bang(double strength)
    {
        if (_synth is null) return;
        _synth.Pop(strength);
        _pops++;
    }

    /// <summary>Ce que la voiture simulée donne à entendre hors moteur : patinage à l'arrière, et route commandée à la main.</summary>
    private CarSoundState Sounds(Drivetrain car)
    {
        CarSoundState c = new() { InputRpm = _box, Gear = car.Gear, ShaftTorqueNm = _torque, Knock = _knock };
        Road.Fill(ref c, car.Speed, Math.Abs(car.Slip), car.BrakePedal);
        return c;
    }

    /// <summary>
    /// Régime entendu, plafond de la charge et battement du niveau. Embrayage simulé : la mécanique porte déjà glissement, rebond et
    /// jeu. Sinon : même souplesse ajoutée que dans le jeu.
    /// </summary>
    private (double Rpm, double Keep, double Outside, double Cabin) Heard(Drivetrain car, double push)
    {
        int gear = car.Gear;
        if (Input.RealClutch != _wasReal) _driveline.Clear();
        _wasReal = Input.RealClutch;
        if (_wasReal)
        {
            (_box, _torque, _knock) = (car.BoxRpm, car.ShaftTorque, car.Knock);
            _steady += (_torque - _steady) * 7 / LoopSet.Rate;
            _shake += (Math.Clamp((_torque - _steady) / 600, -1.5, 1.5) - _shake) * 200 / LoopSet.Rate;
            double swell = _place.ShiftJolt * _shake;
            return (car.Rpm, 1, 1 + DrivelineFeel.SwellOutside * swell, 1 + DrivelineFeel.SwellCabin * swell);
        }
        _driveline.Step(_place, car.Rpm, car.InputRps * 60, gear, gear > 0 ? car.Data.Ratios[gear - 1] : 0, car.ShiftCut, car.ShaftTorque, push);
        (_box, _torque, _knock) = (gear > 0 ? _driveline.BoxRpm : car.Rpm, _driveline.TorqueNm, _driveline.Knock);
        return (_driveline.Rpm, _driveline.LoadKeep, _driveline.Swell(_place, DrivelineFeel.SwellOutside), _driveline.Swell(_place, DrivelineFeel.SwellCabin));
    }

    /// <summary>Remplit un tampon stéréo entrelacé.</summary>
    public void Render(float[] buffer)
    {
        while (_commands.TryDequeue(out Action? command)) command();
        if (_pipe is not null)
        {
            _pipe.Render(buffer, Input, PipeVolume);
            SimulatorState now = _pipe.State(0);
            var (at, heading) = _pipe.Place;
            Road.Mix(buffer, in now, _pipe.Spec, _pipe.SpinMps, at, heading);
            float top = 0;
            foreach (float x in buffer) top = Math.Max(top, Math.Abs(x));
            Publish(buffer, now with { Peak = top });
            return;
        }
        if (_synth is null || _car is null || _body is null) { Array.Clear(buffer); return; }
        double peak = 0, shown = 0;
        Road.BeginBlock(_car.Speed, Listening.View == View.Cockpit);
        _popChance = _spec.Pops * _spec.PopRate;
        for (int i = 0; i < buffer.Length; i += 2)
        {
            _car.Step(Input, _place, _synth.Push);
            EngineVoices voices = default;
            // Le compte-tours montre le régime entendu.
            var (rpm, keep, outside, cabin) = Heard(_car, _synth.Push);
            shown = rpm;
            if (rpm > 60)
            {
                // Moteur coupé : il tourne encore sur son élan, sans combustion.
                bool cut = _car.Cut || !_car.Running;
                (_synth.TractionKeep, _synth.Warmth) = (_car.TractionKeep, Warmth);
                _synth.Step(rpm, Math.Min(_car.Load, keep), cut, out double inside);
                double fade = Math.Min(1, rpm / 300), g = _gain * fade * outside, c = _cabinGain * fade * cabin;
                voices = new(_synth.Exhaust * g, _synth.Side * g, _synth.Bay * g * .5, inside * c, _synth.CabinSide * c);
            }
            // Détonations du limiteur et de la montée de rapport.
            if (_car.Cut && !_wasCut && _car.Running && _noise.Unit() < .9 * _popChance) Bang(.4 + .5 * _noise.Unit());
            if (_car.Banged && _noise.Unit() < 1.6 * _popChance) Bang(.7 + .3 * _noise.Unit());
            _wasCut = _car.Cut;
            if (_car.Shifted != 0) _body.Shift(Math.Min(1, .4 + Math.Abs(_car.ShaftTorque) / 700), _car.Shifted < 0);
            CarSoundState sounds = Sounds(_car);
            _body.Step(in sounds);
            Listening.Process(in voices, _body, _place, _car.Speed, _car.Cranking, out buffer[i], out buffer[i + 1]);
            var (addedLeft, addedRight) = Road.Extras();
            Road.Join(ref buffer[i], ref buffer[i + 1], addedLeft, addedRight);
            peak = Math.Max(peak, Math.Abs(buffer[i]));
        }
        Publish(buffer, new(shown, _car.Speed, _car.Gear, _car.Throttle, _car.BrakePedal, _car.ClutchPedal, _car.Load,
            _car.Cut, _car.Running, Listening.Distance, peak,
            _synth.Boost01 * _spec.BoostBar, _synth.Valve01, _car.TractionActive, _pops, _torque / 600, _car.ClutchSlipRpm, _car.ClutchStuck));
    }

    /// <summary>Donne le tampon joué aux instruments et à l'enregistrement, et l'état à l'interface.</summary>
    private void Publish(float[] buffer, in SimulatorState state)
    {
        Tap.Write(buffer);
        if (_record is not null && _record.Count < LoopSet.Rate * 2 * 600) _record.AddRange(buffer);
        lock (_gate) _state = state;
    }
}
