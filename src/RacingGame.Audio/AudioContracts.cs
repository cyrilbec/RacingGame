using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Configuration;
using RacingGame.Session;

namespace RacingGame.Audio;

public enum AudioEventKind : byte { GearShift, Backfire, Impact, WheelImpact }
public readonly record struct AudioDiscreteEvent(long Attempt, long Tick, AudioEventKind Kind, float Strength)
{
    public ImpactDetail Detail { get; init; }
    /// <summary>Surface hit, chosen by <see cref="AudioRuntime"/> (lookup at the contact point, Ground for the Ground cause).</summary>
    public ImpactMaterial Material { get; init; }
    /// <summary>For a gear shift: it goes to a lower gear.</summary>
    public bool Downshift { get; init; }
    /// <summary>Linear gain of the user's impact volume.</summary>
    public float Gain { get; init; } = 1f;
}
/// <summary>Material of the surface under a world point (ISO 8855), for the impact sounds.</summary>
public interface IImpactMaterialLookup
{
    ImpactMaterial MaterialAt(Vector3 worldPositionMeters);
}
public readonly record struct AudioListener(Vector3 PositionMeters, Vector3 Forward, Vector3 Up, Vector3 VelocityMps);
/// <param name="Saturation">Brush saturation of the tyre (<c>WheelTelemetry.TireSaturation</c>): 1 = the whole contact patch slides.</param>
/// <param name="SlideSpeedMps">Speed of the tread over the road (m/s).</param>
public readonly record struct AudioWheelState(bool Available, bool HasContact, Vector3 PositionMeters,
    float Saturation, float SlideSpeedMps, float NormalLoadNewtons, SurfaceType Surface,
    // Poids : sec, mouillé, herbe, gravier ; sable, terre, vibreur.
    Vector4 SurfaceWeights0To3 = default, Vector3 SurfaceWeights4To6 = default,
    // Eau sous la bande de roulement (m) et gerbe projetée (kg/s) ; nuls sans eau sur la piste.
    float WaterDepthMeters = 0f, float WaterSprayKgPerS = 0f,
    // Débattement de la suspension (m/s, signe conservé) et force de suspension (N) de la roue : sources du canal tactile.
    float SuspensionSpeedMps = 0f, float SuspensionForceNewtons = 0f)
{
    /// <summary>Braking pressure of the wheel after the ABS, in [0, 1].</summary>
    public float Brake01 { get; init; }
    public float FlatSpotDepthMeters { get; init; }
    /// <summary>Teeth of the kerb under the wheel (m); zero away from a kerb.</summary>
    public float KerbPitchMeters { get; init; }
    public float KerbHeightMeters { get; init; }
    /// <summary>Part of the contact patch that is wet, in [0, 1]: the wet surface weight or the water depth over <see cref="FullyWetDepthMeters"/>, the larger.</summary>
    public float Wet01 => Math.Max(Clamp01(SurfaceWeights0To3.Y), Clamp01(WaterDepthMeters / FullyWetDepthMeters));
    public const float FullyWetDepthMeters = .001f;
    /// <summary>Share of the contact patch on a paved surface (dry or wet tarmac, kerb), in [0, 1]; without patch weights, that of <see cref="Surface"/>.</summary>
    public float Paved01
    {
        get
        {
            float paved = SurfaceWeights0To3.X + SurfaceWeights0To3.Y + SurfaceWeights4To6.Z;
            float total = paved + SurfaceWeights0To3.Z + SurfaceWeights0To3.W + SurfaceWeights4To6.X + SurfaceWeights4To6.Y;
            return total > 0f ? Clamp01(paved / total) : Surface is SurfaceType.TarmacDry or SurfaceType.TarmacWet or SurfaceType.Curb ? 1f : 0f;
        }
    }
    private static float Clamp01(float v) => float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : 0f;
}
public readonly record struct AudioVehicleState(long Attempt, long Tick, bool TelemetryAvailable,
    bool EngineRunningAvailable, bool EngineRunning, float Rpm, float RedlineRpm, float EngineLoad01, float BoostBar,
    bool LimiterActive, Vector3 EnginePositionMeters, Vector3 VelocityMps,
    AudioWheelState FrontLeft, AudioWheelState FrontRight, AudioWheelState RearLeft, AudioWheelState RearRight,
    float EngineBrake01 = 0f, bool ChassisSoilContact = false, ChassisScrapeState Scrape = default,
    // Axes de la caisse (ISO 8855), pour les cônes des événements 3D ; nuls : axes du monde.
    Vector3 Forward = default, Vector3 Up = default,
    float PedalThrottle01 = 0f, float TractionTorqueFraction = 1f, float SuspensionSpeedMps = 0f,
    // Aéro publiée : vitesse de l'air relative à la caisse (m/s), déficit de sillage estimé de 0 à 1, dérive (rad) et décrochage de 0 à 1.
    float AirSpeedMps = 0f, float WakeDeficit01 = 0f, float AeroYawRad = 0f, float AeroStall01 = 0f,
    // Boîte : rapport engagé (-1 marche arrière), régime et couple de l'arbre d'entrée.
    int Gear = 0, float GearboxInputRpm = 0f, float GearboxTorqueNm = 0f);
