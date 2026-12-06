using System.Numerics;
using RacingGame.Controls;
using RacingGame.Frontend;
using RacingGame.Physics.Configuration;

namespace RacingGame.Host;

/// <summary>
/// Plan 71 : mouvement du pilote, réglages de vue et de rétroviseurs, état de la peluche. Transcription du client Godot
/// (<c>VehicleDriverMotion</c>, <c>VehicleKeychain</c>) : le corps et la peluche suivent la force spécifique du modèle au pas d'image,
/// torse et tête sont multipliés par <c>ViewMotionPercent</c> / 100, la peluche ne l'est pas (objet physique). La peluche est simulée sans
/// volumes de contact (pare-brise, rétroviseur) : l'hôte ne connaît pas la géométrie du modèle. Aucune allocation.
/// </summary>
internal sealed class DriverPublisher
{
    private static readonly EngineCoordinates ModelAxes = new(EngineAxes.Godot);

    private readonly Presentation.DriverBodyDynamics _body = new();
    private Presentation.KeychainPendulumDynamics? _keychain;
    private Presentation.KeychainPendulumSettings? _keychainSettings;

    public DriverPublisher(VehicleKeychainConfiguration? keychain)
    {
        if (keychain is not { Enabled: true, Model: not null }) return;
        // Mêmes champs que le client Godot (VehicleView) : les autres gardent leur valeur par défaut.
        RacingGame.Physics.Presentation.KeychainPendulumSettings s = keychain.ToSettings();
        _keychainSettings = new Presentation.KeychainPendulumSettings
        {
            LengthMeters = s.LengthMeters, MassKg = s.MassKg, DampingNsPerM = s.DampingNsPerM, StringRestitution = s.StringRestitution,
            TwistPeriodSeconds = s.TwistPeriodSeconds, TwistDampingRatio = s.TwistDampingRatio,
            ContactStiffnessNPerM = s.ContactStiffnessNPerM, ContactDampingNsPerM = s.ContactDampingNsPerM,
        };
        _keychain = new Presentation.KeychainPendulumDynamics(_keychainSettings);
    }

    /// <summary>Volumes de contact mesurés par le client sur le modèle : reconstruit le pendule (état remis à zéro, comme au départ).</summary>
    public void SetContacts(in KeychainContactsCommand contacts)
    {
        if (_keychainSettings is not { } settings) return;
        List<Presentation.KeychainPlane> planes = [];
        List<Presentation.KeychainBox> boxes = [];
        if (contacts.BoxMin is { } min && contacts.BoxMax is { } max) boxes.Add(new Presentation.KeychainBox(min, max));
        if (contacts.GlassPoint is { } point && contacts.GlassNormal is { } normal) planes.Add(new Presentation.KeychainPlane(point, normal));
        _keychain = new Presentation.KeychainPendulumDynamics(settings, planes, boxes);
    }

    public void Reset()
    {
        _body.Reset();
        _keychain?.Reset();
    }

    public void Publish(in FrameContext context, ref FrameView view, VehicleUserSettings user)
    {
        EngineCoordinates engine = context.Coordinates;
        ref readonly BodyMotionView motion = ref view.Dynamics.Motion;
        Vector3 force = default;
        if (motion.IsValid != 0)
        {
            force = ModelAxes.Direction(motion.SpecificForce);
            _body.Step(context.DeltaSeconds, force);
            _keychain?.Step(context.DeltaSeconds, force);
        }

        float percent = user.ViewMotionPercent;
        float scale = percent / 100f;
        Vector3 angles = _body.HeadAnglesRad * scale;
        view.Driver.TorsoOffsetMeters = ToEngine(engine, _body.TorsoOffsetMeters * scale);
        view.Driver.HeadOffsetMeters = ToEngine(engine, _body.HeadOffsetMeters * scale);
        view.Driver.HeadPitchRad = angles.X;
        view.Driver.HeadRollRad = angles.Z;

        view.View.ViewMotionPercent = percent;
        Mirror(ref view.View.Mirrors[0], user.MirrorLeft, user.MirrorLeftCustom);
        Mirror(ref view.View.Mirrors[1], user.MirrorRight, user.MirrorRightCustom);
        Mirror(ref view.View.Mirrors[2], user.MirrorCenter, user.MirrorCenterCustom);
        view.View.Mirrors[3] = view.View.Mirrors[2];

        if (_keychain is { } plush)
        {
            view.Keychain.PositionMeters = plush.PositionMeters;
            view.Keychain.VelocityMps = plush.VelocityMps;
            view.Keychain.TwistRad = plush.TwistRad;
            view.Keychain.Squash = plush.Squash;
            view.Keychain.LengthMeters = plush.LengthMeters;
        }
    }

    private static void Mirror(ref MirrorSettingView target, MirrorAdjustment adjustment, bool? custom)
    {
        target.YawDegrees = adjustment.YawDegrees;
        target.PitchDegrees = adjustment.PitchDegrees;
        target.Custom = custom ?? !adjustment.IsZero ? (byte)1 : (byte)0;
    }

    /// <summary>Axes du modèle (+X droite, +Y haut, +Z arrière) vers le repère moteur, en unités du moteur.</summary>
    private static Vector3 ToEngine(EngineCoordinates engine, Vector3 model) => engine.Position(new Vector3(-model.Z, -model.X, model.Y));
}
