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
/// Jumelle de <c>CameraAnchors</c> (<c>Hood</c>, <c>Interior</c>, <c>Rear</c>) complétée par ce que le client lit sur le modèle : centres
/// des rétroviseurs (les deux ou aucun), déplacement et angles de la tête. Tout en ISO (m, radians).
/// </summary>
/// <summary>
/// Volumes de contact de la peluche du rétroviseur, mesurés par le client sur les maillages du modèle (m, repère du modèle +X droite, +Y haut, +Z arrière, comme FrameView.Keychain) :
/// boîte du rétroviseur central et plan de la vitre (point et normale sortante), relatifs au pivot de la ficelle. L'hôte en déduit l'écrasement
/// publié dans <c>FrameView.Keychain</c>.
/// </summary>
public readonly record struct KeychainContactsCommand(Vector3? BoxMin, Vector3? BoxMax, Vector3? GlassPoint, Vector3? GlassNormal);

public readonly record struct AnchorsCommand(Vector3 Hood, Vector3? Interior, Vector3 Rear, Vector3? SideMirrorLeft = null,
    Vector3? SideMirrorRight = null, Vector3 HeadOffset = default, float HeadPitchDownRad = 0f, float HeadRollLeftRad = 0f,
    KeychainContactsCommand? KeychainContacts = null);

public enum ReplayCommandKind { TogglePause = 0, SpeedUp = 1, SpeedDown = 2, SetSpeed = 3, Restart = 4 }

/// <summary>Commande du rejeu : pause, vitesse (cran à cran ou index de <c>ReplayDirector.Speeds</c> dans <see cref="Value"/>), redémarrage.</summary>
public readonly record struct ReplayCommand(ReplayCommandKind Kind, float Value = 0f);

/// <summary>
/// Entrées ponctuelles du client vers l'hôte : façade mince sur <see cref="GameHost"/>, sans règle ni copie de
/// logique. Appels depuis le thread du moteur uniquement ; aucune allocation.
/// </summary>
public sealed class HostCommands
{
    private readonly GameHost _host;
    private CameraView _cameraState;

    internal HostCommands(GameHost host) => _host = host;

    public void Send(HostAction action) => _host.SendAction(action);

    /// <summary>Le HUD de télémétrie FFB est affiché : l'hôte remplit <see cref="HostBuffers.FfbTelemetry"/>.</summary>
    public void SetTelemetryVisible(bool visible) => _host.TelemetryVisible = visible;

    public void SetFocused(bool focused) => _host.SetFocused(focused);

    public void NotifyKey(int physicalKeyCode, long timestamp) => _host.NotifyKeyPress(physicalKeyCode, timestamp);

    /// <summary>Vrai pendant un glisser de la caméra libre (le client capture la souris).</summary>
    public bool FreeCameraDragging => _host.FreeCameraDragging;

    public void SetFreeCamera(in FreeCameraCommand command) => _host.ApplyFreeCamera(in command);

    public void SetViewer(in ViewerCommand command) => _host.SetViewerPose(new ViewerPose(command.Position, command.Forward, command.Up));

    public void SetAnchors(in AnchorsCommand command) => _host.ApplyAnchors(in command);

    /// <summary>Volumes de contact de la peluche mesurés par le client (voir <see cref="KeychainContactsCommand"/>) ; reconstruit le pendule.</summary>
    public void SetKeychainContacts(in KeychainContactsCommand command) => _host.ApplyKeychainContacts(in command);

    /// <summary>
    /// Boîte englobante de la caisse, ISO en mètres dans le repère de la voiture (comme <see cref="SetAnchors"/>) : l'hôte en déduit les
    /// positions capot et arrière (règles de <c>VehicleView</c>) et la hauteur des plans de télévision du rejeu. Elle remplace
    /// <see cref="AnchorsCommand.Hood"/> et <see cref="AnchorsCommand.Rear"/> dès qu'elle est envoyée.
    /// </summary>
    public void SetBodyBounds(Vector3 minMeters, Vector3 maxMeters)
    {
        if (!IsFinite(minMeters) || !IsFinite(maxMeters)) throw new ArgumentException("boîte englobante non finie.");
        _host.ApplyBodyBounds(minMeters, maxMeters);
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    /// <summary>
    /// Pare-brise lu sur le modèle : dès l'image suivante l'hôte fait tourner son eau et publie <see cref="HostBuffers.Windscreen"/>
    /// (repartie à sec à chaque appel). Géométrie invalide : <see cref="ArgumentException"/>, rien ne change.
    /// </summary>
    public void SetWindscreen(WindscreenFrame frame) => _host.ApplyWindscreen(frame);

    public void Replay(in ReplayCommand command) => _host.ApplyReplay(in command);

    public void SetTimeScale(float scale) => _host.SetTimeScale(scale);

    /// <summary>
    /// État de la caméra après la dernière opération (vérification : sans <c>Tick</c> entre deux appels, <see cref="FrameView.Camera"/>
    /// n'est pas rafraîchi). Sans <see cref="CameraView.Pose"/> ni <see cref="CameraView.FovDegrees"/>.
    /// </summary>
    public CameraView CameraState
    {
        get
        {
            _host.FillCameraState(ref _cameraState);
            return _cameraState;
        }
    }

    /// <summary>Vérification : pose de la caméra libre pour une pose de caisse en repère moteur ; remplit <see cref="CameraView.Pose"/> et le FOV.</summary>
    public CameraView PresentFree(Vector3 carPosition, Quaternion carRotation, double delta) => _host.PresentFree(carPosition, carRotation, delta);

    /// <summary>Hauteur de la piste sous une position en repère moteur (vérification) ; NaN sans échantillon.</summary>
    public float GroundHeight(Vector3 position) => _host.GroundHeightAt(position);
}