/// <summary>Smoothed engine load and limiter flag: the only conditioned values the Studio mapping reads.</summary>
public readonly record struct ConditionedAudioState(float EngineLoad01, bool LimiterActive);

/// <summary>Studio parameter names and bounds; defaults are those of the Porsche 992 GT3 R bank (<c>tools/fmod_bank_inspect</c>).</summary>
public sealed record StudioParameterSet
{
    public string Rpm { get; init; } = "rpms";
    public string Throttle { get; init; } = "throttle";
    public string State { get; init; } = "state";
    public string WindSpeed { get; init; } = "speed";
    public string DrivetrainSpeed { get; init; } = "drivetrain_speed";
    public string AirPressure { get; init; } = "air_pressure";
    public string Decay { get; init; } = "decay";
    /// <summary>Rain intensity (0 to 1) and tyre spray (0 to 1) parameters, for the events of a future Studio bank; the synthesized rain layer does not read them.</summary>
    public string RainIntensity { get; init; } = "rain_intensity";
    public string TireSpray { get; init; } = "tire_spray";
    public float EngineExtMaxRpm { get; init; } = 20000f;
    public float EngineIntMaxRpm { get; init; } = 15000f;
    public float TransmissionMaxKmh { get; init; } = 350f;
    public float WindMaxKmh { get; init; } = 500f;
    /// <summary>Factor applied to the simulated rpm before the engine bounds (1 = rpm sent as is).</summary>
    public float EngineRpmScale { get; init; } = 1f;
    public string Boost { get; init; } = "boost";
    public string BlowOff { get; init; } = "bov";
    public string BlowOffDecay { get; init; } = "bov_decay";
    public string Inflation { get; init; } = "inflation";
    public string SuspensionSpeed { get; init; } = "susp_travel_speed";
    /// <summary>Boost above atmosphere (bar) sent as 1 to the turbo event.</summary>
    public float TurboFullBoostBar { get; init; } = 1f;
    /// <summary>Damper speed (m/s) sent as 1 to the bodywork event.</summary>
    public float SuspensionFullSpeedMps { get; init; } = .5f;
    /// <summary>Value of the gear events' <see cref="State"/> parameter for an upshift and for a downshift.</summary>
    public float GearUpState { get; init; } = 1f;
    public float GearDownState { get; init; }

    public static StudioParameterSet FromVehicle(VehicleStudioParametersConfiguration? v)
    {
        StudioParameterSet d = new();
        if (v is null) return d;
        return d with
        {
            Rpm = v.Rpm ?? d.Rpm, Throttle = v.Throttle ?? d.Throttle, State = v.State ?? d.State,
            WindSpeed = v.WindSpeed ?? d.WindSpeed, DrivetrainSpeed = v.DrivetrainSpeed ?? d.DrivetrainSpeed,
            AirPressure = v.AirPressure ?? d.AirPressure, Decay = v.Decay ?? d.Decay,
            RainIntensity = v.RainIntensity ?? d.RainIntensity, TireSpray = v.TireSpray ?? d.TireSpray,
            EngineExtMaxRpm = v.EngineExtMaxRpm ?? d.EngineExtMaxRpm, EngineIntMaxRpm = v.EngineIntMaxRpm ?? d.EngineIntMaxRpm,
            TransmissionMaxKmh = v.TransmissionMaxKmh ?? d.TransmissionMaxKmh, WindMaxKmh = v.WindMaxKmh ?? d.WindMaxKmh,
            EngineRpmScale = v.EngineRpmScale ?? d.EngineRpmScale,
            TurboFullBoostBar = v.TurboFullBoostBar ?? d.TurboFullBoostBar,
            SuspensionFullSpeedMps = v.SuspensionFullSpeedMps ?? d.SuspensionFullSpeedMps,
            GearUpState = v.GearUpState ?? d.GearUpState, GearDownState = v.GearDownState ?? d.GearDownState
        };
    }
}

