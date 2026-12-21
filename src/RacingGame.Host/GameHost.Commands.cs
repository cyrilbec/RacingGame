using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Physics.Track;
using RacingGame.Host.Features;

namespace RacingGame.Host;

// Entrées ponctuelles du client : les méthodes de HostCommands s'appuient sur celles-ci, sans règle propre.
public sealed partial class GameHost
{
    /// <summary>Entrées continues de la caméra libre retenues pour la prochaine image (lecture de vérification).</summary>
    internal FreeCameraInput FreeInput => _freeInput;

    /// <summary>Dernière pose de la caméra affichée fournie par le client, s'il y en a une (lecture de vérification).</summary>
    internal ViewerPose? Viewer => _hasViewerPose ? _viewerPose : null;

    /// <summary>Vitesse de la boucle temps réel (1 sans boucle), lecture de vérification.</summary>
    internal double LoopTimeScale => _loop?.TimeScale ?? 1d;

    internal void ApplyFreeCamera(in FreeCameraCommand command)
    {
        CameraRig camera = _camera;
        switch (command.Op)
        {
            case FreeCameraOp.None: _freeInput = new FreeCameraInput(command.Fly, command.FlyAxes, command.Fast, command.Slow); break;
            case FreeCameraOp.ToggleView: camera.ToggleView(); break;
            case FreeCameraOp.ToggleFree: camera.ToggleFreeCamera(); break;
            case FreeCameraOp.ToggleMode: camera.FreeToggleMode(); break;
            case FreeCameraOp.ToggleCarFrame: camera.FreeToggleCarFrame(); break;
            case FreeCameraOp.Reset: camera.ResetFreeCamera(); break;
            case FreeCameraOp.Look: camera.FreeLook(command.A, command.B); break;
            case FreeCameraOp.Pan: camera.FreePan(command.A, command.B); break;
            case FreeCameraOp.Zoom: camera.FreeZoom(command.A); break;
            case FreeCameraOp.AdjustFov: camera.FreeAdjustFov(command.A); break;
            case FreeCameraOp.AdjustFlySpeed: camera.FreeAdjustFlySpeed(command.A); break;
            case FreeCameraOp.AddAngles: camera.FreeAddAngles(command.A, command.B); break;
            case FreeCameraOp.Fly: camera.FreeFly(command.FlyAxes, command.Fast, command.Slow, command.A); break;
            case FreeCameraOp.Snap: camera.FreeSnap(); break;
            case FreeCameraOp.SetMode: camera.FreeSetMode(command.A != 0f); break;
            case FreeCameraOp.InteriorFov: camera.InteriorFovDegrees = command.A; break;
            case FreeCameraOp.HoodFov: camera.HoodFovDegrees = command.A; break;
        }
    }

    internal void ApplyAnchors(in AnchorsCommand command)
    {
        Anchors = _bodyAnchors is { } body ? new CameraAnchors(body.Hood, command.Interior, body.Rear) : new CameraAnchors(command.Hood, command.Interior, command.Rear);
        _camera.SideMirrorsIso = command.SideMirrorLeft is { } left && command.SideMirrorRight is { } right ? (left, right) : null;
        _camera.HeadOffsetIso = command.HeadOffset;
        _camera.HeadPitchDownRadians = command.HeadPitchDownRad;
        _camera.HeadRollLeftRadians = command.HeadRollLeftRad;
        if (command.KeychainContacts is { } contacts) Feature<DriverPublisher>()?.SetContacts(contacts);
    }

    internal void ApplyKeychainContacts(in KeychainContactsCommand command) => Feature<DriverPublisher>()?.SetContacts(command);

    /// <summary>Capot et arrière déduits de la boîte de la caisse (ISO, m, repère de la voiture) par <see cref="CameraAnchorRules"/>.</summary>
    internal void ApplyBodyBounds(Vector3 min, Vector3 max)
    {
        var s = _specs;
        (Vector3 hood, Vector3 rear) = CameraAnchorRules.Compute(s.FrontAxleOffsetMeters, s.WheelbaseMeters, s.WheelRadiusMeters, s.CenterOfMassHeightMeters,
            StaticSagMeters, s.CenterOfMassLateralOffsetMeters, min, max);
        _bodyAnchors = (hood, rear);
        _bodyAnchorsView = new BodyAnchorsView { Hood = _coordinates.Position(hood), Rear = _coordinates.Position(rear), Valid = 1 };
        Anchors = new CameraAnchors(hood, Anchors.Interior, rear);
        Feature<CameraFeature>()?.Director.SetCarHeight(max.Z - min.Z);
    }

    internal void ApplyWindscreen(WindscreenFrame frame)
    {
        WindscreenBuffer windscreen = new(frame, Info.Vehicle.Visual.Wipers);
        if (Feature<WindscreenFeature>() is { } feature) feature.Buffer = windscreen;
        _buffers.Windscreen = windscreen;
    }

    internal void ApplyReplay(in ReplayCommand command)
    {
        if (_replayDirector is not { } director) return;
        switch (command.Kind)
        {
            case ReplayCommandKind.TogglePause: director.TogglePause(); break;
            case ReplayCommandKind.SpeedUp: director.SpeedUp(); break;
            case ReplayCommandKind.SpeedDown: director.SpeedDown(); break;
            case ReplayCommandKind.SetSpeed: director.SetSpeed((int)command.Value); break;
            case ReplayCommandKind.Restart: director.Restart(); break;
        }
    }

    internal void SetTimeScale(float scale)
    {
        // Partie rejointe : la vitesse de la boucle est celle de l'horloge du serveur, rien d'autre n'y touche.
        if (_clockRate is null && _loop is { } loop) loop.TimeScale = scale;
    }

    internal void FillCameraState(ref CameraView state) => FrameViewBuilder.FillCamera(_camera, _coordinates, ref state);

    internal CameraView PresentFree(Vector3 carPosition, Quaternion carRotation, double delta)
    {
        CameraPose pose = _camera.PresentFree(_coordinates.ToIsoPosition(carPosition), _coordinates.ToIsoRotation(carRotation), delta);
        CameraView view = default;
        FillCameraState(ref view);
        view.Pose.Position = _coordinates.Position(pose.PositionIso);
        view.Pose.Rotation = _coordinates.Rotation(pose.RotationIso);
        view.FovDegrees = pose.FovDegrees;
        return view;
    }

    internal float GroundHeightAt(Vector3 position) =>
        Terrain.TryQuery(_coordinates.ToIsoPosition(position), out TrackSurfaceSample sample) ? sample.HeightMeters : float.NaN;
}
