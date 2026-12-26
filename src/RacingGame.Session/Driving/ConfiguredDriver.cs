using System.Diagnostics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Driving;

/// <summary>Moves normalized levels and gear edges from the input producer to the fixed-step simulation.</summary>
public sealed class ConfiguredDriver : IDriverCommandSource
{
    private const int MaxPendingRequests = 32;

    private readonly DriverTransmission _transmission;
    private readonly DriverControlRamps _ramps;
    private readonly LegacyKeyboardReverse _keyboardReverse = new();
    private readonly object _gate = new();
    private readonly Queue<GearRequest> _requests = new(MaxPendingRequests);

    private long _capturedAttempt = -1;
    private long _capturedGeneration = -1;
    private DriverControlSettings _settings;
    private NormalizedDrivingControls _controls;
    private FastAxisChannel? _fastChannel;
    private FastAxes _fastAxes;
    private long _captureTimestamp;
    private long _inputTimestamp;
    private long _steeringReadTimestamp;
    private bool _requestOverflow;
    private bool _restartEnginePending;
    private bool _wiperSweepPending;
    private float _lockExcess;

    private long _activeAttempt = -1;
    private long _activeGeneration = -1;
    private DriverControlSettings _activeSettings;
    private int? _heldGear;
    private bool _retryHeldShift;
    private bool _reverseByButton;
    private TransmissionState _state;
    private ShiftRefusal _physicalGearRefusal;

    public ConfiguredDriver(VehicleConfiguration configuration)
        : this(configuration.SteeringRatio, configuration.MaximumRoadWheelAngleRadians, configuration.SteeringRateRadPerSecond, configuration.WheelbaseMeters,
            configuration.Gearbox, configuration.Engine.Turbo.AntiLagEnabled,
            configuration is { WheelRadiusMeters: > 0f, Engine.TorqueCurve.Count: > 0 } &&
            configuration.Gearbox.ForwardRatios.Count > 0 ? new AutomaticShiftPolicy(configuration) : null,
            configuration.AssistLateralAccelerationMps2) { }

    internal ConfiguredDriver(float steeringRatio, float maximumRoadWheelAngle, float steeringRate, float wheelbase, GearboxConfiguration gearbox,
        bool antiLag, AutomaticShiftPolicy? policy = null, float assistLateralAcceleration = 8f)
    {
        _transmission = new DriverTransmission(gearbox, antiLag, policy);
        _ramps = new DriverControlRamps(steeringRatio, maximumRoadWheelAngle, steeringRate, wheelbase, assistLateralAcceleration);
    }

    /// <summary>Plus vieil âge, en secondes, d'un axe rapide encore utilisé par le pilote.</summary>
    public const double FastAxisMaxAgeSeconds = 0.02;

    private static readonly long FastAxisMaxAgeTicks = (long)(FastAxisMaxAgeSeconds * Stopwatch.Frequency);

    /// <summary>Horloge de l'âge des axes rapides (Stopwatch, comme les horodatages du worker d'entrée) ; virtuelle dans les contrôles.</summary>
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>Branche (ou, avec null, débranche) le canal des axes rapides publiés par le worker d'entrée.</summary>
    public void AttachFastAxes(FastAxisChannel? channel)
    {
        lock (_gate)
        {
            _fastChannel = channel;
            _fastAxes = default;
        }
    }

    /// <inheritdoc />
    public long InputTimestamp => Volatile.Read(ref _inputTimestamp);

    /// <inheritdoc />
    public long SteeringReadTimestamp => Volatile.Read(ref _steeringReadTimestamp);

    /// <summary>Vrai tant que le volant est analogique (ni clavier ni touches de direction) et que les commandes sont actives.</summary>
    public bool IsAnalogSteering
    {
        get { lock (_gate) return _controls.Enabled && !_controls.DigitalSteering; }
    }

    public bool UsesTarmacAssist
    {
        get { lock (_gate) return _controls.Enabled && _controls.DigitalSteering; }
    }

    public float SteeringLockExcessRadians
    {
        get { lock (_gate) return _lockExcess; }
    }

    public TransmissionState Transmission
    {
        get
        {
            lock (_gate)
                return _state.Refusal == ShiftRefusal.None ? _state with { Refusal = _physicalGearRefusal } : _state;
        }
    }

