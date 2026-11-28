using RacingGame.Controls;
using RacingGame.Physics.Contracts;

namespace RacingGame.Client.Controls;

/// <summary>
/// Per-vehicle cockpit and camera settings: ABS, TC, brake bias, engine map, throttle map, FOV, seat, mirrors.
/// Owns the stored values and their delayed save; <see cref="ControlsHost"/> only routes the actions to it.
/// </summary>
public sealed class CockpitCameraSettings
{
    private const double SaveDelaySeconds = 0.5;

    private readonly Action<string> _reportProblem;
    private VehicleSettingsStore _store = null!;
    private VehicleSettingsLibrary _library = new();
    private string _vehicleId = "";
    private CockpitSpecs? _cockpit;
    private float _defaultFrontBrakePercent;
    private bool _dirty;
    private double _saveRemaining;

    /// <param name="reportProblem">Receives a warning when the settings cannot be saved.</param>
    public CockpitCameraSettings(Action<string> reportProblem) => _reportProblem = reportProblem;

    /// <summary>Raised when the active profile's interior FOV or the current seat offset changed.</summary>
    public event Action? CameraSettingsChanged;
    /// <summary>Short message describing an in-game camera or cockpit adjustment.</summary>
    public event Action<string>? CameraFeedback;
    /// <summary>Raised when an ABS, TC, brake bias or engine map action changed a stored cockpit setting.</summary>
    public event Action<string>? CockpitChanged;

    /// <summary>Package id of the loaded vehicle. Its user settings (FOV, seat) are stored under it.</summary>
    public string VehicleId
    {
        get => _vehicleId;
        set
        {
            if (value == _vehicleId) return;
            Flush();
            _vehicleId = value ?? "";
        }
    }

    /// <summary>User settings of the current vehicle: stored values, or defaults when none is loaded.</summary>
    public VehicleUserSettings Current => _library.Get(_vehicleId);

    /// <summary>True when the loaded vehicle has a central mirror drawn as a reflection, the only central mirror the user can aim.</summary>
    public bool CenterMirrorAdjustable { get; set; }

    /// <summary>
    /// Adjustable settings of the loaded vehicle, and its default front brake share in percent. Without a
    /// <c>cockpit</c> section, the actions report that the setting is fixed.
    /// </summary>
    public void ConfigureCockpit(CockpitSpecs? specs, float defaultFrontBrakePercent)
    {
        _cockpit = specs;
        _defaultFrontBrakePercent = defaultFrontBrakePercent;
    }

    /// <summary>Selection sent to the solver: stored choices bounded by the vehicle's own limits.</summary>
    public CockpitSelection Selection
    {
        get
        {
            VehicleUserSettings stored = Current;
            CockpitSelection selection = default;
            if (_cockpit?.Abs is { } abs && stored.AbsLevel is { } absLevel) selection.AbsLevel = abs.Clamp(absLevel);
            if (_cockpit?.TractionControl is { } tc && stored.TcLevel is { } tcLevel) selection.TcLevel = tc.Clamp(tcLevel);
            if (_cockpit?.BrakeBias is { } bias && stored.BrakeBiasOffsetPercent is { } offset)
                selection.BrakeBiasOffsetPercent = bias.Clamp(offset);
            if (_cockpit?.ThrottleShape is { } shape && stored.ThrottleLevel is { } throttleLevel)
                selection.ThrottleLevel = shape.Clamp(throttleLevel);
            if (_cockpit?.EngineMaps is { Length: > 0 } maps && stored.EngineMap is { } map)
                selection.EngineMap = Math.Clamp(map, 0, maps.Length - 1);
            return selection;
        }
    }

    /// <summary>Reads the stored settings from <paramref name="directory"/>. Returns a warning, or null.</summary>
    public string? Load(string directory)
    {
        _store = new(directory);
        var loaded = _store.Load();
        _library = loaded.Library ?? new();
        return loaded.Warning;
    }

    /// <summary>Flushes, then reloads the vehicle settings from disk, as after a restart.</summary>
    public void Reload(string directory)
    {
        Flush();
        Load(directory);
        CameraSettingsChanged?.Invoke();
    }

    /// <summary>Advances the delayed save; call once per frame.</summary>
    public void Tick(double delta)
    {
        if (_dirty && (_saveRemaining -= delta) <= 0) Flush();
    }

    public void NotifyChanged() => CameraSettingsChanged?.Invoke();

    /// <summary>Shows a message to the driver and returns it.</summary>
    public string Announce(string text)
    {
        CameraFeedback?.Invoke(text);
        return text;
    }

