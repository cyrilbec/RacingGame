using System.Numerics;

namespace RacingGame.Host;

/// <summary>
/// Données de chargement lues une fois par le client après <see cref="GameHost.Compose"/>. DTO immuables, SI,
/// positions et directions déjà converties par le repère du moteur ; aucun type de Physics, Session, Frontend ou Controls.
/// </summary>
public sealed record SessionInfo(VehicleInfo Vehicle, StageInfo Stage, ConditionsInfo Conditions)
{
    /// <summary>Identifiants dynamiques et liaisons visuelles stables, triés par ID persistant pour cette session.</summary>
    public IReadOnlyList<TracksideObjectInfo> TracksideObjects { get; init; } = [];
    /// <summary>Véhicules adverses (visuel, dimensions), dans l'ordre des indices de <c>FrameView.Opponents</c> ; vide en solo.</summary>
    public IReadOnlyList<VehicleInfo> Opponents { get; init; } = [];

    /// <summary>Description statique de la spéciale (matériaux, aspect, passages couverts, placement) ; lue une fois après la création.</summary>
    public StageSceneInfo? StageScene { get; init; }

    /// <summary>Chemin de la copie du dernier essai enregistré (<c>last.rgreplay</c>), écrite en tâche de fond à l'arrêt de l'hôte ; null hors partie enregistrée.</summary>
    public string? LastReplayPath { get; init; }
    /// <summary>Dossier des signalements (bouton « signaler ») : le client y dépose sa capture (<see cref="HostEventKind.ReportCapture"/>).</summary>
    public string? ReportDirectory { get; init; }

    /// <summary>Libellés des états du retour de force (<c>rg_ffb_sample.status</c>), un par ligne dans l'ordre des états : un client n'écrit aucun libellé ; Godot passe par <see cref="IHostBuffers.DescribeFfbStatus"/>.</summary>
    public string? FfbStatusLabels { get; init; }
}

/// <summary>Liaison statique d'un corps dynamique ; les clés encodent fichier sidecar, mode, indices et plages source.</summary>
/// <param name="Id">Identifiant persistant, également indexé par <see cref="TracksideObjectView.BindingIndex"/>.</param>
/// <param name="ParentId">Identifiant du panneau parent pour une pièce, sinon null.</param>
/// <param name="Family">1 = barrière de pneus ; 2 = mobile.</param>
/// <param name="VisualBindings">Clés issues des entrées <c>visuals</c> validées du manifeste.</param>
public sealed record TracksideObjectInfo(string Id, string? ParentId, byte Family, IReadOnlyList<string> VisualBindings)
{
    public Vector3 ClipCenterMeters { get; init; }
    public Vector3 ClipHalfSizeMeters { get; init; }
    public Vector3 HalfSizeMeters { get; init; }
    public Vector3 PositionMeters { get; init; }
    public Vector3 Forward { get; init; }
    public Vector3 Up { get; init; }
    /// <summary>Décalage local depuis le centre du corps parent, en mètres, nul pour un corps racine.</summary>
    public Vector3 LocalOffsetMeters { get; init; }
    /// <summary>Origine du visuel depuis <see cref="PositionMeters"/>, dans le repère du corps (ISO 8855, mètres) ; nul si le visuel est centré sur le corps.</summary>
    public Vector3 VisualOriginOffsetMeters { get; init; }
}