/// <summary>Vehicle profile defaults apply first; present manifest values replace their matching fields.</summary>
public sealed record AudioProfile
{
    public string? BankPath { get; init; }
    /// <summary>Moteur à tubes conduit par la physique (<c>audio.pipeEngine</c>) ; non nul, toute la voiture est synthétisée et aucune banque ne sert.</summary>
    public PipeEngineSpec? PipeEngine { get; init; }
    /// <summary>Vrai si la voiture est synthétisée, sans banque.</summary>
    public bool Synthesized => PipeEngine is not null;
    /// <summary>Vrai si pneus et carrosserie sont calculés depuis la physique : voiture synthétisée, dont l'hôte a décrit les contacts.</summary>
    public bool ComputedContacts => Synthesized && Contacts is not null;
    /// <summary>Couple maximal du moteur, posé par l'hôte depuis le bloc physique ; 0 : inconnu.</summary>
    public float PeakTorqueNm { get; init; }
    /// <summary>Sons de la voiture hors moteur (<c>audio.carSynth</c>), joués avec <see cref="PipeEngine"/> à la place de la banque.</summary>
    public CarSynthSpec CarSynth { get; init; } = new();
    /// <summary>Ce que la physique dit de la voiture aux sons de contact, posé par l'hôte ; nul : anciens sons de pneus et de chocs.</summary>
    public ContactAcoustics? Contacts { get; init; }
    /// <summary>Casque ou haut-parleurs, choisi par l'utilisateur.</summary>
    public SoundOutput Output { get; init; }
    /// <summary>Rapports de la boîte, posés par l'hôte depuis le bloc physique.</summary>
    public GearboxRatios Gearbox { get; init; } = GearboxRatios.Default;
    /// <summary>Studio event per role (<see cref="StudioRole"/> names, e.g. "engineExt"): "{guid}" (works without a strings bank) or "event:/path". Null = none.</summary>
    public IReadOnlyDictionary<string, string>? StudioEvents { get; init; }
    /// <summary>Studio parameter names and bounds (<c>audio.studioParameters</c>); defaults reproduce the Porsche bank.</summary>
    public StudioParameterSet StudioParameters { get; init; } = new();
    /// <summary>Exhaust pops played by the audio layer on lift-off and upshift (<c>audio.backfire</c>); null = only the simulation's anti-lag.</summary>
    public VehicleBackfireConfiguration? Backfire { get; init; }
    /// <summary>Master and strings banks loaded before <see cref="BankPath"/> (strings bank first), relative to the vehicle package. Default none.</summary>
    public IReadOnlyList<string>? StudioMasterBanks { get; init; }
    /// <summary>Linear boost of the interior wheel-vibration layer while a Studio bank is active, so curbs stay audible over the louder Studio engine (default 1 = none, range [1, 8]).</summary>
    public float StudioCabinVibrationGain { get; init; } = 1f;
    /// <summary>Wheel vibration of the vibrators (<c>audio.cabinVibration</c>); null = layer disabled.</summary>
    public CabinVibrationSpec? CabinVibration { get; init; }
    /// <summary>Sound of the wipers (<c>audio.wipers</c>); null = silent wipers.</summary>
    public WiperAudioSpec? Wipers { get; init; }
    /// <summary>Rain, roof and tyre-spray layer (<see cref="RainAudioSynth"/>); silent without rain.</summary>
    public RainAudioSpec Rain { get; init; } = new();
    /// <summary>Share of the tyre squeal removed on a fully wet contact patch, in [0, 1]; 0 on a dry patch whatever the value.</summary>
    public float WetSquealAttenuation { get; init; } = .6f;
    /// <summary>Squeal character of the fitted compound (<c>squeal</c> of the compound entry); the defaults are a racing slick.</summary>
    public TireSquealSpecs TireSqueal { get; init; } = TireSquealSpecs.Default;
    /// <summary>Wheel load of the full squeal (N): the static load of one wheel. A lighter wheel squeals in proportion.</summary>
    public float TireReferenceLoadNewtons { get; init; } = 3000f;
    public string EngineEvent { get; init; } = "event:/Vehicles/Generic/Engine";
    public string TurboEvent { get; init; } = "event:/Vehicles/Generic/Turbo";
    public string TireEvent { get; init; } = "event:/Vehicles/Generic/Tire";
    public string ShiftEvent { get; init; } = "event:/Vehicles/Generic/Shift";
    public string BackfireEvent { get; init; } = "event:/Vehicles/Generic/Backfire";
    /// <summary>Sons de conduite synthétisés (vibreur, turbo, frein moteur, buffeting) ; hors manifeste, estimations à régler à l'oreille.</summary>
    public DrivingSoundSpec DrivingSounds { get; init; } = new();
    /// <summary>La voiture est suralimentée (posé par l'hôte depuis les caractéristiques du moteur, jamais par le manifeste) : le turbo synthétisé ne joue que dans ce cas.</summary>
    public bool HasTurbo { get; init; }
    /// <summary>Explosions par tour du moteur pour la fréquence du canal tactile ; 2 : quatre cylindres. Estimation neutre.</summary>
    public float HapticEnginePulsesPerRevolution { get; init; } = 2f;
    public float IdleRpm { get; init; } = 850f;
    public float RedlineRpm { get; init; } = 7000f;
    public float MinTireLoadNewtons { get; init; } = 150f;
    public float MinDistanceMeters { get; init; } = 2f;
    public float MaxDistanceMeters { get; init; } = 80f;
    public float SmoothingSeconds { get; init; } = 0.02f;

