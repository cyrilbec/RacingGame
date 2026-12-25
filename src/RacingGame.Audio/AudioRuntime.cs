using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>Consumes latest-value continuous state and drains transients on the render/audio thread.</summary>
public sealed class AudioRuntime(IAudioBackend backend, AudioProfile? profile = null)
{
    private readonly IAudioBackend _backend = backend ?? throw new ArgumentNullException(nameof(backend));
    private readonly AudioProfile _profile = profile ?? new AudioProfile();
    private readonly AudioConditioner _conditioner = new(profile);
    private long _attempt;
    private readonly ReverbSmoother _reverb = new();
    private bool _reverbJump;
    private readonly SurroundingsProbe _surroundings = new();
    /// <summary>Réglages utilisateur, lus à chaque mise à jour.</summary>
    public AudioSettings Settings { get; set; } = AudioSettings.Default;
    /// <summary>Material under a contact point; null: Concrete.</summary>
    public IImpactMaterialLookup? MaterialLookup { get; set; }
    /// <summary>Acoustic field of the stage (reverb input, prompt 11); null: open field.</summary>
    public AcousticField? AcousticField { get; set; }
    /// <summary>Reverb tuning read at audio start-up.</summary>
    public ReverbTuning ReverbTuning { get; set; } = new();
    /// <summary>Kerb teeth of the stage, for their pitch; null: the usual teeth of the calendar.</summary>
    public KerbTeethField? KerbTeeth { get; set; }
    private ChassisScrapeState _scrape;
    // Le moteur à tubes tire lui-même les détonations de l'essence restée dans ses conduits.
    private readonly BackfireScheduler? _backfire = profile is { PipeEngine: null, Backfire: { } pops } ? new BackfireScheduler(pops, profile!) : null;
    private SimulationAudioEventQueue? _events;
    private readonly HapticModel _haptic = new(profile);
    private Vector3[] _wiperBody = [], _wiperWorld = [];

    /// <summary>
    /// Positions of the wiper sources in the vehicle body frame (ISO, metres from the vehicle reference point), the motor first then
    /// each blade pivot. They place the sounds in the exterior views and pan them in the interior one. Call once, before the first update.
    /// </summary>
    public void ConfigureWipers(IReadOnlyList<Vector3> bodyPositions)
    {
        _wiperBody = [.. bodyPositions.Take(WiperAudioSynth.MaxSources)];
        _wiperWorld = new Vector3[_wiperBody.Length];
        for (int i = 0; i < _wiperBody.Length; i++) _wiperWorld[i] = _wiperBody[i];
    }
    /// <summary>Sortie tactile (vibreurs d'assise) ; null : aucun périphérique. Posée une fois par l'hôte, libérée par <see cref="Dispose"/>.</summary>
    public IHapticOutput? Haptics { get; set; }
    /// <summary>Calcule les niveaux tactiles même sans périphérique (télémétrie sortante).</summary>
    public bool HapticLevelsEnabled { get; set; }
    /// <summary>Derniers niveaux tactiles ; lisible de tout thread. Nuls tant que ni <see cref="Haptics"/> ni <see cref="HapticLevelsEnabled"/>.</summary>
    public HapticLevels HapticLevels => _haptic.Levels;
    public long DroppedEventCount => (_events?.DroppedCount ?? 0) + _backend.DroppedEventCount;

