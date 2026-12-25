namespace RacingGame.Audio;

/// <summary>
/// Voix des sons de la voiture hors moteur (<see cref="CarSoundCore"/>) : boîte, pneus, vent, caisse. Elle remplace les événements
/// de la banque. <see cref="SetVehicle"/> et <see cref="Shift"/> viennent du thread principal, <see cref="NextSample"/> du seul
/// thread de rendu ; sans verrou ni allocation.
/// </summary>
public sealed class CarSynth
{
    private const int Wheels = 4, PerWheel = 13;
    private readonly AudioProfile _profile;
    private readonly CarSoundCore _core;
    private readonly SpatialSource _place;
    private readonly double _viewAlpha;
    private readonly Crossfeed _crossfeed;

    // Producteur (thread principal).
    private readonly int[] _wheelBits = new int[Wheels * PerWheel];
    private int _inputBits, _torqueBits, _speedBits, _airBits, _yawBits, _shakeBits, _gear, _viewBits, _shift, _reset;
    private int _volumeBits = BitConverter.SingleToInt32Bits(1f);
    private float _torque01;

    // Thread de rendu.
    private double _view, _volume = 1;

    public CarSynth(AudioProfile profile, int outputRateHz)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _profile = profile;
        // La vibration de caisse joue déjà les chocs de roue dans l'habitacle : ceux de la coque ne font que les colorer.
        _core = new CarSoundCore(profile.CarSynth, profile.Gearbox, outputRateHz) { StructureShare = profile.CabinVibration is null ? 1 : .35 };
        _place = new SpatialSource(outputRateHz, 1);
        _crossfeed = new Crossfeed(outputRateHz);
        _place.Set(0, new SoundPath(6, 1, 0, 1));
        _viewAlpha = 1 - Math.Exp(-1 / (.04 * outputRateHz));
    }

    /// <summary>Transmission du moteur synthétisé, qui avance avant cette voix sur le même thread de rendu ; nulle, la boîte suit l'état publié.</summary>
    public IDrivelineSound? Driveline { get; init; }
    /// <summary>Faux si le moteur joue déjà le chant des pignons : il ne reste ici que les chocs de la boîte.</summary>
    public bool Gears { init => _core.GearShare = value ? 1 : 0; }

    /// <summary>Vrai si les pneus sont calculés par <see cref="ContactVoice"/> : il ne reste ici que leurs freins.</summary>
    public bool ContactsElsewhere { get; init; }
    /// <summary>Écoute au casque.</summary>
    public bool Headphones { get => _place.Headphones; set => _place.Headphones = value; }

    public void SetVehicle(in AudioVehicleState v)
    {
        bool live = v.TelemetryAvailable;
        Write(ref _inputBits, live ? Math.Clamp(Finite(v.GearboxInputRpm), 0f, 25000f) : 0f);
        Write(ref _torqueBits, live ? Math.Clamp(Finite(v.GearboxTorqueNm), -3000f, 3000f) : 0f);
        Write(ref _speedBits, live ? Math.Clamp(Finite(v.VelocityMps.Length()), 0f, 150f) : 0f);
        // Sans aéro publiée, le vent suit la vitesse de la voiture.
        Write(ref _airBits, live ? Math.Clamp(v.AirSpeedMps > 0f ? Finite(v.AirSpeedMps) : Finite(v.VelocityMps.Length()), 0f, 150f) : 0f);
        Write(ref _yawBits, live ? Math.Clamp(Finite(v.AeroYawRad), -.5f, .5f) : 0f);
        Write(ref _shakeBits, live ? Math.Clamp(Finite(v.SuspensionSpeedMps), 0f, 5f) : 0f);
        Volatile.Write(ref _gear, live ? v.Gear : 0);
        _torque01 = Math.Clamp(MathF.Abs(Finite(v.GearboxTorqueNm)) / 400f, 0f, 1f);
        Wheel(0, v.FrontLeft, live);
        Wheel(1, v.FrontRight, live);
        Wheel(2, v.RearLeft, live);
        Wheel(3, v.RearRight, live);
    }

    private void Wheel(int i, in AudioWheelState w, bool live)
    {
        bool touches = live && w.Available && w.HasContact, rolls = touches && !ContactsElsewhere;
        int at = i * PerWheel;
        Write(ref _wheelBits[at], rolls ? StudioAudioMapper.RawSkid(_profile, w) : 0f);
        Write(ref _wheelBits[at + 1], touches ? Math.Clamp(Finite(w.SlideSpeedMps), 0f, 60f) : 0f);
        Write(ref _wheelBits[at + 2], rolls ? Math.Clamp(w.NormalLoadNewtons / Math.Max(1f, _profile.TireReferenceLoadNewtons), 0f, 1.5f) : 0f);
        Write(ref _wheelBits[at + 3], rolls ? w.Paved01 : 0f);
        Write(ref _wheelBits[at + 4], rolls ? w.Wet01 : 0f);
        Write(ref _wheelBits[at + 5], rolls ? Unit(w.SurfaceWeights4To6.Z) : 0f);
        Write(ref _wheelBits[at + 6], w.KerbPitchMeters > 0f ? Finite(w.KerbPitchMeters) : .3f);
        Write(ref _wheelBits[at + 7], Math.Clamp(Finite(w.KerbHeightMeters), 0f, .05f));
        Write(ref _wheelBits[at + 8], rolls ? Unit(w.SurfaceWeights0To3.Z) : 0f);
        Write(ref _wheelBits[at + 9], rolls ? Unit(w.SurfaceWeights0To3.W) : 0f);
        Write(ref _wheelBits[at + 10], rolls ? Unit(w.SurfaceWeights4To6.X + w.SurfaceWeights4To6.Y) : 0f);
        Write(ref _wheelBits[at + 11], live && w.Available ? Unit(w.Brake01) : 0f);
        Write(ref _wheelBits[at + 12], rolls ? Math.Clamp(1000f * Finite(w.FlatSpotDepthMeters), 0f, 20f) : 0f);
    }

    /// <summary>Passage de rapport : plus sec quand la boîte transmettait du couple.</summary>
    public void Shift(bool down) => Volatile.Write(ref _shift, (int)(400 + 600 * _torque01) * (down ? -1 : 1));

    /// <summary>Vue intérieure, de 0 à 1.</summary>
    public void SetInteriorView(float view01) => Write(ref _viewBits, Math.Clamp(Finite(view01), 0f, 1f));

    /// <summary>Gain linéaire de l'utilisateur, de 0 à 4.</summary>
    public void SetVolume(float gain) => Write(ref _volumeBits, Math.Clamp(Finite(gain), 0f, 4f));

    public void SetPath(in SoundPath path) => _place.Set(0, in path);

    public void Reset()
    {
        SetVehicle(default);
        Volatile.Write(ref _shift, 0);
        Volatile.Write(ref _reset, 1);
    }

    public void NextSample(out float left, out float right)
    {
        if (Interlocked.Exchange(ref _reset, 0) == 1)
        {
            _core.Clear();
            _place.Clear();
        }
        int shift = Interlocked.Exchange(ref _shift, 0);
        if (shift != 0) _core.Shift(Math.Abs(shift) * .001, shift < 0);
        CarSoundState c = new()
        {
            InputRpm = Driveline?.BoxRpm ?? Read(ref _inputBits), Knock = Driveline?.Knock ?? 0, ShaftTorqueNm = Driveline?.TorqueNm ?? Read(ref _torqueBits), SpeedMps = Read(ref _speedBits), AirMps = Read(ref _airBits),
            AirYawRad = Read(ref _yawBits), ShakeMps = Read(ref _shakeBits), Gear = Volatile.Read(ref _gear),
            FrontLeft = Tire(0), FrontRight = Tire(1), RearLeft = Tire(2), RearRight = Tire(3)
        };
        _core.Step(in c);
        _view += (Read(ref _viewBits) - _view) * _viewAlpha;
        _volume += (Read(ref _volumeBits) - _volume) * _viewAlpha;
        _place.Next(_core.Outside, 0, 1 - _view, 0, out double l, out double r);
        double inLeft = _core.CabinLeft * _view, inRight = _core.CabinRight * _view;
        if (Headphones) _crossfeed.Process(ref inLeft, ref inRight);
        left = (float)Math.Tanh((l + inLeft) * _volume);
        right = (float)Math.Tanh((r + inRight) * _volume);
    }

    private TireSoundState Tire(int i)
    {
        int at = i * PerWheel;
        return new(Read(ref _wheelBits[at]), Read(ref _wheelBits[at + 1]), Read(ref _wheelBits[at + 2]), Read(ref _wheelBits[at + 3]), Read(ref _wheelBits[at + 4]))
        {
            Kerb01 = Read(ref _wheelBits[at + 5]), KerbPitchMeters = Read(ref _wheelBits[at + 6]), KerbHeightMeters = Read(ref _wheelBits[at + 7]),
            Grass01 = Read(ref _wheelBits[at + 8]), Gravel01 = Read(ref _wheelBits[at + 9]), Sand01 = Read(ref _wheelBits[at + 10]),
            Brake01 = Read(ref _wheelBits[at + 11]), FlatSpotMm = Read(ref _wheelBits[at + 12])
        };
    }

    private static void Write(ref int slot, float value) => Volatile.Write(ref slot, BitConverter.SingleToInt32Bits(value));
    private static float Read(ref int slot) => BitConverter.Int32BitsToSingle(Volatile.Read(ref slot));
    private static float Unit(float x) => Math.Clamp(Finite(x), 0f, 1f);
    private static float Finite(float x) => float.IsFinite(x) ? x : 0f;
}
