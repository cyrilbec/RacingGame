namespace RacingGame.Audio;

/// <summary>
/// Voix du moteur synthétisé dans le jeu (<see cref="EngineSynthCore"/>) : suit l'état publié et place le son, l'échappement et
/// le compartiment moteur chacun à sa place. Les écritures viennent du thread principal (<c>Volatile</c>),
/// <see cref="NextSample"/> du seul thread de rendu ; sans verrou ni allocation.
/// </summary>
public sealed class EngineSynth
{
    private const double BayShare = .5, CabinEcho = .3;

    private readonly EngineSynthCore _core;
    private readonly SpatialSource _exhaust, _bay;
    private readonly DrivelineFeel _driveline;
    private readonly CarSynthSpec _car;
    private readonly GearboxRatios _gearbox;
    private readonly int _rate;
    private readonly double _outsideGain, _cabinGain;
    private readonly double _rpmAlpha, _loadAlpha, _runAlpha, _viewAlpha;
    private readonly int[] _pendingPops = new int[1];

    // Producteur (thread principal).
    private int _rpmBits, _loadBits, _running, _limiter, _shiftCut, _interiorBits, _popStrengthBits, _boostBits, _keepBits, _warmBits, _inputBits, _torqueBits, _gear, _reset;

    // Thread de rendu.
    private double _rpm, _load, _level, _view, _cutPhase;

