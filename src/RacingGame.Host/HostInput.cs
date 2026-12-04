namespace RacingGame.Host;

/// <summary>Événement de souris transmis par le client (Move : déplacement relatif en pixels ; Wheel : y = crans, positif vers le haut ; boutons : x, y ignorés).</summary>
public enum HostPointerEvent : byte { Move = 0, Wheel = 1, SecondaryDown = 2, SecondaryUp = 3, MiddleDown = 4, MiddleUp = 5 }

/// <summary>Pause décidée par l'hôte (le plan 43 ajoute PausedInLauncher = 3).</summary>
public enum HostPauseState : byte { Running = 0, Paused = 1, Resuming = 2 }

/// <summary>Périphériques simulés pilotables par une vérification (fixtures : base, rim, pedals, handbrake, shifter).</summary>
public sealed class HostSimulatedControls
{
    internal HostSimulatedControls() { }

    public void SetConnected(string fixture, bool connected) => throw new NotImplementedException();
    public void SetAxis(string fixture, int code, float value) => throw new NotImplementedException();
    public void SetButton(string fixture, int code, bool down) => throw new NotImplementedException();
}

/// <summary>Un point de la télémétrie du retour de force (absent = NaN), champs de <c>ForceFeedbackTelemetry</c>.</summary>
public readonly record struct HostFfbPoint(long Timestamp, long Attempt, long Tick, float RawTorqueNm, float FilteredTorqueNm,
    float BeforeLimitNm, float ProcessedTorqueNm, float SentNormalized, float GlobalGain, float SampleAgeMs, float MeasuredTorqueNm,
    float SteeringSystemNm, float LateralNm, float VerticalNm, float LongitudinalNm, float WheelSpeedRadPerSecond, bool Saturated,
    byte Status, long MissedSamples);
