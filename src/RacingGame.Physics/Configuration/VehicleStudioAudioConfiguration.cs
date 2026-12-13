using RacingGame.Physics.Presentation;

namespace RacingGame.Physics.Configuration;

/// <summary>When the audio layer adds exhaust pops (<c>audio.backfire</c>): on a lift-off or an upshift at high rpm.</summary>
public sealed class VehicleBackfireConfiguration
{
    /// <summary>Rpm, as a share of the redline, above which pops are possible.</summary>
    public float MinRpmFraction { get; set; } = .6f;
    /// <summary>Pedal position held before the lift-off or during the upshift.</summary>
    public float MinThrottle { get; set; } = .6f;
    public int Pops { get; set; } = 3;
    /// <summary>Mean time between two pops.</summary>
    public float IntervalSeconds { get; set; } = .09f;

    internal void Validate()
    {
        if (!(MinRpmFraction is >= 0f and <= 1f) || !(MinThrottle is >= .1f and <= 1f) || Pops is < 1 or > 12 ||
            !(IntervalSeconds is >= .02f and <= .5f))
            throw new InvalidDataException("audio.backfire values are outside their valid ranges.");
    }
}

/// <summary>FMOD Studio parameter names and bounds (<c>audio.studioParameters</c>); null fields keep the Porsche 992 GT3 R defaults.</summary>
public sealed class VehicleStudioParametersConfiguration
{
    /// <summary>Engine rpm parameter (engine events), default "rpms".</summary>
    public string? Rpm { get; init; }
    /// <summary>Engine load parameter (engine, transmission and backfire events), default "throttle".</summary>
    public string? Throttle { get; init; }
    /// <summary>One-shot state parameter (gear events), default "state".</summary>
    public string? State { get; init; }
    /// <summary>Wind event speed parameter, default "speed".</summary>
    public string? WindSpeed { get; init; }
    /// <summary>Transmission event speed parameter, default "drivetrain_speed".</summary>
    public string? DrivetrainSpeed { get; init; }
    /// <summary>Wind event air-pressure parameter (set to 1, sea level), default "air_pressure".</summary>
    public string? AirPressure { get; init; }
    /// <summary>Limiter event parameter, default "decay".</summary>
    public string? Decay { get; init; }
    /// <summary>Rain intensity parameter (0 to 1), default "rain_intensity".</summary>
    public string? RainIntensity { get; init; }
    /// <summary>Tyre spray parameter (0 to 1), default "tire_spray".</summary>
    public string? TireSpray { get; init; }
    /// <summary>Upper bound of the exterior engine rpm parameter in rpm, default 20000.</summary>
    public float? EngineExtMaxRpm { get; init; }
    /// <summary>Upper bound of the interior engine rpm parameter in rpm, default 15000.</summary>
    public float? EngineIntMaxRpm { get; init; }
    /// <summary>Upper bound of the transmission speed parameter in km/h, default 350.</summary>
    public float? TransmissionMaxKmh { get; init; }
    /// <summary>Upper bound of the wind speed parameter in km/h, default 500.</summary>
    public float? WindMaxKmh { get; init; }
    /// <summary>Factor applied to the simulated rpm before the engine bounds, in (0, 2], default 1: maps the vehicle's rpm range onto the range the bank was recorded over.</summary>
    public float? EngineRpmScale { get; init; }
    /// <summary>Boost above atmosphere (bar) sent as 1 to the turbo event, default 1.</summary>
    public float? TurboFullBoostBar { get; init; }
    /// <summary>Damper speed (m/s) sent as 1 to the bodywork event, default 0.5.</summary>
    public float? SuspensionFullSpeedMps { get; init; }
    /// <summary>Gear event state of an upshift, default 1.</summary>
    public float? GearUpState { get; init; }
    /// <summary>Gear event state of a downshift, default 0.</summary>
    public float? GearDownState { get; init; }

    internal void Validate()
    {
        foreach (float? state in new[] { GearUpState, GearDownState })
            if (state is { } s && !(s >= 0f && s <= 1f))
                throw new InvalidDataException("audio.studioParameters gear states must lie in [0, 1].");
        foreach (string? name in new[] { Rpm, Throttle, State, WindSpeed, DrivetrainSpeed, AirPressure, Decay, RainIntensity, TireSpray })
            if (name is not null && string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException("audio.studioParameters names must not be empty.");
        foreach (float? max in new[] { EngineExtMaxRpm, EngineIntMaxRpm, TransmissionMaxKmh, WindMaxKmh, TurboFullBoostBar, SuspensionFullSpeedMps })
            if (max is { } v && (!float.IsFinite(v) || v <= 0f))
                throw new InvalidDataException("audio.studioParameters bounds must be positive and finite.");
        if (EngineRpmScale is { } scale && !(scale > 0f && scale <= 2f))
            throw new InvalidDataException("audio.studioParameters.engineRpmScale must lie in (0, 2].");
    }
}