    public void Update(PublishedStep? newest, long requestedAttempt, SimulationAudioEventQueue events,
        in AudioListener listener, float deltaSeconds, CabinVibrationQueue? cabinVibration = null, float cabinViewGain01 = 0f,
        WiperAudioQueue? wiperAudio = null, float rain01 = 0f, bool paused = false,
        DrivelineQueue? driveline = null, ContactQueue? contacts = null)
    {
        _events = events;
        if (requestedAttempt != _attempt)
        {
            _attempt = requestedAttempt;
            _conditioner.Reset();
            _scrape = default;
            _surroundings.Reset();
            _backfire?.Reset();
            _backend.Reset(_attempt);
            _haptic.Reset();
            Haptics?.Reset(_attempt);
            _reverbJump = true;
        }
        AudioVehicleState? current = null;
        if (newest is { } step && step.Attempt == requestedAttempt)
        {
            AudioVehicleState vehicle = Map(step);
            current = vehicle;
            ConditionedAudioState conditioned = _conditioner.Process(in vehicle, deltaSeconds);
            _backend.SetVehicle(in conditioned, in vehicle);
            _backend.SetSurroundings(_surroundings.Update(AcousticField, vehicle.EnginePositionMeters, vehicle.Forward, deltaSeconds));
            _scrape = FiniteScrape(step.Scrape);
            if (Haptics is not null || HapticLevelsEnabled)
            {
                _haptic.Update(in vehicle, deltaSeconds);
                Haptics?.SetLevels(_haptic.Levels, _haptic.EngineHz);
            }
            VehicleState pose = step.Vehicle.State;
            if (FiniteOrZero(pose.PositionMeters) == pose.PositionMeters)
                for (int i = 0; i < _wiperBody.Length; i++)
                    _wiperWorld[i] = pose.PositionMeters + Vector3.Transform(_wiperBody[i], pose.Orientation);
        }
        _backend.SetListener(in listener);
        _backend.SetCabinVibration(cabinVibration, float.IsFinite(cabinViewGain01) ? Math.Clamp(cabinViewGain01, 0f, 1f) : 0f);
        _backend.SetDriveline(driveline);
        _backend.SetWipers(wiperAudio, float.IsFinite(cabinViewGain01) ? Math.Clamp(cabinViewGain01, 0f, 1f) : 0f, _wiperWorld);
        _backend.SetRain(float.IsFinite(rain01) ? Math.Clamp(rain01, 0f, 1f) : 0f,
            float.IsFinite(cabinViewGain01) ? Math.Clamp(cabinViewGain01, 0f, 1f) : 0f);
        AudioSettings settings = Settings ?? AudioSettings.Default;
        _backend.SetDrivingSoundGain(settings.DrivingSoundGain);
        float impactGain = settings.ImpactGain;
        ContactGains gains = new(settings.DrivingSoundGain, settings.WheelImpactsEnabled ? impactGain : 0f, settings.BodyImpactsEnabled ? impactGain : 0f);
        _backend.SetContacts(contacts, MaterialLookup, in gains);
        _backend.SetScrape(in _scrape, _scrape.Active ? MaterialFor(ImpactCause.Body, _scrape.ContactPointMeters) : ImpactMaterial.None,
            settings.BodyImpactsEnabled ? impactGain : 0f);
        while (events.TryRead(out SimulationAudioEvent e))
        {
            if (e.Attempt != _attempt) continue;
            AudioEventKind kind = e.Kind switch
            {
                SimulationAudioEventKind.GearShift => AudioEventKind.GearShift,
                SimulationAudioEventKind.Backfire => AudioEventKind.Backfire,
                SimulationAudioEventKind.WheelImpact => AudioEventKind.WheelImpact,
                _ => AudioEventKind.Impact
            };
            if (kind == AudioEventKind.WheelImpact && !settings.WheelImpactsEnabled) continue;
            if (kind == AudioEventKind.Impact && !settings.BodyImpactsEnabled) continue;
            bool impact = kind is AudioEventKind.Impact or AudioEventKind.WheelImpact;
            AudioDiscreteEvent converted = new(e.Attempt, e.Tick, kind,
                float.IsFinite(e.Strength) ? Math.Clamp(e.Strength, 0f, 1f) : 0f)
            {
                Detail = e.Detail,
                Material = impact ? MaterialFor(e.Detail.Cause, e.Detail.ContactPointMeters) : ImpactMaterial.None,
                Downshift = e.Downshift,
                Gain = impact ? impactGain : 1f
            };
            _backend.Play(in converted);
            if (kind == AudioEventKind.GearShift) _haptic.Impact(.2f);
            else if (kind is AudioEventKind.Impact or AudioEventKind.WheelImpact) _haptic.Impact(converted.Strength);
            if (kind == AudioEventKind.GearShift && !e.Downshift && current is { } shifting) _backfire?.Upshift(in shifting);
        }
        if (!paused && current is { } driving && _backfire is { } scheduler && scheduler.Step(in driving, deltaSeconds, out float strength))
        {
            AudioDiscreteEvent pop = new(driving.Attempt, driving.Tick, AudioEventKind.Backfire, strength);
            _backend.Play(in pop);
        }
        _backend.SetPaused(paused);
        if (Haptics is { } haptics)
        {
            try
            {
                haptics.SetPaused(paused);
                haptics.Update();
            }
            catch (InvalidOperationException)
            {
                // Le périphérique tactile a disparu : le son du jeu continue sans lui.
                Haptics = null;
                haptics.Dispose();
            }
        }
        float interior = float.IsFinite(cabinViewGain01) ? Math.Clamp(cabinViewGain01, 0f, 1f) : 0f;
        AcousticSample sample = AcousticField?.Sample(listener.PositionMeters) ?? AcousticSample.Open;
        ReverbParams target = ReverbModel.Target(in sample, interior, ReverbTuning);
        ReverbParams reverb;
        if (_reverbJump) { _reverb.Reset(in target); reverb = _reverb.Current; _reverbJump = false; }
        else reverb = _reverb.Step(in target, float.IsFinite(deltaSeconds) ? Math.Max(deltaSeconds, 0f) : 0f, ReverbTuning.SmoothingSeconds);
        _backend.SetReverb(in reverb, settings.ReverbEnabled);
        _backend.Update();
    }

