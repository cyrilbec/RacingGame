# Contrat — FrameView v2

Lu par les prompts 01, 03, 06 à 12, 18. Fichiers : `src/RacingGame.Host/FrameView.cs` (blocs dans `FrameView.*.cs`), `FrameViewBuilder*.cs`, `HostBuffers.cs`. Remplace le contrat v1 du plan 19 (archivé).

## Règles (inchangées)

- `struct` `[StructLayout(LayoutKind.Sequential, Pack = 4)]`, sans référence managée (`RuntimeHelpers.IsReferenceOrContainsReferences<FrameView>() == false`). `float`, `double`, `int`, `uint`, `long`, `byte`, `Vector2/3/4`, `Quaternion`, structs ci-dessous, tableaux par `[InlineArray(n)]`. Pas de `bool` (`byte` 0/1), pas d'`enum` implicite (`int`). Texte : `Utf8Text32`, `[InlineArray(32)] byte`, terminé par 0.
- Positions, directions, rotations converties par `EngineCoordinates` ; unités SI (angles en rad, `Mm` ou `C` en suffixe quand ce n'est pas SI). Les vecteurs du repère caisse ISO (`Motion`, `Hub`, `CenterOfMassFromAxleMidpoint`) ne sont pas convertis : le client les lit déjà ainsi.
- `Version` = 2 écrite à chaque remplissage (prompt 03). Pendant le plan 22 (aucun consommateur externe), un prompt peut ajouter un champ en fin de bloc sans changer la version : il l'inscrit alors dans ce contrat. Après le plan : version suivante, champ en fin de bloc.
- `Fill` sans allocation ; `Tick` 0 octet ; tailles vérifiées par scénario (`Unsafe.SizeOf`).
- Un champ sans source dans la publication n'existe pas (pas de champ à 0). Un champ jamais lu par le client est retiré, sauf exception ci-dessous.

## Disposition (ordre figé ; relevée sur le code et le client au prompt 01)

Tailles en octets avec `Pack = 4` (un `byte` isolé occupe 4 octets avec les suivants), calculées par le prompt 01 et vérifiées par le scénario `host : frameview` (prompt 03). Quatre roues : ordre avant gauche, avant droit, arrière gauche, arrière droit. Les tableaux de structs sont des `[InlineArray(n)]` ; un tableau de 4 scalaires est un `Vector4`.

```csharp
public struct FrameView                       // 3428
{
    public const uint CurrentVersion = 2;
    public uint Version, AttemptId; public long Tick; public double SimulatedSeconds;   // 24
    public EngineTransform Body;              // 28   Position, Rotation : EngineCoordinates
    public Wheels4 Wheels;                    // 176  4 x WheelView
    public DynamicsView Dynamics;             // 756
    public TyresView Tyres;                   // 1864
    public DashboardView Dashboard;           // 124
    public StageView Stage;                   // 44
    public DamageView Damage;                 // 100  plan 19 + ZoneWeight01 (10 float, prompt 09 : CrushMeters / borne de DamageSpecs, calculé par l'hôte)
    public WipersView Wipers;                 // 52
    public CameraView Camera;                 // 68
    public WeatherView Weather;               // 120
    public ReplayView Replay;                 // 32
    public InputsView Inputs;                 // 28
    public GroundView Ground;                 // 12
}

public struct WheelView                       // 44
{
    public EngineTransform Hub;               // moyeu (exception plus bas : non lu par Godot)
    public float SteerRadians;                // WheelSteeringAnglesRad[i], sinon RoadWheelAngleRad (roues avant), sinon 0
    public float SuspensionMeters;            // CompressionMeters[i]
    public float AngularSpeedRadPerSec;       // WheelSpeedsRadPerSec[i] si mesurée, sinon vitesse avant de la caisse / rayon de roue (VehicleView.cs ~341-348)
    public float CamberRad;                   // WheelCamberAnglesRad[i] x (-1 roues gauches, +1 roues droites) (VehicleView.cs ~353)
}

public struct DynamicsView                    // 756
{
    public float SpeedMps;                    // norme de LinearVelocityMps (MinimalHud.cs ~300 : x 3,6)
    public float EngineRpm;                   // VehicleState.EngineRpm (VehicleView.cs ~327 postcombustion ; MinimalHud.cs ~301)
    public int Gear;                          // VehicleState.Gear (MinimalHud.cs ~302)
    public Vector3 CenterOfMassFromAxleMidpoint; // repère caisse ISO ; (0,0,0) = non publié (VehicleView.Wheels.cs ~56)
    public byte BackfireActive, BrakeLightOn, HasWheelSpeeds;   // 0/1 ; HasWheelSpeeds = WheelSpeedsRadPerSec publié (SuspensionHubView.cs ~63)
    public BodyMotionView Motion;             // 28
    public SuspensionHubView Hub;             // 700
}

public struct BodyMotionView                  // 28  VehicleBodyMotion, calculé par l'hôte (pas réel borné à 0,1 s comme VehicleView.cs ~325), repère caisse ISO
{
    public Vector3 SpecificForce;             // VehicleDriverMotion, VehicleKeychain, VehicleWindowNet (le client en tire SpecificForceInModel = (-Y, Z, -X)), WindscreenRain
    public Vector3 Velocity;                  // WindscreenRain.cs ~141
    public byte IsValid;                      // 0/1
}

public struct SuspensionHubWheelView          // 168  repère caisse ISO (X avant, Y gauche, Z haut), mètres : non converti (dessin de diagnostic)
{
    public byte Guided;
    public Vector3 WheelCenter, Contact, WheelAxis, UpperInner0, UpperInner1, UpperOuter, LowerInner0, LowerInner1, LowerOuter,
        TieRodInner, TieRodOuter, SpringInner, SpringOuter;      // 13 x 12
    public float RollCenterHeightMeters;      // NaN si indisponible
    public float Compression01;
}

public struct SuspensionHubView               // 700
{
    public byte Present;                      // 0 : ancrage non publié, rien à dessiner
    public HubWheels4 Wheels;                 // 4 x 168
    public float WheelRadiusMeters, TireHalfWidthMeters;
    public Quaternion OrientationIso;         // VehicleState.Orientation non convertie : le HUD en extrait roulis et tangage (SuspensionHubView.cs ~70)
}

public struct TireShapeView                   // 188  TireDeformationVisualizer (gains, bornes, lissage) puis TireHudProfile : calculés par l'hôte
{
    public byte Enabled;                      // 0 : pneu au repos, profil du HUD de géométrie TireHudProfile.DefaultGeometry
    public float Radial, Lateral, Longitudinal, GroundInclinationRad, BulgeFactor, CosInfluence;   // TireShapeParameters
    public ProfilePoints9 Side;               // 9 x Vector2 : TireHudProfile.Side (SidePointCount = 9)
    public ProfilePoints9 Section;            // 9 x Vector2 : TireHudProfile.Section (SectionPointCount = 9)
    public float OuterRadiusMeters, HalfWidthMeters;   // géométrie portée par Side et Section (mesurée, sinon TireHudProfile.DefaultGeometry) ; ajoutés au prompt 07
    public float GroundDepthNegativeMeters, GroundDepthPositiveMeters;   // TireHudProfile.GroundDepth à -/+ 1,1 x HalfWidthMeters : ligne de sol du HUD ; ajoutés au prompt 07
}

public struct TireEmissionView                // 56  masses cumulées en kg, jamais interpolées
{
    public double RubberSmokeKg, SteamKg, WaterSprayKg, SoilDustKg, SoilDebrisKg;
    public Vector3 EjectionVelocity;          // m/s, repère moteur
    public int Surface;                       // HostSurfaceKind
}

public struct TyresView                       // 1864
{
    public Vector4 TemperatureC, PressureBar, Wear01, BrakeDiscTemperatureC, OptimalTemperatureC, FlatSpotDepthMm;   // 96
    public byte Presence;                     // bit 0 TemperatureC, 1 PressureBar, 2 Wear01, 3 BrakeDiscTemperatureC, 4 Cells et OptimalTemperatureC (HasTireSpatialCells), 5 FlatSpotDepthMm, 6 Shapes, 7 Emissions ; bit à 0 = « null » de VehiclePresentation
    public TireCells96 Cells;                 // 768  3 voies x 8 secteurs par roue (TireSpatialCells)
    public TireShapes4 Shapes;                // 752
    public TireEmissions4 Emissions;          // 224
    public int AeroCount; public Vector4 AeroOpenings;   // ActiveAeroState (MinimalHud.cs ~309-314)
}

public struct DashboardView                   // 124
{
    public DashboardValues29 Values;          // 29 float, indexés par DashboardSignalId
    public ulong AvailableMask;               // bit i = signal i disponible
}

public enum DashboardSignalId                 // jumelle de DashboardSignal (Physics/Dashboard/DashboardSignals.cs), mêmes valeurs ; Count = 29
{
    EngineRunning = 0, RevLimiter = 1, AbsActive = 2, TcActive = 3, PitLimiter = 4, PitSpeeding = 5, LowFuel = 6, EngineAlarm = 7,
    RainLight = 8, Rpm = 9, Gear = 10, SpeedKph = 11, UpshiftRpm = 12, FuelFraction = 13, FuelKg = 14, WaterTempC = 15, OilTempC = 16,
    TireTempMaxC = 17, TirePressureMaxBar = 18, BrakeTempMaxC = 19, AbsLevel = 20, TcLevel = 21, BrakeBiasFrontPercent = 22,
    ThrottleShape = 23, EngineMap = 24, LapDeltaSeconds = 25, StageState = 26, EngineDamage01 = 27, DamageWarning = 28
}
// Les noms de chaîne (« engineRunning »...) restent ceux de DashboardSignal : le manifeste `dashboardLights` les cite (SessionInfo.Vehicle.Visual).
// L'hôte renseigne aussi LapDeltaSeconds (StageStatus.DeltaSeconds) et StageState (0, 1, 2), que RacingGameRoot.cs ~264-265 ajoute aujourd'hui.

public struct StageView                       // 44
{
    public double ElapsedSeconds, DeltaSeconds, BestSeconds;   // StageStatus ; double comme le client (écart au contrat v1 : float)
    public float Progress01;                  // StageStatus.Progress
    public int CheckpointsPassed, CheckpointCount;
    public int State;                         // 0 non démarrée, 1 en cours (IsRunning), 2 terminée (IsFinished)
    public byte Flags;                        // bit 0 a un delta, bit 1 a un meilleur temps, bit 2 simulation active (GameHost.IsRunning, MinimalHud.cs ~306)
}

public struct WipersView                      // 52
{
    public int BladeCount;                    // 0 sans essuie-glaces ; 4 lames au plus
    public Vector4 YawRad, DriveAnglesRad, LiftRad;   // WiperPresentation, indice = lame (VehicleWiper.cs ~122-129)
}

public struct CameraView                      // 68
{
    public EngineTransform Pose;              // CameraPose.PositionIso, RotationIso : EngineCoordinates
    public float FovDegrees;                  // CameraPose.FovDegrees
    public int ViewIndex;                     // CameraRig.ViewIndex : 0 poursuite, 1 capot, 2 habitacle (ShowsInterior : ViewIndex == 2 et pas FreeActive)
    public float SeatForwardMeters, SeatUpMeters;    // SeatAdjustment (RacingGameRoot.cs ~275)
    public byte FreeActive, FreeFlying, LookingBack; // 0/1 (CameraRig.FreeActive, FreeFlying, IsLookingBack)
    public float FreeDistanceMeters, FreeElevationDegrees; public Vector3 FreePivot;   // caméra libre, repère moteur
}

public struct WeatherLookView                 // 64  WeatherLookState de WeatherLookModel.Compute sur la météo lissée, mêmes champs et même ordre
{
    public float SunEnergy; public Vector4 AmbientColor; public float AmbientEnergy, BackgroundEnergy; public Vector4 FogColor;
    public float FogSkyAffect, FogDensity; public byte AdjustmentEnabled; public float AdjustmentSaturation, OffRoadWetness;
}

public struct WeatherView                     // 120
{
    public float Rain01;                      // WeatherInputs.Rain lissée, 0 à 1 : RainParticles, pluie du pare-brise (RacingGameRoot.Presentation.cs ~75)
    public float RainRateMmPerHour;           // RainIntensity.ToMillimetersPerHour(Rain01 x 100) : VehicleView.SetRainRate
    public float HudIntensityPercent;         // WeatherTimeline.Evaluate(SimulatedSeconds).Intensity, 0 à 100, non lissée (HUD)
    public WeatherLookView Look;
    public int HudTrend, HudWaterLevel;       // (int) RainTrend, (int) TrackWaterLevel (RainHudStatus.Trend, Classify)
    public Utf8Text32 TireCompound;           // ReplayConditions.TireCompound ; vide = « pneus par défaut »
    public byte HudVisible;                   // 0 sans météo programmée ou (sèche sans eau) : pas de ligne de HUD
}

public struct ReplayView                      // 32
{
    public byte Active, UserPaused, Ended, AwaitingStart;
    public double TimeScale;                  // double : ReplayController.cs ~145 compare à 1e-9
    public long LatestTick; public double SimulationSeconds; public float StageProgress;
}

public struct InputsView                      // 28  commandes appliquées ; pendant un rejeu, commandes enregistrées du pas (ReplayController.cs ~115), Steering01 = 0
{
    public float SteeringWheelRadians, Steering01, Throttle01, Brake01, Clutch01, Handbrake01;
    public byte InputHudVisible, SuspensionHubVisible;   // ControlsService.InputHudVisible, SuspensionHubVisible
}

public struct GroundView { public uint SkidPointCount, RubberRevision, WaterRevision; }   // 12
```

`HostSurfaceKind` (int, jumelle de `SurfaceType`, comparée par scénario) : `TarmacDry` 0, `TarmacWet` 1, `Grass` 2, `Gravel` 3, `Sand` 4, `Dirt` 5, `Curb` 6. Le client lit `Dirt`, `Gravel`, `Sand`, `Grass`, `TarmacWet` (teinte de la poussière, `VehicleTireEmissions.cs` ~140) ; les autres valeurs prennent la teinte par défaut.

Tableaux `[InlineArray]` : `Wheels4`, `HubWheels4`, `TireShapes4`, `TireEmissions4` (4 éléments) ; `TireCells96` (96 `Vector2`) ; `DashboardValues29` (29 `float`) ; `ProfilePoints9` (9 `Vector2`).

Calculs de présentation qui passent à l'hôte, par prompt : `VehicleBodyMotion` (06) ; `TireDeformationVisualizer` et `TireHudProfile` (07 ; la géométrie mesurée sur le maillage du pneu arrive par `HostCommands.SetTireGeometry`, contrat-entrees) ; `WeatherLookModel` et `RainHudStatus` (10 ; la base sèche de la scène arrive par `HostCommands.SetWeatherBase`). Prompt 16 : les simulations de présentation qui ne lisent que des types de `Host` sont transcrites dans `RacingGame.Host.Presentation` (`src/RacingGame.Host/Presentation/`) et calculées dans le client : `DriverBodyDynamics`, `KeychainPendulumDynamics`, `WindowNetDynamics`, `WindscreenWater` (et `WindscreenDrops`, `WindscreenFilm`, `WindscreenGlass`), `DashboardLightsEngine` (jumelle `DashboardLightsConfiguration`, construite par `HostSettings.ReadDashboardLights`). `SkidMarkQueue` et `TrackRubberState` restent dans le solveur et la session : le client lit les points et la texture publiés (`HostBuffers`), la fixture de gomme passe par `GameHost.PaintRubberFixture`.

Retirés (jamais lus ou sans source) :
- racine v1 : `SpeedKph`, `EngineRpm`, `Throttle01`, `Brake01`, `Clutch01`, `StageSeconds`, `LapDeltaSeconds`, `StageState`, `Rain01`, `Wetness01` à la racine (ce qui est lu est dans un bloc) ; `WheelView.SpinRadians`, `SlipRatio`, `SlipAngleRadians` ;
- v2 jamais lus : `Dynamics.SpeedKph`, `LinearVelocity`, `ForwardSpeedMps` (le repli de vitesse de roue est calculé par l'hôte), `SuspensionHubWheel.CompressionMeters` et `SteeringRad`, `SuspensionHubSnapshot.RackMeters`, `TireEmission.HasContact`, `TireDeformation` brut (remplacé par `TireShapeView`), `WiperPresentation.MotorState`, `CameraView.InteriorFovDegrees` et `LookYawRad`, `WeatherView.Wetness01` et `Flags` (`Look.OffRoadWetness` porte l'humidité du sol, `HudVisible` remplace `Flags`) ;
- entrées du client vers l'hôte, donc hors image : `HeadOffset`, `HeadPitchDownRad`, `HeadRollLeftRad`, `SideMirrors` (`AnchorsCommand`, contrat-entrees).

Exceptions « champ non lu par le client » (consommés par le rejeu, le pont natif, les scénarios ou un autre moteur) :
- `Version`, `AttemptId`, `Tick`, `SimulatedSeconds` ;
- `Wheels[i].Hub` : Godot place les roues par les nœuds de son modèle, la pose du moyeu sert un client Unreal (scénario `VerifyUnrealReference`) ;
- `Dashboard.Values` et `AvailableMask`, 29 signaux : le manifeste `dashboardLights` désigne un signal par son nom, n'importe lequel peut être lu ;
- `Camera.FreeDistanceMeters`, `FreeElevationDegrees`, `FreePivot`, `FreeFlying` : lus par `tools/verify_free_camera.gd` via `ChaseCamera` ;
- `Replay.Active` : le client sait déjà s'il rejoue, le client factice (prompt 18) le lit.
- `Damage.CrushMeters`, `EngineDamage01`, `CoolantFraction01`, `RackOffsetRad`, `BrokenWheelMask`, `EngineSeized`, `DamageWarning` et `Ground.SkidPointCount` : le client Godot ne lit que `ZoneWeight01`, `SplitterDetached`, `WingDetached` et la longueur de `HostBuffers.SkidPoints` ; les autres décrivent l'état à un client natif, et les tailles de `DamageView` (100) et de `FrameView` (3428) sont figées par `host : frameview`.

Champs que la session factice (10 s, pluie, collision, reset, pilote scripté) laisse à 0, avec la raison (liste du scénario « frontière : champs consommés ») : postcombustion, fumée de gomme (glissement sec prolongé), aérodynamique active (aucune voiture du dépôt), écart, meilleur temps et points de contrôle (tour ou point au-delà de 10 s), dégâts de moteur, de crémaillère, d'aileron et de moteur serré (choc sans rupture), siège et regard arrière (profil, périphérique), les huit champs de `Replay` (aucun rejeu joué), `Inputs.Steering01` à `Handbrake01` (le pilote scripté court-circuite les périphériques).

## HostBuffers (variables)

```csharp
public sealed class HostBuffers   // valable jusqu'au Tick suivant
{
    public ReadOnlySpan<SkidPointView> SkidPoints { get; }   // inchangé
    public ReadOnlySpan<byte> RubberTexture { get; }         // texture prête : largeur, hauteur, format dans RubberTextureInfo (prompt 11)
    public ReadOnlySpan<byte> WaterTexture { get; }          // idem
}
```
La géométrie fixe de la superposition (maillage, dépendant seulement de la piste) passe par `SessionInfo.Stage` (contrat-chargement).

## Cas de référence

- Chaque scénario d'équivalence (contrat-frontiere) fixe ses valeurs sur le code actuel avant la migration.
- Tailles : celles de la disposition (`Unsafe.SizeOf<FrameView>()` = 3428 octets, 3388 au prompt 01 puis +40 au prompt 09), écrites par le prompt 03 dans le scénario `host : frameview` ; un écart de relevé corrige ce contrat.
