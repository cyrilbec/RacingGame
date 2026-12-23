using RacingGame.Frontend;
using RacingGame.Frontend.Settings;
using RacingGame.Physics.Contracts;

namespace RacingGame.Host.Presentation;

/// <summary>
/// Ressenti de la vue d'une image : volant virtuel, regard vers le virage, stabilisation de l'horizon, suivi de tête. Lit les réglages de
/// <see cref="ViewFeelSession"/> (partagés avec le catalogue d'options), calcule et fixe les valeurs de <see cref="CameraRig"/>. Les deux
/// clients ne reçoivent que la pose de caméra et l'angle du volant déjà calculés. Aucune allocation par image.
/// </summary>
internal sealed class ViewFeelDriver
{
    private readonly ViewFeelDynamics _dynamics = new();
    private readonly HeadTrackingFilter _head = new();
    private ViewFeelSettings _settings = ViewFeelSettings.Default;
    private long _revision = -1;

    public ViewFeelSettings Settings => _settings;

    /// <summary>Relit les réglages quand ils ont changé et tient le récepteur OpenTrack à jour.</summary>
    public void Sync(ControlsService? controls, Action<string>? warn)
    {
        if (controls is null) return;
        ViewFeelSession session = controls.ViewFeel;
        session.SyncReceiver(warn);
        if (session.Revision == _revision) return;
        _revision = session.Revision;
        _settings = session.Current;
    }

    /// <summary>Un nouvel essai remet le regard à zéro ; le suivi de tête reste (il suit l'utilisateur, pas la voiture).</summary>
    public void ResetAttempt() => _dynamics.Reset();

    /// <summary>
    /// Angle du volant et des mains à afficher : la dernière lecture du volant physique si l'option est active, le volant est réel
    /// (analogique) et la lecture fraîche ; jamais en rejeu ; sinon l'angle publié par la physique.
    /// </summary>
    public float DisplayedWheel(ControlsService? controls, float physicsAngleRad, float lockRad, double delta, bool replay) =>
        _settings.LiveWheel && !replay && controls is not null
            ? controls.DisplayedWheelAngle(physicsAngleRad, lockRad, (float)delta)
            : physicsAngleRad;

    /// <summary>Fixe, avant <see cref="CameraRig.Update"/>, le regard vers le virage, l'horizon et la pose de tête suivie.</summary>
    public void Apply(CameraRig camera, ControlsService? controls, double delta, in VehicleState state, float steeringWheelAngleRad,
        in VehicleSpecs specs)
    {
        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        float roadWheel = specs.SteeringRatio > 0f ? steeringWheelAngleRad / specs.SteeringRatio : 0f;
        _dynamics.Step(dt, _settings.LookAheadPercent, _settings.HorizonStabilizationPercent, state.AngularVelocityRadPerSec.Z,
            state.LinearVelocityMps.Length(), roadWheel, specs.WheelbaseMeters, state.Orientation);
        camera.ViewFeelYawLeftRad = _dynamics.LookAheadYawRad;
        camera.ViewFeelPitchDownRad = _dynamics.HorizonPitchDownRad;
        camera.ViewFeelRollLeftRad = _dynamics.HorizonRollLeftRad;

        ViewFeelSession? session = controls?.ViewFeel;
        if (session is not null && session.TakeRecenter()) _head.Recenter();
        HeadPoseSample sample = default;
        bool has = session?.Receiver is { } receiver && receiver.TryGetLatest(out sample);
        _head.Update(dt, has, in sample, has ? session!.Receiver!.AgeSeconds() : double.MaxValue,
            _settings.HeadTrackingInvertYaw, _settings.HeadTrackingInvertPitch, _settings.HeadTrackingInvertRoll);
        camera.TrackedHeadOffsetIso = _head.OffsetIso;
        camera.TrackedHeadYawLeftRad = _head.YawLeftRad;
        camera.TrackedHeadPitchDownRad = _head.PitchDownRad;
        camera.TrackedHeadRollLeftRad = _head.RollLeftRad;
    }
}
