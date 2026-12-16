using RacingGame.Physics.Contracts;

namespace RacingGame.Controls;

/// <summary>
/// Per-vehicle cockpit and camera settings: ABS, TC, brake bias, engine map, throttle map, FOV, seat, mirrors.
/// Owns the stored values and their delayed save; <c>ControlsHost</c> only routes the actions to it.
/// </summary>
public sealed class VehicleSettingsSession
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
    public VehicleSettingsSession(Action<string> reportProblem) => _reportProblem = reportProblem;

    /// <summary>Raised when the active profile's interior FOV or the current seat offset changed.</summary>
    public event Action? CameraSettingsChanged;
    /// <summary>Short message describing an in-game camera or cockpit adjustment.</summary>
    public event Action<string>? CameraFeedback;
    /// <summary>Raised when an ABS, TC, brake bias or engine map action changed a stored cockpit setting.</summary>
    public event Action<string>? CockpitChanged;
    /// <summary>Raised when the effective steering weight may have changed: vehicle, cockpit, stored value or reload.</summary>
    public event Action? SteeringWeightChanged;

    /// <summary>Package id of the loaded vehicle. Its user settings (FOV, seat) are stored under it.</summary>
    public string VehicleId
    {
        get => _vehicleId;
        set
        {
            if (value == _vehicleId) return;
            Flush();
            _vehicleId = value ?? "";
            SteeringWeightChanged?.Invoke();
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
        SteeringWeightChanged?.Invoke();
    }

    /// <summary>Effective steering weight: the player's value for this vehicle, else the manifest default; null = the profile's value applies.</summary>
    public float? SteeringWeight => Current.SteeringWeight ?? _cockpit?.SteeringWeight;

    /// <summary>Selection sent to the solver: stored choices bounded by the vehicle's own limits.</summary>
    /// <remarks>Appelée à chaque image : recalculée seulement quand l'entrée stockée ou les limites du véhicule changent (sans allocation sinon).</remarks>
    public CockpitSelection Selection
    {
        get
        {
            VehicleUserSettings? stored = _library.Stored(_vehicleId);
            if (!_selectionKnown || !ReferenceEquals(stored, _selectionSource) || !ReferenceEquals(_cockpit, _selectionCockpit))
            {
                _selection = CockpitAdjustments.Selection(_cockpit, Current);
                _selectionSource = stored;
                _selectionCockpit = _cockpit;
                _selectionKnown = true;
            }
            return _selection;
        }
    }

    private CockpitSelection _selection;
    private VehicleUserSettings? _selectionSource;
    private CockpitSpecs? _selectionCockpit;
    private bool _selectionKnown;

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
        SteeringWeightChanged?.Invoke();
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
        return Commit(CockpitAdjustments.Adjust(_cockpit, Current, kind, _defaultFrontBrakePercent));
    }

    /// <summary>Sets the ABS level, as <see cref="AdjustCockpit"/> does for one step (same store, same announcement).</summary>
    public string? SetAbsLevel(int level) => _vehicleId.Length == 0 ? null : Commit(CockpitAdjustments.SetAbs(_cockpit, Current, level));

    public string? SetTcLevel(int level) => _vehicleId.Length == 0 ? null : Commit(CockpitAdjustments.SetTc(_cockpit, Current, level));

    public string? SetBrakeBiasOffset(float offsetPercent) =>
        _vehicleId.Length == 0 ? null : Commit(CockpitAdjustments.SetBrakeBias(_cockpit, Current, offsetPercent, _defaultFrontBrakePercent));

    public string? SetThrottleLevel(int level) => _vehicleId.Length == 0 ? null : Commit(CockpitAdjustments.SetThrottle(_cockpit, Current, level));

    public string? SetEngineMap(int index) => _vehicleId.Length == 0 ? null : Commit(CockpitAdjustments.SetEngineMap(_cockpit, Current, index));

    private string Commit(CockpitStep step)
    {
        if (!step.Changed) return Announce(step.Message);
        _library.Set(_vehicleId, step.Settings);
        MarkDirty();
        CockpitChanged?.Invoke(step.Message);
        return Announce(step.Message);
    }

    /// <summary>FOV capot quand le manifeste n'en donne pas : la base des pas de réglage et le retour après réinitialisation.</summary>
    public float DefaultHoodFovDegrees { get; set; } = VehicleUserSettings.DefaultHoodFovDegrees;

    /// <summary>Vrai quand la vue capot est active : les actions de FOV règlent alors le FOV capot, sinon le FOV intérieur.</summary>
    public Func<bool> HoodViewActive { get; set; } = () => false;

    public void AdjustFov(float deltaDegrees)
    {
        if (HoodViewActive()) SetHoodFov((Current.HoodFovDegrees ?? DefaultHoodFovDegrees) + deltaDegrees);
        else SetInteriorFov(Current.InteriorFovDegrees + deltaDegrees);
    }

    public void SetInteriorFov(float degrees)
    {
        if (_vehicleId.Length == 0) return;
        var settings = (Current with { InteriorFovDegrees = degrees }).Normalized();
        Commit(settings, $"FOV {settings.InteriorFovDegrees:0}°");
    }

    public void SetHoodFov(float degrees)
    {
        if (_vehicleId.Length == 0) return;
        var settings = (Current with { HoodFovDegrees = degrees }).Normalized();
        float shown = settings.HoodFovDegrees ?? DefaultHoodFovDegrees;
        Commit(settings, $"FOV capot {shown:0}°");
    }

    public void ResetFov()
    {
        if (_vehicleId.Length == 0) return;
        if (HoodViewActive())
        {
            // Sans valeur stockée, le FOV capot revient au défaut du manifeste.
            Commit(Current with { HoodFovDegrees = null }, $"FOV capot {DefaultHoodFovDegrees:0}°");
            return;
        }
        Commit(Current with { InteriorFovDegrees = VehicleUserSettings.DefaultInteriorFovDegrees },
            $"FOV {VehicleUserSettings.DefaultInteriorFovDegrees:0}°");
    }

    public void SetDamageMode(DamageMode mode)
    {
        if (_vehicleId.Length == 0) return;
        Commit((Current with { DamageMode = mode }).Normalized(), $"Dégâts : {mode}");
    }

    public void SetViewMotion(float percent)
    {
        if (_vehicleId.Length == 0) return;
        var settings = (Current with { ViewMotionPercent = percent }).Normalized();
        Commit(settings, $"Mouvements de vue {settings.ViewMotionPercent:0} %");
    }

    public void SetSteeringWeight(float weight)
    {
        if (_vehicleId.Length == 0) return;
        var settings = (Current with { SteeringWeight = weight }).Normalized();
        Commit(settings, $"Poids de la direction {settings.SteeringWeight:0.00}");
        SteeringWeightChanged?.Invoke();
    }

    /// <summary>Drops the player's value: the manifest default, then the profile's value, apply again.</summary>
    public void ResetSteeringWeight()
    {
        if (_vehicleId.Length == 0) return;
        Commit(Current with { SteeringWeight = null }, "Poids de la direction par défaut");
        SteeringWeightChanged?.Invoke();
    }

    /// <summary>Livery chosen for the current vehicle; null keeps the manifest default.</summary>
    public string? LiveryId => Current.LiveryId;

    /// <summary>Stores the livery of the current vehicle (<paramref name="id"/> null: the manifest default).</summary>
    public void SetLivery(string? id)
    {
        if (_vehicleId.Length == 0) return;
        Commit((Current with { LiveryId = id }).Normalized(), id is null ? "Livrée par défaut" : $"Livrée {id}");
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
        var (seat, message) = CockpitAdjustments.AdjustSeat(current.Seat, kind);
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