/// <summary>Spéciale de la session : identité, parcours, maillage de la superposition et grilles de gomme et d'eau.</summary>
/// <param name="Id">Identifiant du dossier de la spéciale ; lu par RacingGameRoot.cs (~105, décor).</param>
/// <param name="RoadLengthMeters">Longueur du parcours ; lu par Track/RubberOverlay.cs (~39).</param>
/// <param name="StartStation">Abscisse de départ (m).</param>
/// <param name="FinishStation">Abscisse d'arrivée (m).</param>
/// <param name="CheckpointStations">Abscisses des points de contrôle (m).</param>
/// <param name="OverlayMesh">Maillage de la route (asphalte et vibreurs) pour la superposition de gomme et d'eau, positions en repère moteur ; calculé en tâche de fond, lu par Track/RubberOverlay.cs (~42, ~125-141).</param>
/// <param name="RubberTexture">Taille et format de <see cref="HostBuffers.RubberTexture"/> ; absent sans état de gomme ; lu par Track/RubberOverlay.cs.</param>
/// <param name="WaterTexture">Taille et format de <see cref="HostBuffers.WaterTexture"/> ; absent sans eau.</param>
/// <param name="Rubber">Grille de gomme ; absente sans état de gomme.</param>
/// <param name="Water">Grille d'eau ; absente sans eau (temps sec, piste sèche).</param>
/// <param name="RoadFrameAt">Position et direction du centre de la route à une abscisse, en repère moteur (cadrage des fixtures de vérification).</param>
public sealed record StageInfo(string Id, float RoadLengthMeters, float StartStation, float FinishStation,
    IReadOnlyList<float> CheckpointStations, Task<OverlayMeshInfo> OverlayMesh, RubberGridInfo? Rubber, WaterGridInfo? Water,
    Func<float, RoadFrameInfo> RoadFrameAt, RubberTextureInfo? RubberTexture = null, RubberTextureInfo? WaterTexture = null)
{
    /// <summary>Écrit par l'hôte : vrai à partir du <c>Tick</c> où le maillage de la superposition est construit et sans erreur ; le client l'installe alors sans attendre.</summary>
    public bool OverlayReady { get; set; }

    /// <summary>
    /// Zones d'herbe du circuit (<see cref="GrassZonesInfo"/>), calculées une fois en tâche de fond dès la création de la session, pendant que le client
    /// charge sa scène ; lu par Track/GrassBlades.cs. Null quand l'hôte ne les calcule pas (sessions de vérification sans client de rendu). Le client le
    /// remet à null une fois ses textures posées : l'hôte n'en garde aucune autre référence, les atlas (plus de 700 Mo à Sebring) sont alors rendus.
    /// </summary>
    public Task<GrassZonesInfo>? GrassZones { get; set; }
}

/// <summary>Format d'une texture publiée par <see cref="HostBuffers"/>.</summary>
public enum HostTextureFormat { R8 = 0, Rgb8 = 1 }

/// <summary>Taille (pixels) et format d'une texture de <see cref="HostBuffers"/> : stations repliées par blocs d'au plus 16 384.</summary>
public readonly record struct RubberTextureInfo(int Width, int Height, HostTextureFormat Format);

/// <summary>Centre et direction (repère moteur, horizontale conservée) de la route à une abscisse.</summary>
public readonly record struct RoadFrameInfo(Vector3 Center, Vector3 Forward);

/// <summary>Maillage dédupliqué de la superposition : positions et normales en repère moteur, UV (abscisse, décalage), indices.</summary>
public sealed record OverlayMeshInfo(Vector3[] Positions, Vector3[] Normals, Vector2[] Uvs, int[] Indices);

/// <summary>Grille de gomme en coordonnées de route ; lu par Track/RubberOverlay.cs (~98-110).</summary>
public readonly record struct RubberGridInfo(int StationCells, int LateralCells, float HalfWidthMeters);

/// <summary>Grille d'eau en coordonnées de route ; lu par Track/RubberOverlay.cs (~111-185).</summary>
public readonly record struct WaterGridInfo(int StationCells, int LateralCells, float HalfWidthMeters, float WetnessReferenceMeters);

/// <summary>Conditions de la session : météo programmée et composé de pneu.</summary>
/// <param name="Weather">Clés de la chronologie météo.</param>
/// <param name="WeatherTimeScale">Temps météo = temps simulé × cette valeur.</param>
/// <param name="TireCompound">Composé de pneu ; null = celui de la voiture.</param>
public sealed record ConditionsInfo(IReadOnlyList<WeatherKeyInfo> Weather, double WeatherTimeScale, string? TireCompound);

