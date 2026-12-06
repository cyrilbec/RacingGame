using System.Numerics;

namespace RacingGame.Host;

public enum HostLogLevel : byte { Info = 0, Warning = 1, Error = 2 }

/// <summary>Actions du moteur vers l'hôte (0 à 2, 5, 6, 9 à 13) ; 3, 4, 7 et 8 sortent par <see cref="HostEvents.TryDequeueEvent"/>.</summary>
public enum HostAction : int
{
    ResetAttempt = 0,
    NextCameraView = 1,
    ToggleFreeCamera = 2,
    ToggleTelemetryPanel = 3,
    ToggleFfbPanel = 4,
    ToggleSuspensionHub = 5,
    ToggleInputHud = 6,
    DashboardPageNext = 7,
    DashboardPagePrevious = 8,
    BeginEditing = 9,
    EndEditing = 10,
    ReplayTogglePause = 11,
    ReplaySpeedUp = 12,
    ReplaySpeedDown = 13,
}

/// <summary>Pose de la caméra réellement affichée par le moteur, en repère moteur : sert d'écouteur audio à l'image suivante.</summary>
public readonly record struct ViewerPose(Vector3 Position, Vector3 Forward, Vector3 Up);

/// <summary>Points d'ancrage des caméras dans le repère de la caisse (ISO, m) ; le moteur les lit sur le modèle visuel.</summary>
public readonly record struct CameraAnchors(Vector3 Hood, Vector3? Interior, Vector3 Rear)
{
    /// <summary>Valeurs de repli tant que le moteur n'a pas fourni celles du modèle : capot, pas d'habitacle, arrière.</summary>
    public static CameraAnchors Default { get; } = new(new Vector3(0.6f, 0f, 1.2f), null, new Vector3(-2.6f, 0f, 1.4f));
}

/// <summary>État du rejeu en cours (lecture, pause, fin, vitesse, avancement).</summary>
public readonly record struct ReplayStatus(bool UserPaused, bool Ended, double TimeScale, double SimulationSeconds,
    double DurationSeconds, int StepCount, long LatestTick, float StageProgress, bool AwaitingStart);

/// <summary>Backend audio composé par l'hôte.</summary>
public enum HostAudio { None = 0, Fmod = 1 }