    public void Dispose()
    {
        Haptics?.Dispose();
        Haptics = null;
        _backend.Dispose();
    }

    private ImpactMaterial MaterialFor(ImpactCause cause, Vector3 contactPoint)
    {
        if (cause == ImpactCause.Ground) return ImpactMaterial.Ground;
        ImpactMaterial m = MaterialLookup?.MaterialAt(contactPoint) ?? ImpactMaterial.Concrete;
        return m == ImpactMaterial.None ? ImpactMaterial.Concrete : m;
    }

    private static ChassisScrapeState FiniteScrape(in ChassisScrapeState s) =>
        s.Active && float.IsFinite(s.SlideSpeedMps) && float.IsFinite(s.NormalForceNewtons) ? s : default;

    private AudioVehicleState Map(in PublishedStep s)
    {
        PhysicsTelemetry? maybe = s.Telemetry;
        bool available = maybe.HasValue;
        PhysicsTelemetry t = maybe.GetValueOrDefault();
        float redline = Math.Max(_profile.RedlineRpm, _profile.IdleRpm + 1f);
        float load = available ? Math.Clamp(t.EngineThrottle01, 0f, 1f) : 0f;
        System.Numerics.Quaternion orientation = s.Vehicle.State.Orientation;
        bool oriented = orientation.LengthSquared() > .5f;
        float damper = available ? Math.Max(Math.Max(MathF.Abs(t.FrontLeft.SuspensionSpeedMps), MathF.Abs(t.FrontRight.SuspensionSpeedMps)),
            Math.Max(MathF.Abs(t.RearLeft.SuspensionSpeedMps), MathF.Abs(t.RearRight.SuspensionSpeedMps))) : 0f;
        bool limiter = available && t.Engine.LimiterState is EngineLimiterState.Limiting or EngineLimiterState.Cut;
        float engineBrake = 0f;
        float speed = s.Vehicle.State.LinearVelocityMps.Length();
        if (available && t.Engine.Running && s.Vehicle.State.Gear != 0 && s.Throttle01 <= 0.08f &&
            float.IsFinite(speed) && speed >= 1f)
        {
            // Applied combustion torque minus net torque is the modeled engine drag in Nm.
            // The in-gear and speed gates avoid labeling neutral coast or a stationary idle as overrun.
            float dragTorqueNm = t.Engine.AppliedCombustionTorqueNm - t.Engine.NetTorqueNm;
            engineBrake = float.IsFinite(dragTorqueNm) ? Math.Clamp(dragTorqueNm / 60f, 0f, 1f) : 0f;
        }
        float airSpeed = 0f, wake = 0f, yaw = 0f, stall = 0f;
        if (available && t.Aero is { } aero)
        {
            airSpeed = FiniteOrZero(aero.LocalAirVelocityMps).Length();
            // Sillage estimé : l'air relatif est plus lent que le sol sur une voiture qui en suit une autre ; un vent de face ou de dos le fausse (estimation).
            wake = speed > 20f ? Math.Clamp(1f - airSpeed / speed, 0f, 1f) : 0f;
            yaw = float.IsFinite(aero.BetaRadians) ? aero.BetaRadians : 0f;
            stall = float.IsFinite(aero.Stall01) ? Math.Clamp(aero.Stall01, 0f, 1f) : 0f;
        }
        return new(s.Attempt, s.Tick, available, available, available && t.Engine.Running,
            available ? t.EngineRpm : s.Vehicle.State.EngineRpm, redline, load,
            available ? Math.Max(0f, t.Engine.BoostAbsoluteBar - 1f) : 0f, limiter,
            FiniteOrZero(s.Vehicle.State.PositionMeters), FiniteOrZero(s.Vehicle.State.LinearVelocityMps),
            Corner(available, t.FrontLeft, s.Brake01 * t.AbsBrakePressure.X), Corner(available, t.FrontRight, s.Brake01 * t.AbsBrakePressure.Y),
            Corner(available, t.RearLeft, s.Brake01 * t.AbsBrakePressure.Z), Corner(available, t.RearRight, s.Brake01 * t.AbsBrakePressure.W),
            engineBrake, available && t.ChassisSoilContact, s.Scrape,
            oriented ? Vector3.Transform(Vector3.UnitX, orientation) : Vector3.UnitX,
            oriented ? Vector3.Transform(Vector3.UnitZ, orientation) : Vector3.UnitZ,
            s.Throttle01, available ? t.TractionTorqueFraction : 1f, float.IsFinite(damper) ? damper : 0f,
            airSpeed, wake, yaw, stall,
            s.Vehicle.State.Gear, available ? FiniteOrZero(t.Drivetrain.TransmissionInputRpm) : 0f, available ? FiniteOrZero(t.Drivetrain.ClutchTorqueNm) : 0f);
    }