/// <summary>Clé de la chronologie météo : temps (s), intensité 0 à 100, nuages 0 à 1, température de l'air (°C).</summary>
public readonly record struct WeatherKeyInfo(double TimeSeconds, float Intensity, float CloudCover01, float AirTemperatureC);

/// <summary>Véhicule de la session : identité, dynamique, pose de départ, zones de dégâts et section visuelle.</summary>
/// <param name="Id">Identifiant du dossier du véhicule.</param>
/// <param name="DisplayName">Nom affiché.</param>
/// <param name="Dynamics">Nombres lus par le client.</param>
/// <param name="Spawn">Pose de départ (repère du moteur).</param>
/// <param name="DamageZones">Écrasement maximal de chaque zone de dégâts (m), dans l'ordre de l'énumération ; sert à l'hôte pour les poids de zone (Damage.ZoneWeight01), plus lu par le client.</param>
/// <param name="HasDamageSpecs">Vrai si le véhicule déclare une section de dégâts ; sinon chaque zone vaut 0,4 m.</param>
/// <param name="Visual">Section visuelle du manifeste.</param>
public sealed record VehicleInfo(string Id, string DisplayName, VehicleDynamicsInfo Dynamics, SpawnInfo Spawn,
    IReadOnlyList<float> DamageZones, bool HasDamageSpecs, VehicleVisualInfo Visual)
{
    /// <summary>Description statique du véhicule (œil, volant, nœuds de roue) ; lue une fois après la création.</summary>
    public VehicleSceneInfo? Scene { get; init; }
    /// <summary>Œil du conducteur et pivot du volant de <see cref="Scene"/> dans le repère du moteur (m, sans échelle) ; zéros sans description.</summary>
    public System.Numerics.Vector3 DriverEyeEngine { get; init; }
    public System.Numerics.Vector3 SteeringPivotEngine { get; init; }
}

/// <summary>Nombres du véhicule lus par le client (VehicleSpecs, StaticSagMeters, FuelDensityKgPerLiter, ForwardGears).</summary>
public sealed record VehicleDynamicsInfo
{
    /// <summary>Lu par Vehicle/VehicleView.cs, VehicleView.Wheels.cs.</summary>
    public required float WheelRadiusMeters { get; init; }
    /// <summary>Rayon de roue avant (m), égal à <see cref="WheelRadiusMeters"/> sans clé ; lu par Vehicle/VehicleView.cs, VehicleView.Wheels.cs.</summary>
    public required float FrontWheelRadiusMeters { get; init; }
    /// <summary>Lu par Vehicle/VehicleView.cs, VehicleView.Wheels.cs, VehicleView.Cockpit.cs.</summary>
    public required float WheelbaseMeters { get; init; }
    public required float FrontAxleOffsetMeters { get; init; }
    public required float RearAxleOffsetMeters { get; init; }
    public required float FrontTrackMeters { get; init; }
    public required float RearTrackMeters { get; init; }
    public required float CenterOfMassHeightMeters { get; init; }
    public required float CenterOfMassLateralOffsetMeters { get; init; }
    public required Vector3 CenterOfMassFromAxleMidpointMeters { get; init; }
    /// <summary>Lu par Vehicle/VehicleView.Wheels.cs (~121).</summary>
    public required float SuspensionTravelFrontMeters { get; init; }
    public required float SuspensionTravelRearMeters { get; init; }
    /// <summary>Lu par RacingGameRoot.cs (~181, <c>car.Bind</c>).</summary>
    public required float StaticSagMeters { get; init; }
    /// <summary>Lu par RacingGameRoot.cs (~179-180).</summary>
    public required float SteeringRatio { get; init; }
    public required float MaxRoadWheelAngleRad { get; init; }
    /// <summary>Lu par Assembly/VehicleAssembler.cs (~23), Vehicle/VehicleView.cs (~327).</summary>
    public required float EngineIdleRpm { get; init; }
    public required float EngineRedlineRpm { get; init; }
    /// <summary>Alarmes résolues (valeur par défaut appliquée) ; lu par Assembly/VehicleAssembler.cs (~24-25).</summary>
    public required float WaterAlarmC { get; init; }
    public required float OilAlarmC { get; init; }
    /// <summary>Lu par Assembly/VehicleAssembler.cs (~26), RacingGameRoot.cs (~267).</summary>
    public required float FuelCapacityKg { get; init; }
    public required float FuelDensityKgPerLiter { get; init; }
    /// <summary>Limite de la voie des stands résolue ; lu par Assembly/VehicleAssembler.cs (~26).</summary>
    public required float PitLimitKph { get; init; }
    /// <summary>Lu par Assembly/VehicleAssembler.cs (~27).</summary>
    public required IReadOnlyList<string> EngineMapNames { get; init; }
    /// <summary>Lu par RacingGameRoot.cs (~236).</summary>
    public required int ForwardGearCount { get; init; }
}

