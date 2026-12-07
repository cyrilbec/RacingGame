using System.Numerics;

namespace RacingGame.Host;

/// <summary>
/// Opération ponctuelle sur la caméra de l'hôte (un appel de <see cref="HostCommands.SetFreeCamera"/> par opération) : cycle des vues,
/// caméra libre (souris, vol, angles) et FOV intérieur. <see cref="None"/> : l'appel ne porte que les entrées continues de l'image.
/// </summary>
public enum FreeCameraOp
{
    None = 0,
    ToggleView = 1,
    ToggleFree = 2,
    ToggleMode = 3,
    ToggleCarFrame = 4,
    Reset = 5,
    Look = 6,
    Pan = 7,
    Zoom = 8,
    AdjustFov = 9,
    AdjustFlySpeed = 10,
    AddAngles = 11,
    Fly = 12,
    Snap = 13,
    SetMode = 14,
    InteriorFov = 15,
    HoodFov = 16,
}

/// <summary>
/// Jumelle de <c>FreeCameraInput</c> (<c>Fly</c>, <c>FlyAxes</c>, <c>Fast</c>, <c>Slow</c> : entrées continues, mémorisées pour
/// l'image suivante quand <see cref="Op"/> vaut <see cref="FreeCameraOp.None"/>) ; <see cref="Op"/>, <see cref="A"/> et <see cref="B"/>
/// portent une opération ponctuelle (souris : A et B en pixels ; molette : A en crans ; angles : lacet et tangage en radians ; mode :
/// A non nul = vol ; FOV intérieur ou capot : A en degrés ; vol de vérification : FlyAxes, A en secondes), sans toucher aux entrées continues.
/// </summary>
public readonly record struct FreeCameraCommand(bool Fly = false, Vector3 FlyAxes = default, bool Fast = false, bool Slow = false,
    FreeCameraOp Op = FreeCameraOp.None, float A = 0f, float B = 0f);

/// <summary>Jumelle de <c>ViewerPose</c> : pose de la caméra réellement affichée, en repère moteur.</summary>
public readonly record struct ViewerCommand(Vector3 Position, Vector3 Forward, Vector3 Up);

/// <summary>
/// Volumes de contact de la peluche du rétroviseur, mesurés par le client sur les maillages du modèle (m, repère du modèle +X droite, +Y haut, +Z arrière, comme FrameView.Keychain) :
/// boîte du rétroviseur central et plan de la vitre (point et normale sortante), relatifs au pivot de la ficelle. L'hôte en déduit l'écrasement
/// publié dans <c>FrameView.Keychain</c>. <c>LoopToCenterMeters</c> : distance de la boucle au centre mesurée sur la peluche (m).
/// </summary>
public readonly record struct KeychainContactsCommand(Vector3? BoxMin, Vector3? BoxMax, Vector3? GlassPoint, Vector3? GlassNormal,
    float LoopToCenterMeters = 0f);

/// <summary>
/// Jumelle de <c>CameraAnchors</c> (<c>Hood</c>, <c>Interior</c>, <c>Rear</c>) complétée par ce que le client lit sur le modèle : centres
/// des rétroviseurs (les deux ou aucun), déplacement et angles de la tête. Tout en ISO (m, radians).
/// </summary>
public readonly record struct AnchorsCommand(Vector3 Hood, Vector3? Interior, Vector3 Rear, Vector3? SideMirrorLeft = null,
    Vector3? SideMirrorRight = null, Vector3 HeadOffset = default, float HeadPitchDownRad = 0f, float HeadRollLeftRad = 0f,
    KeychainContactsCommand? KeychainContacts = null);

public enum ReplayCommandKind { TogglePause = 0, SpeedUp = 1, SpeedDown = 2, SetSpeed = 3, Restart = 4 }

/// <summary>Commande du rejeu : pause, vitesse (cran à cran ou index de <c>ReplayDirector.Speeds</c> dans <see cref="Value"/>), redémarrage.</summary>
public readonly record struct ReplayCommand(ReplayCommandKind Kind, float Value = 0f);