    /// <summary>Wheel, brake and the kerb teeth under it. A painted kerb without teeth keeps a faint relief.</summary>
    private AudioWheelState Corner(bool available, in WheelTelemetry w, float brake01)
    {
        AudioWheelState wheel = Wheel(available, in w);
        float pitch = .3f, height = .006f;
        if (wheel.SurfaceWeights4To6.Z > 0f && KerbTeeth is { } teeth && !teeth.TryTeethAt(new(wheel.PositionMeters.X, wheel.PositionMeters.Y), out pitch, out height))
            (pitch, height) = (.3f, .002f);
        return wheel with { Brake01 = Math.Clamp(FiniteOrZero(brake01), 0f, 1f), KerbPitchMeters = pitch, KerbHeightMeters = height };
    }

    /// <summary>Wheel telemetry as the audio layers read it (finite, bounded values).</summary>
    public static AudioWheelState Wheel(bool available, in WheelTelemetry w) => new(available, w.HasContact,
        FiniteOrZero(w.ContactPositionMeters), float.IsFinite(w.TireSaturation) ? Math.Max(0f, w.TireSaturation) : 0f,
        float.IsFinite(w.SlideSpeedMps) ? Math.Max(0f, w.SlideSpeedMps) : 0f, float.IsFinite(w.NormalLoadNewtons) ? Math.Max(0f, w.NormalLoadNewtons) : 0f, w.Surface,
        w.SurfaceWeights0To3, w.SurfaceWeights4To6,
        float.IsFinite(w.WaterDepthMeters) ? Math.Max(0f, w.WaterDepthMeters) : 0f,
        float.IsFinite(w.Emission.WaterSprayKgPerS) ? Math.Max(0f, w.Emission.WaterSprayKgPerS) : 0f,
        FiniteOrZero(w.SuspensionSpeedMps), FiniteOrZero(w.SuspensionForceNewtons))
    { FlatSpotDepthMeters = Math.Clamp(FiniteOrZero(w.FlatSpotDepthMeters), 0f, .02f) };

    private static float FiniteOrZero(float value) => float.IsFinite(value) ? value : 0f;

    private static Vector3 FiniteOrZero(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) ? value : Vector3.Zero;
}