/// <summary>Pose de départ, déjà convertie dans le repère du moteur ; lu par RacingGameRoot.cs (~183-184).</summary>
public readonly record struct SpawnInfo(Vector3 Position, Quaternion Rotation);

/// <summary>Section visuelle du manifeste du véhicule (<c>visual</c>), valeurs résolues.</summary>
public sealed record VehicleVisualInfo
{
    /// <summary>Scène du modèle, relative au dossier du véhicule ; lu par Vehicle/VehiclePackageLoader.cs.</summary>
    public required string Model { get; init; }
    /// <summary>Lu par Assembly/VehicleAssembler.cs (~20).</summary>
    public required float ImportedWheelRadiusMeters { get; init; }
    /// <summary>Rayon des roues avant dans le modèle, égal à <see cref="ImportedWheelRadiusMeters"/> sans clé ; lu par Assembly/VehicleAssembler.cs.</summary>
    public required float ImportedFrontWheelRadiusMeters { get; init; }
    /// <summary>Nom de chaque zone de dégâts (« front », « frontLeft »...), dans l'ordre de l'énumération ; lu par Vehicle/VehicleDamageVisualizer.cs (blend shapes dmg_&lt;zone&gt;).</summary>
    public IReadOnlyList<string> DamageZoneNames { get; init; } = [];
    /// <summary>Lu par Vehicle/VehicleView.cs (~233), VehicleHarness.cs, VehicleWindowNet.cs, VehicleMirrors.cs.</summary>
    public VisualNodesInfo? Nodes { get; init; }
    /// <summary>Lu par Vehicle/VehicleView.cs (~233), VehicleMirrors.cs.</summary>
    public required CenterMirrorInfo CenterMirror { get; init; }
    /// <summary>Absent ou désactivé : aucune peluche ; lu par Vehicle/VehicleKeychain.cs.</summary>
    public KeychainInfo? Keychain { get; init; }
    /// <summary>Absent ou désactivé : pneus non déformés ; lu par Vehicle/VehicleTireDeformation.cs.</summary>
    public TireDeformationInfo? TireDeformation { get; init; }
    /// <summary>Lu par Vehicle/VehicleView.Wheels.cs (~195-210).</summary>
    public RainLightInfo? RainLight { get; init; }
    /// <summary>Absent ou désactivé : pas de sonde ; lu par Vehicle/VehicleView.Cockpit.cs (~218-235).</summary>
    public CabinLightingInfo? CabinLighting { get; init; }
    /// <summary>Absent : lames fixes et muettes ; lu par Vehicle/VehicleWiper.cs.</summary>
    public WipersInfo? Wipers { get; init; }
    /// <summary>Écran du tableau de bord ; absent : le modèle garde sa texture ; lu par Vehicle/VehicleView.Dashboard.cs.</summary>
    public DashboardDisplayInfo? DashboardDisplay { get; init; }
    /// <summary>Second écran (chrono de spéciale autonome) ; lu par Vehicle/VehicleView.Dashboard.cs.</summary>
    public DashboardDisplayInfo? LapTimerDisplay { get; init; }
    /// <summary>Caméra capot (<c>visual.hoodCamera</c>) ; absente : pose actuelle, sans vibration. Lu par Vehicle/VehicleView.</summary>
    public HoodCameraInfo? HoodCamera { get; init; }
    /// <summary>Nœuds des voyants du tableau de bord (32 au plus), ordre de <c>DashboardScreenView.Lights</c> ; vide sans voyants.</summary>
    public IReadOnlyList<string> DashboardLightNodes { get; init; } = [];
    /// <summary>Noms des signaux du tableau de bord, indice = position dans <c>DashboardView.Values</c>.</summary>
    public IReadOnlyList<string> DashboardSignals { get; init; } = [];
    /// <summary>Livrée choisie pour ce véhicule (identifiant de <c>visual.liveries</c>) ; vide sans livrées. Catalogue et textures : <see cref="VehicleSceneInfo.Liveries"/>.</summary>
    public string LiveryId { get; init; } = "";
}

