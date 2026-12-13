using System.Numerics;
using RacingGame.Controls;
using RacingGame.Frontend;
using RacingGame.Host.Features;
using RacingGame.Physics.Configuration;

namespace RacingGame.Host;

/// <summary>
/// Mouvement du pilote et du filet de vitre, réglages de vue et de rétroviseurs, état de la peluche : le corps, le filet et la peluche
/// suivent la force spécifique du modèle au pas d'image, torse et tête sont multipliés par <c>ViewMotionPercent</c> / 100, le filet et la
/// peluche ne le sont pas (objets physiques). Les volumes de contact et la distance boucle-centre de la peluche sont mesurés par le client
/// sur son modèle ; sans eux, aucun contact. Aucune allocation par image.
/// </summary>
internal sealed class DriverPublisher : IHostFeature, IResettableFeature
{
    private readonly Func<VehicleUserSettings?>? _user;

    public string Name => "driver";

    /// <summary>Sans réglages utilisateur (pas encore lus), rien n'est publié.</summary>
    public void Publish(in FrameContext context, ref FrameView view)
    {
        if (_user?.Invoke() is { } user) Publish(in context, ref view, user);
    }

    private static readonly EngineCoordinates ModelAxes = new(EngineAxes.Godot);
    private const float SettleStepSeconds = 1f / 120f, MaxSettleSeconds = 60f;

    private readonly Presentation.DriverBodyDynamics _body = new();
    private readonly Presentation.WindowNetDynamics _net = new();
    private Presentation.KeychainPendulumDynamics? _keychain;
    private Presentation.KeychainPendulumSettings? _keychainSettings;
    private KeychainContactsCommand? _contacts;

    public DriverPublisher(VehicleKeychainConfiguration? keychain, Func<VehicleUserSettings?>? user = null)
    {
        _user = user;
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

    /// <summary>
    /// Volumes de contact mesurés par le client sur le modèle : des valeurs nouvelles reconstruisent le pendule (état remis à zéro, comme au
    /// départ) ; les mêmes, renvoyées à chaque image avec les ancrages, ne touchent à rien.
    /// </summary>
    public void SetContacts(in KeychainContactsCommand contacts)
    {
        if (_keychainSettings is not { } settings || _contacts == contacts) return;
        _contacts = contacts;
        List<Presentation.KeychainPlane> planes = [];
        List<Presentation.KeychainBox> boxes = [];
        if (contacts.BoxMin is { } min && contacts.BoxMax is { } max) boxes.Add(new Presentation.KeychainBox(min, max));
        if (contacts.GlassPoint is { } point && contacts.GlassNormal is { } normal) planes.Add(new Presentation.KeychainPlane(point, normal));
        _keychain = new Presentation.KeychainPendulumDynamics(settings, planes, boxes);
    }

    public void Reset()
    {
        _body.Reset();
        _net.Reset();
        _keychain?.Reset();
    }

    /// <summary>Pilote et filet stabilisés depuis le repos sous une force constante (axes du modèle), sur des objets à part : la partie n'est pas touchée.</summary>
    public static SoftPartsView Settle(Vector3 force, float seconds, EngineCoordinates engine, float viewMotionPercent)
    {
        if (!(seconds >= 0f && seconds <= MaxSettleSeconds)) throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Durée entre 0 et 60 s.");
        if (!float.IsFinite(force.X) || !float.IsFinite(force.Y) || !float.IsFinite(force.Z)) throw new ArgumentException("Force non finie.", nameof(force));
        Presentation.DriverBodyDynamics body = new();
        Presentation.WindowNetDynamics net = new();
        for (int i = 0; i < (int)(seconds * 120.0); i++)
        {
            body.Step(SettleStepSeconds, force);
            net.Step(SettleStepSeconds, force);
        }
        SoftPartsView result = default;
        FillDriver(ref result.Driver, body, engine, viewMotionPercent);
        FillNet(ref result.WindowNet, net);
        return result;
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
            _net.Step(context.DeltaSeconds, force);
            _keychain?.Step(context.DeltaSeconds, force);
        }

        float percent = user.ViewMotionPercent;
        FillDriver(ref view.Driver, _body, engine, percent);
        FillNet(ref view.WindowNet, _net);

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
            Vector3 direction = plush.Direction;
            view.Keychain.Direction = direction;
            // Axe X de la peluche : référence de torsion tournée autour de la ficelle (e1 est perpendiculaire à la direction).
            (Vector3 e1, Vector3 e2) = Presentation.KeychainPendulumDynamics.TwistFrame(direction);
            view.Keychain.AxisX = e1 * MathF.Cos(plush.TwistRad) + e2 * MathF.Sin(plush.TwistRad);
            view.Keychain.Slackness = plush.Slackness;
            float loop = _contacts?.LoopToCenterMeters ?? 0f;
            if (loop >= plush.LengthMeters * .8f) loop = 0f;
            view.Keychain.LoopDistanceMeters = MathF.Max(plush.DistanceMeters - loop, 1e-4f);
        }
    }

    private static void FillDriver(ref DriverMotionView target, Presentation.DriverBodyDynamics body, EngineCoordinates engine, float viewMotionPercent)
    {
        float scale = viewMotionPercent / 100f;
        Vector3 angles = body.HeadAnglesRad * scale;
        target.TorsoOffsetMeters = ToEngine(engine, body.TorsoOffsetMeters * scale);
        target.HeadOffsetMeters = ToEngine(engine, body.HeadOffsetMeters * scale);
        target.HeadPitchRad = angles.X;
        target.HeadRollRad = angles.Z;
    }

    private static void FillNet(ref WindowNetView target, Presentation.WindowNetDynamics net)
    {
        target.CenterOffsetMeters = net.CenterOffsetMeters;
        target.RippleMeters = net.Ripple;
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
