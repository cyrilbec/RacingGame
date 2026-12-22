namespace RacingGame.Host.Telemetry;

/// <summary>
/// Disposition à octets fixes du paquet de télémétrie sortante, version 1 : little-endian, sans remplissage caché, mêmes octets en mémoire
/// partagée et en UDP. Chaque constante est un décalage en octets depuis le début du paquet. Toute modification de la disposition change
/// <see cref="Version"/> ; le détail octet par octet est dans <c>docs/telemetrie-sortante.md</c>. Ce n'est la disposition d'aucun autre jeu.
/// </summary>
public static class TelemetryLayout
{
    /// <summary>Octets « RGTM » lus en little-endian.</summary>
    public const uint Magic = 0x4D544752u;
    public const uint Version = 1;
    public const int Size = 600;
    /// <summary>Taille de la zone de mémoire partagée (une page) ; les octets au-delà de <see cref="Size"/> sont nuls.</summary>
    public const int SharedMemoryCapacity = 4096;
    public const string SharedMemoryName = "Local\\RacingGame.Telemetry.V1";

    // En-tête.
    public const int OffMagic = 0, OffVersion = 4, OffSize = 8, OffSequenceStart = 12, OffRateHz = 16, OffFlags = 20;
    public const int OffSimulationTime = 24, OffTick = 32, OffAttempt = 40;
    // Voiture.
    public const int OffSpeed = 48, OffRpm = 52, OffGear = 56, OffThrottle = 60, OffBrake = 64, OffClutch = 68, OffSteeringAngle = 72, OffSteeringTorque = 76;
    public const int OffBoost = 80, OffFuel = 84, OffWaterTemp = 88, OffOilTemp = 92, OffEngineTorque = 96;
    // Caisse (repère ISO 8855 : avant, gauche, haut).
    public const int OffAcceleration = 100, OffAngularVelocity = 112, OffAttitude = 124, OffVelocityBody = 136, OffPosition = 148;
    // Roues : quatre blocs de WheelStride octets (avant gauche, avant droit, arrière gauche, arrière droit).
    public const int OffWheels = 160, WheelStride = 64;
    public const int WheelCompression = 0, WheelSuspensionSpeed = 4, WheelLoad = 8, WheelSlipRatio = 12, WheelSlipAngle = 16, WheelSaturation = 20;
    public const int WheelTireTemp = 24, WheelTirePressure = 28, WheelTireWear = 32, WheelBrakeTemp = 36, WheelSpin = 40, WheelSlideSpeed = 44;
    public const int WheelLateralForce = 48, WheelLongitudinalForce = 52, WheelSurface = 56, WheelFlags = 60;
    // Aides et aéro.
    public const int OffAbsPressure = 416, OffTractionFraction = 432, OffAirSpeed = 436, OffDynamicPressure = 440;
    public const int OffFrontDownforce = 444, OffRearDownforce = 448, OffDrag = 452, OffAeroBeta = 456;
    // Chronos.
    public const int OffLapsCompleted = 460, OffTotalLaps = 464, OffLapProgress = 468, OffStageElapsed = 472, OffStageBest = 480, OffLapDelta = 488, OffRaceState = 492;
    // Canal tactile : huit niveaux de 0 à 1.
    public const int OffHaptic = 496;
    // Identification et fin.
    public const int OffVehicleId = 528, OffStageId = 560, IdLength = 32, OffReserved = 592, OffSequenceEnd = 596;

    // Bits de OffFlags.
    public const uint FlagOnTrack = 1u << 0, FlagPaused = 1u << 1, FlagEngineRunning = 1u << 2, FlagRevLimiter = 1u << 3,
        FlagAbsActive = 1u << 4, FlagTractionControlActive = 1u << 5, FlagPitLimiter = 1u << 6, FlagStageRunning = 1u << 7,
        FlagStageFinished = 1u << 8, FlagLapDeltaValid = 1u << 9, FlagNoDiagnostics = 1u << 10, FlagRaceActive = 1u << 11,
        FlagHapticValid = 1u << 12;

    // Bit de WheelFlags.
    public const uint WheelFlagContact = 1u << 0;
}
