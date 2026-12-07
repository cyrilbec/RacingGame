namespace RacingGame.Host;

/// <summary>Événement de souris transmis par le client (Move : déplacement relatif en pixels ; Wheel : y = crans, positif vers le haut ; boutons : x, y ignorés).</summary>
public enum HostPointerEvent : byte { Move = 0, Wheel = 1, SecondaryDown = 2, SecondaryUp = 3, MiddleDown = 4, MiddleUp = 5 }

/// <summary>Pause décidée par l'hôte.</summary>
public enum HostPauseState : byte { Running = 0, Paused = 1, Resuming = 2, PausedInLauncher = 3 }

/// <summary>Un point de la télémétrie du retour de force (absent = NaN), champs de <c>ForceFeedbackTelemetry</c>.</summary>
public readonly record struct HostFfbPoint(long Timestamp, long Attempt, long Tick, float RawTorqueNm, float FilteredTorqueNm,
    float BeforeLimitNm, float ProcessedTorqueNm, float SentNormalized, float GlobalGain, float SampleAgeMs, float MeasuredTorqueNm,
    float SteeringSystemNm, float LateralNm, float VerticalNm, float LongitudinalNm, float WheelSpeedRadPerSecond, bool Saturated,
    byte Status, long MissedSamples);