    /// <summary>Applies one cockpit step (ABS, TC, brake bias, engine map). Returns the announced message.</summary>
    public string? AdjustCockpit(ControlActionKind kind)
    {
        if (_vehicleId.Length == 0) return null;
        VehicleUserSettings current = Current;
        VehicleUserSettings updated = current;
        string message;
        switch (kind)
        {
            case ControlActionKind.AbsIncrease or ControlActionKind.AbsDecrease:
                if (_cockpit?.Abs is not { } abs) return Announce("ABS non réglable sur ce véhicule");
                int absLevel = abs.Clamp((current.AbsLevel ?? abs.DefaultLevel) + (kind == ControlActionKind.AbsIncrease ? 1 : -1));
                updated = current with { AbsLevel = absLevel == abs.DefaultLevel ? null : absLevel };
                message = absLevel == 0 ? "ABS coupé" : $"ABS {absLevel}";
                break;
            case ControlActionKind.TcIncrease or ControlActionKind.TcDecrease:
                if (_cockpit?.TractionControl is not { } tc) return Announce("Antipatinage non réglable sur ce véhicule");
                int tcLevel = tc.Clamp((current.TcLevel ?? tc.DefaultLevel) + (kind == ControlActionKind.TcIncrease ? 1 : -1));
                updated = current with { TcLevel = tcLevel == tc.DefaultLevel ? null : tcLevel };
                message = tcLevel == 0 ? "Antipatinage coupé" : $"Antipatinage {tcLevel}";
                break;
            case ControlActionKind.BrakeBiasForward or ControlActionKind.BrakeBiasRearward:
                if (_cockpit?.BrakeBias is not { } bias) return Announce("Répartition de freinage non réglable sur ce véhicule");
                float step = bias.StepPercent;
                float offset = (current.BrakeBiasOffsetPercent ?? 0f) + (kind == ControlActionKind.BrakeBiasForward ? step : -step);
                // Rounding to the step keeps repeated presses from drifting.
                offset = bias.Clamp(MathF.Round(offset / step) * step);
                updated = current with { BrakeBiasOffsetPercent = MathF.Abs(offset) < 1e-4f ? null : offset };
                message = $"Répartition {_defaultFrontBrakePercent + offset:0.0} % AV";
                break;
            case ControlActionKind.ThrottleShapeIncrease or ControlActionKind.ThrottleShapeDecrease:
                if (_cockpit?.ThrottleShape is not { } shape) return Announce("Cartographie de pédale non réglable sur ce véhicule");
                int throttleLevel = shape.Clamp((current.ThrottleLevel ?? shape.DefaultLevel) + (kind == ControlActionKind.ThrottleShapeIncrease ? 1 : -1));
                updated = current with { ThrottleLevel = throttleLevel == shape.DefaultLevel ? null : throttleLevel };
                message = $"Pédale THR {throttleLevel}";
                break;
            default:
                if (_cockpit?.EngineMaps is not { Length: > 1 } maps) return Announce("Cartographie moteur non réglable sur ce véhicule");
                int index = Math.Clamp(current.EngineMap ?? _cockpit.DefaultEngineMap, 0, maps.Length - 1);
                index = (index + (kind == ControlActionKind.EngineMapNext ? 1 : maps.Length - 1)) % maps.Length;
                updated = current with { EngineMap = index == _cockpit.DefaultEngineMap ? null : index };
                message = maps[index].Name.Length > 0 ? $"Cartographie {index + 1} · {maps[index].Name}" : $"Cartographie {index + 1}";
                break;
        }
        _library.Set(_vehicleId, updated.Normalized());
        MarkDirty();
        CockpitChanged?.Invoke(message);
        return Announce(message);
    }

    public void AdjustFov(float deltaDegrees) => SetInteriorFov(Current.InteriorFovDegrees + deltaDegrees);

    public void SetInteriorFov(float degrees)
    {
        if (_vehicleId.Length == 0) return;
        var settings = (Current with { InteriorFovDegrees = degrees }).Normalized();
        Commit(settings, $"FOV {settings.InteriorFovDegrees:0}°");
    }

    public void ResetFov()
    {
        if (_vehicleId.Length == 0) return;
        Commit(Current with { InteriorFovDegrees = VehicleUserSettings.DefaultInteriorFovDegrees },
            $"FOV {VehicleUserSettings.DefaultInteriorFovDegrees:0}°");
    }

    public void SetViewMotion(float percent)
    {
        if (_vehicleId.Length == 0) return;
        var settings = (Current with { ViewMotionPercent = percent }).Normalized();
        Commit(settings, $"Mouvements de vue {settings.ViewMotionPercent:0} %");
    }

    private static string MirrorLabel(MirrorId mirror) => mirror switch
    {
        MirrorId.Left => "gauche", MirrorId.Right => "droit", _ => "central"
    };