    public static AudioProfile FromVehicle(VehicleAudioConfiguration? value)
    {
        AudioProfile defaults = new();
        if (value is null) return defaults;
        return defaults with
        {
            BankPath = value.Bank,
            StudioEvents = value.StudioEvents,
            StudioMasterBanks = value.StudioMasterBanks,
            StudioParameters = StudioParameterSet.FromVehicle(value.StudioParameters),
            StudioCabinVibrationGain = value.StudioCabinVibrationGain ?? defaults.StudioCabinVibrationGain,
            CabinVibration = value.CabinVibration is { } section ? CabinVibrationSpec.Parse(section) : null,
            Wipers = value.Wipers is { } wipers ? WiperAudioSpec.Parse(wipers) : null,
            PipeEngine = value.PipeEngine is { } pipes ? PipeEngineSpec.Parse(pipes.GetRawText()) : null,
            CarSynth = value.CarSynth is { } car ? CarSynthSpec.Parse(car) : defaults.CarSynth,
            EngineEvent = value.EngineEvent ?? defaults.EngineEvent,
            TurboEvent = value.TurboEvent ?? defaults.TurboEvent,
            TireEvent = value.TireEvent ?? defaults.TireEvent,
            ShiftEvent = value.ShiftEvent ?? defaults.ShiftEvent,
            BackfireEvent = value.BackfireEvent ?? defaults.BackfireEvent,
            Backfire = value.Backfire,
            MinTireLoadNewtons = value.MinTireLoadNewtons ?? defaults.MinTireLoadNewtons,
            SmoothingSeconds = value.SmoothingSeconds ?? defaults.SmoothingSeconds,
            MinDistanceMeters = value.MinDistanceMeters ?? defaults.MinDistanceMeters,
            MaxDistanceMeters = value.MaxDistanceMeters ?? defaults.MaxDistanceMeters
        };
    }

    /// <summary>The profile with the squeal character of the fitted compound and the static wheel load of a car of <paramref name="vehicleMassKg"/>.</summary>
    public AudioProfile WithTires(TireSquealSpecs squeal, float vehicleMassKg) => this with
    {
        TireSqueal = squeal,
        TireReferenceLoadNewtons = float.IsFinite(vehicleMassKg) && vehicleMassKg > 0f ? vehicleMassKg * 9.80665f / 4f : TireReferenceLoadNewtons
    };

    /// <summary>The profile with the speeds, the peak torque and the gear ratios of <paramref name="physics"/>.</summary>
    public AudioProfile WithPowertrain(VehicleConfiguration physics) => this with
    {
        IdleRpm = physics.Engine.IdleRpm,
        RedlineRpm = physics.Engine.RedlineRpm,
        PeakTorqueNm = physics.Engine.TorqueCurve.Where(point => point.Length >= 2).Select(point => point[1]).DefaultIfEmpty(0f).Max(),
        Gearbox = new GearboxRatios([.. physics.Gearbox.ForwardRatios.Select(r => (double)r)], physics.Gearbox.ReverseRatio, physics.Gearbox.FinalDriveRatio)
    };
}