    /// <summary>
    /// Levels replace the previous capture. Input edges are consumed once in submission order. Increment the
    /// generation when input mappings or availability change to discard edges from the previous configuration.
    /// </summary>
    public void Capture(long attempt, long generation, in DriverControlSettings settings,
        in NormalizedDrivingControls controls, ReadOnlySpan<GearRequest> requests = default)
    {
        lock (_gate)
        {
            if (attempt < _capturedAttempt || (attempt == _capturedAttempt && generation < _capturedGeneration))
                return;

            if (attempt != _capturedAttempt || generation != _capturedGeneration || settings != _settings || !controls.Enabled)
                ClearRequests();

            _capturedAttempt = attempt;
            _capturedGeneration = generation;
            _captureTimestamp = Clock.GetTimestamp();
            _settings = settings;
            _controls = controls with
            {
                Steering = ClampFinite(controls.Steering, -1f),
                Throttle = ClampFinite(controls.Throttle),
                Brake = ClampFinite(controls.Brake),
                Clutch = ClampFinite(controls.Clutch),
                Handbrake = ClampFinite(controls.Handbrake),
                HybridRegen = ClampFinite(controls.HybridRegen)
            };
            _restartEnginePending |= controls.Enabled && controls.RestartEngine;
            _wiperSweepPending |= controls.Enabled && controls.WiperSweep;

            if (!controls.Enabled || _requestOverflow) return;
            if (requests.Length > MaxPendingRequests - _requests.Count)
            {
                _requests.Clear();
                _requestOverflow = true;
                return;
            }
            foreach (GearRequest request in requests) _requests.Enqueue(request);
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            // A fresh attempt may already have been captured while the simulation worker was finishing the old one.
            if (_capturedAttempt <= _activeAttempt)
            {
                _controls = default;
                ClearRequests();
            }
            _activeAttempt = -1;
            _activeGeneration = -1;
            _transmission.Reset();
            _ramps.Reset();
            _keyboardReverse.Reset();
            _heldGear = null;
            _retryHeldShift = _reverseByButton = false;
            _state = new(null, 1, ShiftRefusal.None);
            _physicalGearRefusal = ShiftRefusal.None;
        }
    }