    /// <summary>Sets the turn of a mirror from its default aim (degrees of glass, bounded by <see cref="MirrorAdjustment.MaxDegrees"/>). The mode is unchanged.</summary>
    public void SetMirror(MirrorId mirror, float yawDegrees, float pitchDegrees)
    {
        if (_vehicleId.Length == 0) return;
        MirrorAdjustment adjustment = new MirrorAdjustment(yawDegrees, pitchDegrees).Clamped();
        VehicleUserSettings current = Current;
        Commit(mirror switch
        {
            MirrorId.Left => current with { MirrorLeft = adjustment },
            MirrorId.Right => current with { MirrorRight = adjustment },
            _ => current with { MirrorCenter = adjustment }
        }, $"Rétroviseur {MirrorLabel(mirror)}  {adjustment.YawDegrees:+0.0;-0.0;0.0}° / {adjustment.PitchDegrees:+0.0;-0.0;0.0}°");
    }

    /// <summary>Switches a mirror between its default aim (false) and the user's turn (true); the stored turn is kept either way.</summary>
    public void SetMirrorCustom(MirrorId mirror, bool custom)
    {
        if (_vehicleId.Length == 0) return;
        VehicleUserSettings current = Current;
        Commit(mirror switch
        {
            MirrorId.Left => current with { MirrorLeftCustom = custom },
            MirrorId.Right => current with { MirrorRightCustom = custom },
            _ => current with { MirrorCenterCustom = custom }
        }, $"Rétroviseur {MirrorLabel(mirror)}  {(custom ? "réglé" : "par défaut")}");
    }

    /// <summary>The three mirrors back to their default aim, with their turns at zero.</summary>
    public void ResetMirrors() => Commit(Current with
    {
        MirrorLeft = default, MirrorRight = default, MirrorCenter = default,
        MirrorLeftCustom = false, MirrorRightCustom = false, MirrorCenterCustom = false
    }, "Rétroviseurs réinitialisés");

    public void AdjustSeat(ControlActionKind kind)
    {
        if (_vehicleId.Length == 0) return;
        VehicleUserSettings current = Current;
        SeatAdjustment seat = current.Seat;
        string message;
        switch (kind)
        {
            case ControlActionKind.SeatForward or ControlActionKind.SeatBackward:
                seat = seat with { ForwardMeters = seat.ForwardMeters
                    + (kind == ControlActionKind.SeatForward ? 1 : -1) * SeatAdjustment.ForwardStepMeters };
                seat = seat.Clamped();
                message = $"Siège  {seat.ForwardMeters * 100f:+0.0;-0.0;0.0} cm";
                break;
            case ControlActionKind.SeatUp or ControlActionKind.SeatDown:
                seat = seat with { UpMeters = seat.UpMeters
                    + (kind == ControlActionKind.SeatUp ? 1 : -1) * SeatAdjustment.UpStepMeters };
                seat = seat.Clamped();
                message = $"Hauteur  {seat.UpMeters * 100f:+0.0;-0.0;0.0} cm";
                break;
            case ControlActionKind.SeatPitchUp or ControlActionKind.SeatPitchDown:
                seat = seat with { PitchDegrees = seat.PitchDegrees
                    + (kind == ControlActionKind.SeatPitchUp ? 1 : -1) * SeatAdjustment.PitchStepDegrees };
                seat = seat.Clamped();
                message = $"Regard  {seat.PitchDegrees:+0.0;-0.0;0.0}°";
                break;
            default:
                seat = default;
                message = "Siège réinitialisé";
                break;
        }
        // Rounding keeps repeated half-centimetre steps from drifting away from zero.
        seat = new(MathF.Round(seat.ForwardMeters, 4), MathF.Round(seat.UpMeters, 4), MathF.Round(seat.PitchDegrees, 3));
        Commit(current with { Seat = seat }, message);
    }

    /// <summary>Resets the current vehicle's seat offset, used by the options screen.</summary>
    public void ResetSeat() => AdjustSeat(ControlActionKind.SeatReset);

    private void Commit(VehicleUserSettings settings, string message)
    {
        _library.Set(_vehicleId, settings);
        MarkDirty();
        CameraSettingsChanged?.Invoke();
        CameraFeedback?.Invoke(message);
    }

    private void MarkDirty()
    {
        _dirty = true;
        _saveRemaining = SaveDelaySeconds;
    }

    /// <summary>Writes pending changes now.</summary>
    public void Flush()
    {
        if (!_dirty) return;
        _dirty = false;
        try
        {
            _store.Save(_library);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            _reportProblem($"Réglage du véhicule non sauvegardé. {ex.Message}");
        }
    }
}