public interface IAudioBackend : IDisposable
{
    bool IsAvailable { get; }
    long DroppedEventCount { get; }
    void SetVehicle(in ConditionedAudioState state, in AudioVehicleState vehicle);
    void SetListener(in AudioListener listener);
    void Play(in AudioDiscreteEvent audioEvent);
    void Reset(long attempt);
    /// <summary>
    /// Connects the physics-rate wheel vibration queue (null disconnects) and sets the interior-view gain in [0, 1];
    /// called every render frame. Backends without the layer ignore both.
    /// </summary>
    void SetCabinVibration(CabinVibrationQueue? queue, float viewGain01);
    /// <summary>Engine and driveline of the physics, step by step (null disconnects); called every render frame, ignored by default.</summary>
    void SetDriveline(DrivelineQueue? queue) { }
    /// <summary>
    /// Tyre forces and body contacts of the physics, step by step (null disconnects), the material under a contact point and the user's
    /// levels; called every render frame, ignored by default.
    /// </summary>
    void SetContacts(ContactQueue? queue, IImpactMaterialLookup? materials, in ContactGains gains) { }
    /// <summary>
    /// Connects the physics-rate wiper queue (null disconnects), sets the interior-view gain in [0, 1] and gives the world position
    /// of each source (index 0 the motor, then the blades), for the pan and the distance of the exterior views; called every render
    /// frame. Backends without the layer ignore all of it.
    /// </summary>
    void SetWipers(WiperAudioQueue? queue, float viewGain01, ReadOnlySpan<Vector3> sourceWorldPositions);
    /// <summary>Rain intensity in [0, 1] and interior-view gain in [0, 1]; called every render frame. Backends without the layer ignore both.</summary>
    void SetRain(float intensity01, float viewGain01);
    /// <summary>Chassis scrape state, its surface and the linear gain (0 when body impacts are off); called every render frame.</summary>
    void SetScrape(in ChassisScrapeState state, ImpactMaterial material, float gain);
    /// <summary>Silences every sound while the simulation is paused and resumes them where they stopped; called every render frame.</summary>
    void SetPaused(bool paused);
    /// <summary>Master reverb parameters (smoothed) and whether the effect is on; called every render frame.</summary>
    void SetReverb(in ReverbParams parameters, bool enabled);
    /// <summary>Gain linéaire des sons de conduite synthétisés (<see cref="AudioSettings.DrivingSoundVolumeDb"/>) ; appelé à chaque image, sans effet par défaut.</summary>
    void SetDrivingSoundGain(float gain) { }
    /// <summary>Murs et toit autour de la voiture, pour les échos ; appelé à chaque image, sans effet par défaut.</summary>
    void SetSurroundings(in AudioSurroundings surroundings) { }
    void Update();
}

public sealed class NullAudioBackend : IAudioBackend
{
    public bool IsAvailable => false;
    public long DroppedEventCount => 0;
    public void SetVehicle(in ConditionedAudioState state, in AudioVehicleState vehicle) { }
    public void SetListener(in AudioListener listener) { }
    public void Play(in AudioDiscreteEvent audioEvent) { }
    public void Reset(long attempt) { }
    public void SetCabinVibration(CabinVibrationQueue? queue, float viewGain01) { }
    public void SetWipers(WiperAudioQueue? queue, float viewGain01, ReadOnlySpan<Vector3> sourceWorldPositions) { }
    public void SetRain(float intensity01, float viewGain01) { }
    public void SetScrape(in ChassisScrapeState state, ImpactMaterial material, float gain) { }
    public void SetPaused(bool paused) { }
    public void SetReverb(in ReverbParams parameters, bool enabled) { }
    public void Update() { }
    public void Dispose() { }
}

