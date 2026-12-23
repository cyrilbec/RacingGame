using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Position et rotation en unités et repère du moteur (EngineCoordinates).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EngineTransform
{
    public Vector3 Position;
    public Quaternion Rotation;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TracksideObjectView
{
    /// <summary>Index into <see cref="SessionInfo.TracksideObjects"/> for this session.</summary>
    public uint BindingIndex;
    /// <summary>Pose monde issue du même pas, convertie dans les unités et axes du moteur.</summary>
    public EngineTransform Pose;
    /// <summary>Compression en mètres, non nulle pour les barrières de pneus.</summary>
    public float CompressionMeters;
    /// <summary>1 pour une barrière de pneus, 2 pour un objet mobile.</summary>
    public byte Family;
    /// <summary>Bit 0 actif, bit 1 endormi, bit 2 cassé.</summary>
    public byte Flags;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WheelView
{
    /// <summary>Moyeu : centre de roue de SuspensionHub (repère caisse) porté dans le monde, lacet = braquage ; centre de la caisse sans SuspensionHub.</summary>
    public EngineTransform Hub;
    /// <summary>VehiclePresentation.WheelSteeringAnglesRad[i], sinon RoadWheelAngleRad pour les roues avant, sinon 0.</summary>
    public float SteerRadians;
    /// <summary>VehiclePresentation.CompressionMeters[i].</summary>
    public float SuspensionMeters;
    /// <summary>Vitesse angulaire de la roue.</summary>
    public float AngularSpeedRadPerSec;
    /// <summary>Carrossage signé.</summary>
    public float CamberRad;
}

/// <summary>Quatre roues, ordre avant gauche, avant droit, arrière gauche, arrière droit.</summary>
[InlineArray(4)]
public struct Wheels4
{
    private WheelView _element0;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DamageView
{
    /// <summary>DamageState.CrushMeters (index (int)DamageZone).</summary>
    public DamageWeights10 CrushMeters;
    /// <summary>DamageState.EngineDamage01.</summary>
    public float EngineDamage01;
    /// <summary>DamageState.CoolantFraction01.</summary>
    public float CoolantFraction01;
    /// <summary>DamageState.RackOffsetRad.</summary>
    public float RackOffsetRad;
    /// <summary>DamageState.BrokenWheelMask (bit i = roue i).</summary>
    public byte BrokenWheelMask;
    /// <summary>DamageState.SplitterDetached (0/1).</summary>
    public byte SplitterDetached;
    /// <summary>DamageState.WingDetached (0/1).</summary>
    public byte WingDetached;
    /// <summary>DamageState.EngineSeized (0/1).</summary>
    public byte EngineSeized;
    /// <summary>Signal de tableau de bord damageWarning (0/1) ; 0 s'il n'est pas publié.</summary>
    public byte DamageWarning;
    /// <summary>Poids de chaque zone, 0 à 1 : CrushMeters[z] / borne d'écrasement de la zone (DamageSpecs), calculé par l'hôte.</summary>
    public DamageWeights10 ZoneWeight01;
}

/// <summary>Un poids par zone de dégâts, dans l'ordre de l'énumération DamageZone.</summary>
[InlineArray(10)]
public struct DamageWeights10
{
    private float _element0;
}

/// <summary>Santé de la simulation : arrêtée sur une exception de la boucle temps réel.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct HealthView
{
    /// <summary>1 dès que la boucle de simulation s'est arrêtée sur une exception.</summary>
    public byte Faulted;
    /// <summary>Pas fautif (SimulationFaultException.Tick) ; −1 pour une autre exception, 0 tant que Faulted vaut 0.</summary>
    public long FaultTick;
}

/// <summary>Roue d'un adversaire : rotation cumulée (intégrée par l'hôte), braquage et débattement.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct OpponentWheel
{
    /// <summary>Angle de rotation de la roue (rad, modulo 2π), intégré par l'hôte depuis WheelSpeedsRadPerSec ; remis à 0 à chaque essai.</summary>
    public float SpinRad;
    /// <summary>Braquage de la roue (rad) ; 0 sans angle publié.</summary>
    public float SteerRad;
    /// <summary>Compression de la suspension (m) ; 0 sans valeur publiée.</summary>
    public float SuspensionMeters;
}

/// <summary>Quatre roues d'un adversaire, ordre avant gauche, avant droit, arrière gauche, arrière droit.</summary>
[InlineArray(4)]
public struct OpponentWheels
{
    private OpponentWheel _element0;
}

/// <summary>Adversaire : pose de la caisse (repère du moteur, comme <see cref="FrameView.Body"/>) et roues.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct OpponentView
{
    public EngineTransform Body;
    public OpponentWheels Wheels;
}

/// <summary>Emplacements des adversaires ; seuls les <see cref="FrameView.OpponentCount"/> premiers sont écrits.</summary>
[InlineArray(MaxOpponents)]
public struct OpponentViews
{
    /// <summary>Nombre maximal d'adversaires (PhysicsSession.MaxOpponents).</summary>
    public const int MaxOpponents = 31;

    private OpponentView _element0;
}

/// <summary>Débits d'eau soulevés par une roue : vague d'étrave et jet, kg/s.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SprayWheelView
{
    public float BowKgPerS;
    public float JetKgPerS;
}

/// <summary>Quatre roues d'une voiture, ordre avant gauche, avant droit, arrière gauche, arrière droit.</summary>
[InlineArray(4)]
public struct SprayWheelViews
{
    private SprayWheelView _element0;
}

/// <summary>Gerbe d'une voiture : débits par roue et vitesse (repère du moteur, m/s).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SprayCarView
{
    public SprayWheelViews Wheels;
    public Vector3 Velocity;
}

/// <summary>Gerbes des voitures : 0 = joueur, i + 1 = adversaire i.</summary>
[InlineArray(FrameView.MaxSprayCars)]
public struct SprayCarViews
{
    private SprayCarView _element0;
}

/// <summary>Bouffée de brume de traîne (repère du moteur) : centre, écart-type σ, épaisseur optique, voiture émettrice.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SprayPuffView
{
    public Vector3 Position;
    public float RadiusMeters;
    public float OpticalDepth;
    public int Car;
}

/// <summary>Bouffées publiées ; seules les <see cref="FrameView.SprayPuffCount"/> premières sont écrites.</summary>
[InlineArray(FrameView.MaxSprayPuffs)]
public struct SprayPuffViews
{
    private SprayPuffView _element0;
}

/// <summary>Drapeaux de feux des adversaires, un octet par emplacement de <see cref="OpponentViews"/>.</summary>
[InlineArray(OpponentViews.MaxOpponents)]
public struct OpponentLampFlags
{
    private byte _element0;
}

/// <summary>
/// Feux publiés (version 18). Bits de chaque octet : 0 phares, 1 feux arrière, 2 stop, 3 feu de pluie, 4 source de lumière réelle
/// (joueur toujours ; adversaires : les plus proches de la caméra, selon le réglage « Lumières des adversaires »).
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct LampsView
{
    public const byte Headlights = 1, Tail = 2, Brake = 4, Rain = 8, RealLight = 16;
    public byte PlayerFlags;
    /// <summary>Seuls les <see cref="FrameView.OpponentCount"/> premiers sont écrits.</summary>
    public OpponentLampFlags OpponentFlags;
}

/// <summary>Image présentée au moteur : structure plate sans référence managée.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct FrameView
{
    /// <summary>Version de la disposition ; le champ <c>Version</c> interdit ce nom à la constante en C#.</summary>
    public const uint CurrentVersion = 29;

    /// <summary>= CurrentVersion, écrit à chaque remplissage.</summary>
    public uint Version;
    /// <summary>Paramètre attemptId de Fill (PublishedStep.Attempt).</summary>
    public uint AttemptId;
    /// <summary>Paramètre tick de Fill (PublishedStep.Tick).</summary>
    public long Tick;
    /// <summary>Paramètre simulatedSeconds de Fill (PublishedStep.SimulationTimeSeconds).</summary>
    public double SimulatedSeconds;
    /// <summary>VehicleFrame.State.PositionMeters et Orientation interpolés, convertis.</summary>
    public EngineTransform Body;
    public Wheels4 Wheels;
    public DynamicsView Dynamics;
    public TyresView Tyres;
    public DashboardView Dashboard;
    public StageView Stage;
    /// <summary>VehiclePresentation.Damage, DamageState.Intact sans dégâts.</summary>
    public DamageView Damage;
    public WipersView Wipers;
    public CameraView Camera;
    public WeatherView Weather;
    public ReplayView Replay;
    public InputsView Inputs;
    public GroundView Ground;
    /// <summary>Défaut de simulation, écrit par <c>FrameViewBuilder.Fill</c>.</summary>
    public HealthView Health;
    /// <summary>Adversaires interpolés au même retard que le joueur (version 4).</summary>
    public OpponentViews Opponents;
    /// <summary>Nombre d'adversaires écrits dans <see cref="Opponents"/>.</summary>
    public byte OpponentCount;
    /// <summary>Nombre de voitures de <see cref="SprayCars"/> : le joueur puis les adversaires.</summary>
    public const int MaxSprayCars = 32;
    /// <summary>Nombre maximal de bouffées de traîne publiées par image.</summary>
    public const int MaxSprayPuffs = 512;
    /// <summary>Débits de gerbe de chaque voiture (0 = joueur, i + 1 = adversaire i), calculés par l'hôte.</summary>
    public SprayCarViews SprayCars;
    public SprayPuffViews SprayPuffs;
    public int SprayPuffCount;
    /// <summary>Eau reçue par le pare-brise du joueur d'une voiture qui le précède, kg/m²/s.</summary>
    public float WindscreenSprayKgPerM2PerS;
    /// <summary><see cref="HostPauseState"/> décidé par l'hôte.</summary>
    public byte PauseState;
    /// <summary>Secondes restantes du décompte de reprise ; 0 hors <c>Resuming</c>.</summary>
    public float ResumeCountdown;
    /// <summary>Mode de transmission du profil actif (<c>TransmissionMode</c>), version 7.</summary>
    public byte Transmission;
    /// <summary>Cadences et mesures de la boucle, pour le HUD de télémétrie FFB (version 7).</summary>
    public FfbView Ffb;
    /// <summary>Verrouillage du volant en radians : <c>SteeringRatio</c> x angle maximal des roues ; 0 si inconnu (version 8).</summary>
    public float SteeringLockRad;
    /// <summary>Motif du refus du rapport engagé, texte du HUD ; vide sans refus (version 8 ; 128 octets depuis la version 9).</summary>
    public Utf8Text128 GearDiagnostic;
    /// <summary>État de surface du véhicule joueur (version 11).</summary>
    public VehicleSurfaceView Surface;
    /// <summary>Textes et couleurs du HUD (version 11).</summary>
    public HudView Hud;
    /// <summary>Écran de bord actif (version 11).</summary>
    public DashboardScreenView DashScreen;
    /// <summary>Météo de présentation (version 11).</summary>
    public WeatherFxView WeatherFx;
    /// <summary>Émissions, herbe écrasée et ornières (version 11).</summary>
    public EffectsView Effects;
    /// <summary>Mouvement du pilote (version 12).</summary>
    public DriverMotionView Driver;
    /// <summary>Réglages de vue et de rétroviseurs (version 12).</summary>
    public ViewSettingsView View;
    /// <summary>État de la peluche du rétroviseur (version 12).</summary>
    public KeychainView Keychain;
    /// <summary>Surface des adversaires (version 12).</summary>
    public OpponentExtras OpponentExtras;
    /// <summary>Billes et débris de bord de piste calculés par l'hôte (version 14).</summary>
    public ScatterView Scatter;
    /// <summary>Déformation du filet de vitre (version 15).</summary>
    public WindowNetView WindowNet;
    /// <summary>Ancres de caméra du capot et de l'arrière calculées depuis la boîte de caisse (version 15).</summary>
    public BodyAnchorsView BodyAnchors;
    /// <summary>Voitures du sillage retenues par l'hôte (version 15).</summary>
    public WakeView Wake;
    /// <summary>Panneau de télémétrie FFB affiché : 1 après la touche <c>ControlActionKind.Telemetry</c>, tenu par l'hôte (version 16).</summary>
    public byte TelemetryPanelVisible;
    /// <summary>Nombre d'oiseaux de <see cref="IHostBuffers.Birds"/> ; 0 sans oiseaux (version 18).</summary>
    public uint BirdCount;
    /// <summary>Soleil et ciel : mode Actuel ou date et heure du circuit (version 18).</summary>
    public SkyView Sky;
    /// <summary>Feux du joueur et des adversaires (version 18).</summary>
    public LampsView Lamps;
    /// <summary>Saison de la végétation et verdure de l'herbe (version 20).</summary>
    public SeasonView Season;
    /// <summary>Mode photo : optique, exposition et capture (version 21).</summary>
    public PhotoView Photo;
    /// <summary>Number of valid entries in <see cref="IHostBuffers.TracksideObjects"/> for this tick.</summary>
    public uint TracksideObjectCount;
    /// <summary>Push-to-pass et hybride du véhicule joueur (version 25).</summary>
    public PowertrainView Powertrain;
    /// <summary>Planning de rafraîchissement des rétroviseurs et de la sonde de carrosserie (version 26).</summary>
    public RenderScheduleView RenderSchedule;
    /// <summary>Statut de course et textes du HUD de course (version 27).</summary>
    public RaceHudView Race;
    /// <summary>Fantôme du meilleur tour (version 28) : pose de la caisse et des roues, comme un adversaire ; valide si <see cref="GhostVisible"/> vaut 1.</summary>
    public OpponentView Ghost;
    /// <summary>1 : le fantôme est à montrer (contre-la-montre, meilleur tour connu, essai en cours) ; 0 : masqué.</summary>
    public byte GhostVisible;
}