/// <summary>Caméra capot, valeurs résolues (<c>visual.hoodCamera</c>) ; copie des valeurs, jamais de type de Physics.</summary>
public sealed record HoodCameraInfo(float PitchDownDegrees, float FovDegrees, HoodMountInfo? Mount);

/// <summary>Support de la caméra capot (<c>visual.hoodCamera.mount</c>), valeurs résolues ; absent : aucune vibration.</summary>
public sealed record HoodMountInfo(float PitchHz, float RollHz, float HeaveHz, float Damping, float ArmMeters, float MaxAngleDegrees, float MaxHeaveMeters);

/// <summary>
/// Rôles des nœuds du modèle (chemins relatifs à la racine du modèle). <c>Cabin</c> : pièces de l'habitacle, seules à recevoir la sonde
/// sombre de <c>CabinLighting</c> ; absent : toute pièce de la voiture dans la boîte.
/// </summary>
public sealed record VisualNodesInfo(string? Harness, string? WindowNet, string? CenterMirror, string? Windshield,
    IReadOnlyList<string>? SideMirrors, string? RearCameraScreen, IReadOnlyList<string>? Cabin = null);

/// <summary>Rétroviseur central : réflexion ou écran de caméra arrière, et visée en degrés.</summary>
public readonly record struct CenterMirrorInfo(bool IsCamera, float YawDegrees, float PitchDegrees);

/// <summary>Peluche du rétroviseur : modèle relatif au dossier du véhicule et réglages résolus.</summary>
public sealed record KeychainInfo(string Model, float LengthMeters, float MassKg, float DampingNsPerM, float StringRestitution,
    float TwistPeriodSeconds, float TwistDampingRatio, float ContactStiffnessNPerM, float ContactDampingNsPerM);

/// <summary>Déformation visuelle des pneus : nœud de chaque pneu (avant gauche, avant droit, arrière gauche, arrière droit) et réglages.</summary>
public sealed record TireDeformationInfo(IReadOnlyList<string?> TireMeshes, float RadialGain, float LateralGain, float LongitudinalGain,
    float BulgeFactor, float InfluenceAngleDegrees, float MaxDeflectionFraction, float SmoothingSeconds);

/// <summary>Feu de pluie arrière : nœud, clignotant ou fixe, fréquence.</summary>
public sealed record RainLightInfo(string? Node, bool Blink, float FrequencyHz);

/// <summary>Sonde d'ambiance de l'habitacle : centre et taille relatifs à l'œil (m), couleur ambiante 0 à 1.</summary>
public sealed record CabinLightingInfo(IReadOnlyList<float> Center, IReadOnlyList<float> Size, float AmbientR, float AmbientG, float AmbientB,
    float AmbientEnergy, float ReflectionIntensity);