/// <summary>Headless sink with bounded event recording and latest-state capture.</summary>
public sealed class RecordingAudioBackend : IAudioBackend
{
    private readonly AudioDiscreteEvent[] _events;
    private int _count;
    private long _dropped;
    public RecordingAudioBackend(int eventCapacity = 1024) => _events = new AudioDiscreteEvent[Math.Max(1, eventCapacity)];
    public bool IsAvailable => true;
    public long DroppedEventCount => Interlocked.Read(ref _dropped);
    public int EventCount => _count;
    public ConditionedAudioState LatestState { get; private set; }
    public AudioVehicleState LatestVehicle { get; private set; }
    public AudioListener LatestListener { get; private set; }
    public CabinVibrationQueue? CabinQueue { get; private set; }
    public float CabinViewGain { get; private set; }
    public WiperAudioQueue? WiperQueue { get; private set; }
    public float WiperViewGain { get; private set; }
    /// <summary>World positions of the wiper sources of the last frame (motor first).</summary>
    public Vector3[] WiperSources { get; private set; } = [];
    public float RainIntensity { get; private set; }
    public float RainViewGain { get; private set; }
    public void SetRain(float intensity01, float viewGain01) { RainIntensity = intensity01; RainViewGain = viewGain01; }
    public ChassisScrapeState LatestScrape { get; private set; }
    public ImpactMaterial ScrapeMaterial { get; private set; }
    public float ScrapeGain { get; private set; }
    public void SetScrape(in ChassisScrapeState state, ImpactMaterial material, float gain) { LatestScrape = state; ScrapeMaterial = material; ScrapeGain = gain; }
    public bool Paused { get; private set; }
    public void SetPaused(bool paused) => Paused = paused;
    public ReverbParams LatestReverb { get; private set; } = ReverbParams.Dry;
    public bool ReverbOn { get; private set; }
    public void SetReverb(in ReverbParams parameters, bool enabled) { LatestReverb = parameters; ReverbOn = enabled; }
    public float DrivingSoundGain { get; private set; } = 1f;
    public void SetDrivingSoundGain(float gain) => DrivingSoundGain = gain;
    public ContactQueue? Contacts { get; private set; }
    public ContactGains ContactGains { get; private set; }
    public void SetContacts(ContactQueue? queue, IImpactMaterialLookup? materials, in ContactGains gains) { Contacts = queue; ContactGains = gains; }
    public AudioSurroundings LatestSurroundings { get; private set; }
    public void SetSurroundings(in AudioSurroundings surroundings) => LatestSurroundings = surroundings;
    public ReadOnlySpan<AudioDiscreteEvent> Events => _events.AsSpan(0, _count);
    public void SetVehicle(in ConditionedAudioState state, in AudioVehicleState vehicle) { LatestState = state; LatestVehicle = vehicle; }
    public void SetListener(in AudioListener listener) => LatestListener = listener;
    public void Play(in AudioDiscreteEvent audioEvent)
    {
        if (_count < _events.Length) _events[_count++] = audioEvent;
        else Interlocked.Increment(ref _dropped);
    }
    public void SetCabinVibration(CabinVibrationQueue? queue, float viewGain01) { CabinQueue = queue; CabinViewGain = viewGain01; }
    public void SetWipers(WiperAudioQueue? queue, float viewGain01, ReadOnlySpan<Vector3> sourceWorldPositions)
    {
        WiperQueue = queue;
        WiperViewGain = viewGain01;
        WiperSources = sourceWorldPositions.ToArray();
    }
    public void Reset(long attempt) { _count = 0; Interlocked.Exchange(ref _dropped, 0); LatestState = default; LatestVehicle = default; }
    public void Update() { }
    public void Dispose() { }
}

/// <summary>Allocation-free render/audio-rate parameter conditioning; physics remains raw and authoritative.</summary>
public sealed class AudioConditioner
{
    private readonly AudioProfile _profile;
    private float _load;
    public AudioConditioner(AudioProfile? profile = null) => _profile = profile ?? new AudioProfile();
    public void Reset() => _load = 0;

    public ConditionedAudioState Process(in AudioVehicleState v, float deltaSeconds)
    {
        float dt = float.IsFinite(deltaSeconds) ? Math.Clamp(deltaSeconds, 0f, .25f) : 0f;
        float smoothing = float.IsFinite(_profile.SmoothingSeconds) ? Math.Clamp(_profile.SmoothingSeconds, .005f, 1f) : .02f;
        float alpha = 1f - MathF.Exp(-dt / smoothing);
        // EngineLoad01 is the throttle the combustion sees (cuts and blips included).
        _load += (Unit(v.EngineLoad01) - _load) * alpha;
        return new(_load, v.LimiterActive);
    }

    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