    public EngineSynth(EngineSynthSpec spec, int outputRateHz, float idleRpm, float redlineRpm, CarSynthSpec? car = null, GearboxRatios? gearbox = null)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _rate = outputRateHz;
        (_car, _gearbox) = (car ?? new CarSynthSpec(), gearbox ?? GearboxRatios.Default);
        _driveline = new DrivelineFeel(outputRateHz);
        _core = new EngineSynthCore(spec, outputRateHz, idleRpm, redlineRpm);
        var (outside, cabin) = EngineSynthCore.Calibrate(spec, outputRateHz, idleRpm, redlineRpm);
        (_outsideGain, _cabinGain) = (outside * spec.Gain, cabin * spec.Gain);
        _exhaust = new SpatialSource(outputRateHz);
        _bay = new SpatialSource(outputRateHz, 1);
        _exhaust.Set(0, new SoundPath(6, 1, 0, 1));
        _bay.Set(0, new SoundPath(6, 1, 0, 1));
        _rpmAlpha = Alpha(.022);
        _loadAlpha = Alpha(.008);
        _runAlpha = Alpha(.08);
        _viewAlpha = Alpha(.04);
        Write(ref _keepBits, 1);
        Write(ref _warmBits, 1);
    }

    /// <summary>Transmission élastique de ce moteur : la boîte l'écoute, sur le même thread de rendu.</summary>
    public DrivelineFeel Driveline => _driveline;

    private double Alpha(double seconds) => 1 - Math.Exp(-1 / (seconds * _rate));

    /// <summary>Thread principal, à chaque image.</summary>
    public void SetVehicle(in ConditionedAudioState state, in AudioVehicleState v)
    {
        bool running = v.TelemetryAvailable && (v.EngineRunningAvailable ? v.EngineRunning : v.Rpm > 1f);
        Write(ref _rpmBits, Finite(v.Rpm));
        Write(ref _inputBits, Finite(v.GearboxInputRpm));
        Write(ref _torqueBits, Math.Clamp(Finite(v.GearboxTorqueNm), -3000f, 3000f));
        Volatile.Write(ref _gear, v.Gear);
        Write(ref _boostBits, Math.Clamp(Finite(v.BoostBar), 0f, 5f));
        Write(ref _loadBits, Math.Clamp(Finite(state.EngineLoad01), 0f, 1f));
        Write(ref _keepBits, Math.Clamp(Finite(v.TractionTorqueFraction), 0f, 1f));
        // Sans modèle thermique (0 °C publié), le moteur est en température.
        Write(ref _warmBits, v.WaterTempC > 1f ? Math.Clamp((v.WaterTempC - 25f) / 55f, 0f, 1f) : 1f);
        Volatile.Write(ref _limiter, state.LimiterActive ? 1 : 0);
        Volatile.Write(ref _shiftCut, v.ShiftCut ? 1 : 0);
        Volatile.Write(ref _running, running ? 1 : 0);
    }

    /// <summary>Vue intérieure, de 0 à 1.</summary>
    public void SetInteriorView(float view01) => Write(ref _interiorBits, Math.Clamp(Finite(view01), 0f, 1f));

    /// <summary>Trajets du son : <see cref="SpatialModel.Paths"/> pour l'échappement (direct, murs, toit), un pour le compartiment moteur.</summary>
    public void SetPaths(ReadOnlySpan<SoundPath> exhaust, in SoundPath bay)
    {
        for (int i = 0; i < SpatialModel.Paths && i < exhaust.Length; i++) _exhaust.Set(i, in exhaust[i]);
        _bay.Set(0, in bay);
    }

    /// <summary>Retour de flamme publié par la simulation.</summary>
    public void Pop(float strength)
    {
        Write(ref _popStrengthBits, Math.Clamp(Finite(strength), 0f, 1f));
        Interlocked.Increment(ref _pendingPops[0]);
    }

    public void Reset()
    {
        Volatile.Write(ref _running, 0);
        Interlocked.Exchange(ref _pendingPops[0], 0);
        Volatile.Write(ref _reset, 1);
    }

    /// <summary>Thread de rendu : un échantillon stéréo.</summary>
    public void NextSample(out float left, out float right)
    {
        if (Interlocked.Exchange(ref _reset, 0) == 1)
        {
            _core.Reset();
            _driveline.Clear();
            _exhaust.Clear();
            _bay.Clear();
            _level = 0;
        }
        bool running = Volatile.Read(ref _running) == 1;
        _level += ((running ? 1 : 0) - _level) * _runAlpha;
        left = right = 0f;
        if (!running && _level < 1e-4) return;

        double targetRpm = Read(ref _rpmBits);
        if (_level < .01) _rpm = targetRpm;
        _rpm += (targetRpm - _rpm) * _rpmAlpha;
        _load += (Read(ref _loadBits) - _load) * _loadAlpha;
        _view += (Read(ref _interiorBits) - _view) * _viewAlpha;
        for (int pops = Interlocked.Exchange(ref _pendingPops[0], 0); pops > 0; pops--) _core.Pop(Read(ref _popStrengthBits));
        _core.TractionKeep = Read(ref _keepBits);
        _core.Warmth = Read(ref _warmBits);

        // Limiteur : coupure hachée de l'allumage, que la charge publiée ne montre pas toujours ; rapport : coupure brève.
        _cutPhase = (_cutPhase + 14.0 / _rate) % 1.0;
        int gear = Volatile.Read(ref _gear);
        _driveline.Step(_car, _rpm, Read(ref _inputBits), gear, _gearbox.Of(gear), Volatile.Read(ref _shiftCut) == 1, Read(ref _torqueBits), _core.Push);
        bool cut = Volatile.Read(ref _limiter) == 1 && _cutPhase < .45 || _driveline.Cut;
        _core.Step(_driveline.Rpm, Math.Min(_load, _driveline.LoadKeep), cut, out double inside, Read(ref _boostBits));

        _exhaust.Next(_core.Exhaust, _core.Side, 1 - _view, 1 - (1 - CabinEcho) * _view, out double exhaustLeft, out double exhaustRight);
        _bay.Next(_core.Bay * BayShare, 0, 1 - _view, 0, out double bayLeft, out double bayRight);
        double outside = _outsideGain * _level * _driveline.Swell(_car, DrivelineFeel.SwellOutside);
        double cabin = _cabinGain * _level * _view * _driveline.Swell(_car, DrivelineFeel.SwellCabin), side = _core.CabinSide;
        left = (float)Limit((exhaustLeft + bayLeft) * outside + (inside + side) * cabin);
        right = (float)Limit((exhaustRight + bayRight) * outside + (inside - side) * cabin);
    }

    // Le calage vise 0,5 à pleine charge : seuls les à-coups (rupteur, pétarades) sont arrondis, sous 1.
    private static double Limit(double x) =>
        Math.Abs(x) <= .7 ? x : Math.CopySign(.7 + .3 * Math.Tanh((Math.Abs(x) - .7) / .3), x);

    private static void Write(ref int slot, float value) => Volatile.Write(ref slot, BitConverter.SingleToInt32Bits(value));
    private static float Read(ref int slot) => BitConverter.Int32BitsToSingle(Volatile.Read(ref slot));
    private static float Finite(float x) => float.IsFinite(x) ? x : 0f;
}