    /// <summary>Puts the sequential or automatic gearbox command on <paramref name="gear"/>, after the car was put back in an earlier state. The gate of an H-pattern shifter keeps the last word.</summary>
    public void SyncGear(int gear)
    {
        lock (_gate)
        {
            if (_settings.Mode == TransmissionMode.HPattern) return;
            _requests.Clear();
            _transmission.Reset(gear);
            _state = new(null, gear, ShiftRefusal.None);
        }
    }

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        lock (_gate)
        {
            _lockExcess = 0f;
            Volatile.Write(ref _inputTimestamp, 0L);
            Volatile.Write(ref _steeringReadTimestamp, 0L);
            if (_capturedAttempt != step.Attempt)
                return new DriverInputs { RequestedGear = _settings.Mode == TransmissionMode.Automatic ? 1 : 0, Cockpit = _controls.Cockpit };

            ApplyConfiguration(step.Attempt);
            _physicalGearRefusal = observation.GearChange?.Refusal switch
            {
                GearEngagementRefusal.ClutchOrRevMatch => ShiftRefusal.ClutchOrRevMatch,
                GearEngagementRefusal.Overrev => ShiftRefusal.Overrev,
                GearEngagementRefusal.ReverseSpeed => ShiftRefusal.ReverseSpeed,
                _ => ShiftRefusal.None
            };
            if (!_controls.Enabled)
            {
                _ramps.Reset();
                _keyboardReverse.Reset();
                if (_settings.Mode == TransmissionMode.HPattern) BlockHeldPosition();
                _state = new(null, 0, HRefusal(_controls.HStatus));
                return new DriverInputs { Cockpit = _controls.Cockpit };
            }

            NormalizedDrivingControls controls = _controls;
            Volatile.Write(ref _inputTimestamp, _captureTimestamp);
            if (_fastChannel is not null) ApplyFastAxes(ref controls);
            float throttle = controls.Throttle;
            float brake = controls.Brake;
            bool keyboardReverseHeld = false;
            if (_requestOverflow)
            {
                ClearRequests();
                if (_settings.Mode != TransmissionMode.Automatic) BlockHeldPosition();
                _state = new(null, _transmission.Gear, ShiftRefusal.InputOverflow);
            }
            else if (_settings.Mode == TransmissionMode.Automatic)
            {
                keyboardReverseHeld = ApplyAutomatic(step.StepNumber, in observation, ref throttle, ref brake);
            }
            else
            {
                ApplyManual(step.StepNumber, in observation, throttle);
            }

            var (steering, appliedThrottle, appliedBrake) = _ramps.Apply(step.DeltaSeconds, in observation,
                in controls, throttle, brake, keyboardReverseHeld, _settings.WheelRotationRangeDegrees);
            _lockExcess = _ramps.SteeringLockExcess;
            var command = _transmission.CreateCommand(step.StepNumber, steering, appliedThrottle, appliedBrake,
                _controls.Handbrake, _settings.ManualClutch ? controls.Clutch : null,
                ManualGate, observation.GearChange.HasValue, _controls.DigitalClutch);
            command.RestartEngine = _restartEnginePending;
            command.ActiveAeroRequested = _controls.ActiveAeroRequested;
            command.PitLimiter = _controls.Enabled && _controls.PitLimiter;
            command.Wipers = _controls.Enabled ? _controls.Wipers : RacingGame.Physics.Presentation.WiperMode.Off;
            command.WiperSweep = _wiperSweepPending;
            command.RainLight = _controls.Enabled && _controls.RainLight;
            command.PushToPass = _controls.Enabled && _controls.PushToPass;
            command.HybridDeploy = _controls.Enabled && _controls.HybridDeploy;
            command.HybridRegen = _controls.Enabled ? _controls.HybridRegen : 0f;
            _wiperSweepPending = false;
            command.Cockpit = _controls.Cockpit;
            _restartEnginePending = false;
            return command;
        }
    }

    /// <summary>
    /// Replaces, in the local copy only, the analog levels the worker published more recently than the image capture.
    /// A value from another generation or older than <see cref="FastAxisMaxAgeSeconds"/> is ignored; digital channels keep the capture.
    /// </summary>
    private void ApplyFastAxes(ref NormalizedDrivingControls controls)
    {
        if (_fastChannel!.TryRead(out FastAxes read)) _fastAxes = read;
        FastAxes fast = _fastAxes;
        if (fast.Valid == FastAxisMask.None || fast.Generation != _capturedGeneration ||
            Clock.GetTimestamp() - fast.Timestamp > FastAxisMaxAgeTicks)
            return;

        if ((fast.Valid & FastAxisMask.Steering) != 0 && !controls.DigitalSteering)
        {
            controls = controls with { Steering = ClampFinite(fast.Steering, -1f) };
            Volatile.Write(ref _inputTimestamp, fast.Timestamp);
            Volatile.Write(ref _steeringReadTimestamp, fast.Timestamp);
        }
        if ((fast.Valid & FastAxisMask.Throttle) != 0 && !controls.DigitalThrottle)
            controls = controls with { Throttle = ClampFinite(fast.Throttle) };
        if ((fast.Valid & FastAxisMask.Brake) != 0 && !controls.DigitalBrake)
            controls = controls with { Brake = ClampFinite(fast.Brake) };
        if ((fast.Valid & FastAxisMask.Clutch) != 0 && !controls.DigitalClutch)
            controls = controls with { Clutch = ClampFinite(fast.Clutch) };
    }

    private void ApplyConfiguration(long attempt)
    {
        if (_activeAttempt == attempt && _activeGeneration == _capturedGeneration && _activeSettings == _settings)
            return;

        if (_activeAttempt != attempt || _activeSettings.Mode != _settings.Mode)
        {
            _transmission.Reset(_settings.Mode == TransmissionMode.Automatic ? 1 : 0);
            _heldGear = null;
            _reverseByButton = false;
        }

        _activeAttempt = attempt;
        _activeGeneration = _capturedGeneration;
        _activeSettings = _settings;
        _ramps.Reset();
        _keyboardReverse.Reset();
        _retryHeldShift = false;
        _state = new(null, _transmission.Gear, ShiftRefusal.None);
    }

    private bool ApplyAutomatic(long step, in DriverObservation observation, ref float throttle, ref float brake)
    {
        _transmission.ClearAutomaticRequest();
        if (_requests.TryDequeue(out GearRequest request) && request.Kind == GearRequestKind.Reverse)
        {
            int gear = _transmission.Gear < 0 ? 1 : -1;
            if (_transmission.CanReverse(in observation, throttle) && _transmission.RequestGear(step, gear))
            {
                _reverseByButton = gear < 0;
                _keyboardReverse.Reset();
                _state = new(gear, _transmission.Gear, ShiftRefusal.None);
                return false;
            }
        }

        if (_settings.LegacyKeyboardReverse && !_reverseByButton)
        {
            bool down = _controls.DigitalBrake && brake > 0f;
            (throttle, brake) = _keyboardReverse.Apply(step, in observation, _transmission, throttle, brake, down);
            _state = new(_transmission.AutomaticRequest, _transmission.Gear, _transmission.AutomaticRefusal);
            return down;
        }

        _transmission.ApplyAutomaticShift(step, in observation, throttle);
        _state = new(_transmission.AutomaticRequest, _transmission.Gear, _transmission.AutomaticRefusal);
        return false;
    }

    private void ApplyManual(long step, in DriverObservation observation, float throttle)
    {
        if (_settings.Mode == TransmissionMode.HPattern && HandleHeldPosition(step, in observation, throttle)) return;
        if (!_requests.TryDequeue(out GearRequest request)) return;

        switch (request.Kind)
        {
            case GearRequestKind.Neutral:
                RequestManualGear(step, 0, in observation, throttle);
                break;
            case GearRequestKind.Reverse:
                RequestManualGear(step, -1, in observation, throttle);
                break;
            case GearRequestKind.SelectGear when _settings.Mode == TransmissionMode.HPattern:
                RequestManualGear(step, request.Gear, in observation, throttle);
                break;
            case GearRequestKind.ShiftUp when _settings.Mode == TransmissionMode.Sequential:
                RequestManualGear(step, Math.Max(1, _transmission.Gear + 1), in observation, throttle);
                break;
            case GearRequestKind.ShiftDown when _settings.Mode == TransmissionMode.Sequential:
                RequestManualGear(step, Math.Max(-1, _transmission.Gear - 1), in observation, throttle,
                    allowImmediateReverseFromNeutral: _transmission.Gear == 0);
                break;
        }
    }

    private bool HandleHeldPosition(long step, in DriverObservation observation, float throttle)
    {
        ShiftRefusal refusal = HRefusal(_controls.HStatus);
        int? gear = _controls.HeldGear;
        bool changed = gear != _heldGear;
        if (refusal != ShiftRefusal.None || (changed && gear is null) ||
            _requests.Contains(new GearRequest(GearRequestKind.Neutral)))
        {
            BlockHeldPosition();
            _state = new(0, 0, refusal);
            return true;
        }

        if (_state.Refusal is ShiftRefusal.ConflictingGates or ShiftRefusal.AwaitingConfirmation)
            _state = new(null, _transmission.Gear, ShiftRefusal.None);
        if (gear is null) return false;

        bool leftPreviousGate = changed && _heldGear is not null && _heldGear == _transmission.Gear;
        _requests.Clear();
        _heldGear = gear;
        if (changed || _retryHeldShift)
        {
            RequestManualGear(step, gear.Value, in observation, throttle);
            if (leftPreviousGate && _state.Refusal != ShiftRefusal.None)
            {
                _transmission.SelectNeutral();
                _state = _state with { CommandedGear = 0 };
            }
            _retryHeldShift = _state.Refusal == ShiftRefusal.ShiftCooldown;
        }
        return true;
    }

    private void RequestManualGear(long step, int gear, in DriverObservation observation, float throttle,
        bool allowImmediateReverseFromNeutral = false)
    {
        ShiftRefusal result = _transmission.RequestManualGear(step, gear, in observation, throttle, ManualGate,
            allowImmediateReverseFromNeutral);
        _state = new(gear, _transmission.Gear, result);
    }

    private void BlockHeldPosition()
    {
        _requests.Clear();
        _transmission.SelectNeutral();
        _heldGear = _controls.HStatus == HPatternStatus.None ? _controls.HeldGear : null;
        _retryHeldShift = false;
    }

    private void ClearRequests()
    {
        _requests.Clear();
        _requestOverflow = false;
        _restartEnginePending = false;
        _wiperSweepPending = false;
    }

    private static ShiftRefusal HRefusal(HPatternStatus status) => status switch
    {
        HPatternStatus.Conflict => ShiftRefusal.ConflictingGates,
        HPatternStatus.AwaitingConfirmation => ShiftRefusal.AwaitingConfirmation,
        _ => ShiftRefusal.None
    };

    private bool ManualGate => _settings.Mode == TransmissionMode.HPattern && _settings.ManualClutch && !_controls.DigitalClutch;

    private static float ClampFinite(float value, float min = 0f) =>
        float.IsFinite(value) ? Math.Clamp(value, min, 1f) : 0f;
}
