using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>Valeurs identiques à <c>CameraView.ReplayShot</c>.</summary>
public enum ReplayShotKind { Tele = 1, Chase = 2, Onboard = 3, Ground = 4, Helicopter = 5, Wheel = 6 }

/// <summary>Poses des plans du montage. Squelette : poses par défaut.</summary>
public static class ReplayShotPoses
{
    public static CameraPose Post(in ReplayPost post, Vector3 car, float carHeightMeters) => default;
    public static CameraPose Helicopter(Vector3 car, float yawRad) => default;
    public static CameraPose Wheel(Vector3 car, Quaternion carRotation) => default;
}

/// <summary>Force verticale en m/s² : force spécifique de la caisse, 9,81 au repos.</summary>
public readonly record struct ReplayCarSample(double Seconds, float StationMeters, float VerticalForceMps2);

/// <summary><c>PostIndex</c> vaut -1 hors poste.</summary>
public readonly record struct ReplayCut(ReplayShotKind Shot, int PostIndex);

/// <summary>Montage automatique du rejeu. Squelette : ne choisit rien.</summary>
public sealed class ReplayEditor
{
    public ReplayEditor(ReplayTrack track, ReplayPost[] posts) { }
    public void Reset() { }
    public ReplayCut Update(in ReplayCarSample car) => default;
}
