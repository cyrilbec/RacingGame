# Contrat — FrameView v2

Lu par les prompts 01, 03, 06 à 12, 18. Fichiers : `src/RacingGame.Host/FrameView.cs` (blocs dans `FrameView.*.cs`), `FrameViewBuilder*.cs`, `HostBuffers.cs`. Remplace le contrat v1 du plan 19 (archivé).

## Règles (inchangées)

- `struct` `[StructLayout(LayoutKind.Sequential, Pack = 4)]`, sans référence managée (`RuntimeHelpers.IsReferenceOrContainsReferences<FrameView>() == false`). `float`, `double`, `int`, `uint`, `long`, `byte`, `Vector2/3/4`, `Quaternion`, structs ci-dessous, tableaux par `[InlineArray(n)]`. Pas de `bool` (`byte` 0/1), pas d'`enum` implicite (`int`). Texte : `Utf8Text32`, `[InlineArray(32)] byte`, terminé par 0.
- Positions, directions, rotations converties par `EngineCoordinates` ; unités SI (angles en rad, `Mm` ou `C` en suffixe quand ce n'est pas SI).
- `Version` = 2 écrite à chaque remplissage (prompt 03). Pendant le plan 22 (aucun consommateur externe), un prompt peut ajouter un champ en fin de bloc sans changer la version : il l'inscrit alors dans ce contrat. Après le plan : version suivante, champ en fin de bloc.
- `Fill` sans allocation ; `Tick` 0 octet ; tailles vérifiées par scénario (`Unsafe.SizeOf`).
- Un champ sans source dans la publication n'existe pas (pas de champ à 0). Un champ jamais lu par le client est retiré, sauf exception ci-dessous.

## Disposition (ordre figé ; les types marqués « à relever » sont complétés par le prompt 01)

```csharp
public struct FrameView
{
    public const uint CurrentVersion = 2;
    public uint Version, AttemptId; public long Tick; public double SimulatedSeconds;
    public EngineTransform Body;
    public Wheels4 Wheels;            // WheelView : Hub, SteerRadians, SuspensionMeters, AngularSpeedRadPerSec, CamberRad
    public DynamicsView Dynamics;
    public TyresView Tyres;
    public DashboardView Dashboard;
    public StageView Stage;
    public DamageView Damage;         // inchangé (plan 19)
    public WipersView Wipers;
    public CameraView Camera;
    public WeatherView Weather;
    public ReplayView Replay;
    public InputsView Inputs;
    public GroundView Ground;         // SkidPointCount, RubberRevision, WaterRevision (inchangé)
}
```

| Bloc | Champs | Source (client actuel) |
|---|---|---|
| `WheelView` | `Hub` (`EngineTransform`), `SteerRadians`, `SuspensionMeters`, `AngularSpeedRadPerSec` (vitesse mesurée, sinon vitesse avant ÷ rayon de roue), `CamberRad` (déjà signé : valeur publiée × −1 roue gauche, × +1 roue droite, comme `VehicleView.cs` ~353) | `WheelSpeedsRadPerSec`, `WheelCamberAnglesRad` |
| `DynamicsView` | `SpeedKph`, `EngineRpm`, `Gear` (int), `LinearVelocity` (repère moteur), `ForwardSpeedMps`, `CenterOfMassOffset` (`Vector3`, repère caisse), `BackfireActive`, `BrakeLightOn` (byte), `Motion` (`BodyMotionView` : force spécifique et validité, à relever), `Hub` (`SuspensionHubView` : 4 roues × points de la biellette, ~1,3 ko, avec drapeau de présence, à relever) | `VehicleState`, `VehicleBodyMotion`, `SuspensionHubSnapshot` |
| `TyresView` | `TemperatureC`, `PressureBar`, `Wear01`, `BrakeDiscTemperatureC`, `OptimalTemperatureC`, `FlatSpotDepthMm` (`Vector4` roues AvG, AvD, ArG, ArD), `Presence` (masque de byte : températures, pression, cellules, déformation, émissions), `Cells` (`[InlineArray(96)] Vector2`, 3 voies × 8 secteurs par roue), `Deformation[4]` (`InContact` byte + 4 float, forme déjà calculée par `TireDeformationVisualizer`), `Emissions[4]` (5 masses cumulées `double`, vitesse d'éjection `Vector3`, `Surface` int), `Aero` (`Count` int + `Openings` `Vector4`) | `VehiclePresentation.Tire*`, `TireCells`, `TireDeformations`, `TireEmissions`, `ActiveAero` |
| `DashboardView` | `Values` (`[InlineArray(29)] float`), `AvailableMask` (`ulong`), indexées par `DashboardSignalId` (énumération jumelle de `DashboardSignal`, mêmes noms et valeurs) | `DashboardSignals` |
| `StageView` | `ElapsedSeconds` (double), `DeltaSeconds` (float), `BestSeconds` (float), `Progress01`, `CheckpointsPassed`, `CheckpointCount`, `State` (0 non démarrée, 1 en cours, 2 terminée), `Flags` (a un delta, a un meilleur temps) | `StageStatus` |
| `WipersView` | `BladeCount`, `YawRad`, `DriveAnglesRad`, `LiftRad` (tableaux de 4 lames au plus, à relever) | `VehiclePresentation.Wipers` |
| `CameraView` | `Pose` (`EngineTransform`), `FovDegrees`, `InteriorFovDegrees`, `ViewIndex` (int), `Seat` (`Vector3`), `FreeActive`, `LookingBack` (byte), `LookYawRad`, `HeadOffset` (`Vector3`), `HeadPitchDownRad`, `HeadRollLeftRad`, `SideMirrors` (2 poses, à relever) | `CameraRig` |
| `WeatherView` | `Intensity01`, `RainRateMmPerHour`, `Wetness01`, `Look` (sortie de `WeatherLookModel.Compute` déjà lissée : nuages, pluie, sol, à relever), `HudTrend` (int), `HudWaterLevel` (int), `TireCompound` (`Utf8Text32`), `Flags` (météo présente, sec) | `Weather`, `Water`, `Conditions`, `RainHudStatus` |
| `ReplayView` | `Active`, `UserPaused`, `Ended` (byte), `TimeScale`, `LatestTick`, `SimulationSeconds`, `StageProgress` | `Replay` |
| `InputsView` | `SteeringWheelRadians` (volant appliqué), `Steering01`, `Throttle01`, `Brake01`, `Clutch01`, `Handbrake01` | `InputHud` |
| `GroundView` | `SkidPointCount`, `RubberRevision`, `WaterRevision` | `HostBuffers` |

Retirés (jamais lus ou sans source) : `SpeedKph` et `EngineRpm` au niveau racine (déplacés dans `Dynamics`), `Throttle01`, `Brake01`, `Clutch01`, `StageSeconds`, `LapDeltaSeconds`, `StageState`, `Rain01`, `Wetness01` à la racine, `WheelView.SpinRadians`, `SlipRatio`, `SlipAngleRadians`.

Exceptions « champ non lu par le client » (consommés par le rejeu, le pont natif ou les scénarios) : `Version`, `AttemptId`, `Tick`, `SimulatedSeconds`. Le prompt 01 ajoute ici toute autre exception motivée.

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
- Tailles : relevées par le prompt 03 (`Unsafe.SizeOf<FrameView>()` ≈ 4 à 5 ko), écrites dans le scénario `host : frameview`.
