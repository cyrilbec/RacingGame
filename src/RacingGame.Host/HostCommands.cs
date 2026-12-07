using System.Numerics;

namespace RacingGame.Host;

/// <summary>
/// Entrées ponctuelles du client vers l'hôte : façade mince sur <see cref="GameHost"/>, sans règle ni copie de
/// logique. Appels depuis le thread du moteur uniquement ; aucune allocation.
/// </summary>
public sealed class HostCommands : IHostCommands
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
