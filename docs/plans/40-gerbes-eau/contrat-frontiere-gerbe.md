# Contrat — publication de la gerbe (physique → hôte → client)

## Lecture côté session (aucun changement du pas)

- `VehicleStepResult` (`src/RacingGame.Physics/Contracts/IVehicleStepSource.cs` ~26) : propriétés `init` `Vector4 WaterSprayKgPerS` et `Vector4 WaterDepthMeters` (roues AVG, AVD, ARG, ARD ; 0 sans contact). `VehicleSimulator.Advance` les remplit : `TireEmission.Rates(w).WaterSprayKgPerS` et la profondeur publiée par `WheelTelemetry.WaterDepthMeters` (même source, `VehicleSimulator.cs` ~408). `VehicleStepResult.From(frame)` : zéros.
- `OpponentState` (`src/RacingGame.Session/OpponentState.cs`) : mêmes deux propriétés `init`, copiées par `From(in VehicleStepResult)` ; `From(in VehicleFrame)` : zéros.
- Joueur : `PublishedStep.Telemetry` (`FrontLeft…RearRight` : `Emission.WaterSprayKgPerS`, `WaterDepthMeters`) et vitesse de l'état interpolé.
- Empreinte du solveur et « 0 octet par pas » inchangés (lecture seule) ; pas d'incrément de `SolverRevision`.

## Hôte : `SprayPublisher` (`src/RacingGame.Host/SprayPublisher.cs`, `internal sealed`)

- Possède un `SprayPlume` et un `SprayCarInput[SprayPlume.MaxCars]` préalloué. `Reset()` appelé avec `_opponentPublisher.Reset()` (`GameHost.Tick.cs` ~91) ; `Fill(...)` appelé juste après `_opponentPublisher.Fill` (~112), avec le pas publié le plus récent, `AdvancedSeconds` et `EngineCoordinates`.
- Voiture 0 = joueur, `i + 1` = adversaire `i`. Émetteur arrière (repère de `PositionMeters`) : `(−RearAxleOffsetMeters − R_AR, 0, R_AR)` avec `R_AR = WheelRadiusMeters` de `VehicleDynamicsInfo` (`SessionInfo.Vehicle`, `SessionInfo.Opponents[i]`) ; signe de l'axe vérifié sur le placement des roues arrière de `VehicleView.Wheels.cs`.
- Pare-brise du joueur (même repère) : `(FrontAxleOffsetMeters − 0,9, 0, 0,9)` ; `WindscreenSprayKgPerM2PerS = WindscreenIntake(point, vitesse du joueur, excludedCar: 0)`.
- Sélection des bouffées publiées : voitures triées par distance au joueur (tri par insertion, sans allocation), bouffées de la plus ancienne à la plus récente, ignorées au-delà de 200 m du joueur, jusqu'à `MaxSprayPuffs`.

## `FrameView` (repère moteur par `EngineCoordinates` ; `CurrentVersion` + 1 ; en-tête natif régénéré)

```
public struct SprayWheelView { public float BowKgPerS; public float JetKgPerS; }
[InlineArray(4)] public struct SprayWheelViews
public struct SprayCarView { public SprayWheelViews Wheels; public Vector3 Velocity; }      // m/s
[InlineArray(FrameView.MaxSprayCars)] public struct SprayCarViews                           // MaxSprayCars = 32
public struct SprayPuffView { public Vector3 Position; public float RadiusMeters; public float OpticalDepth; public int Car; }
[InlineArray(FrameView.MaxSprayPuffs)] public struct SprayPuffViews                         // MaxSprayPuffs = 512
FrameView : SprayCarViews SprayCars; SprayPuffViews SprayPuffs; int SprayPuffCount; float WindscreenSprayKgPerM2PerS;
```

- `RadiusMeters` = σ de la bouffée ; `OpticalDepth` comme `SprayPuff`.
- « frontière : champs consommés » (`FrontiereClientScenarios.cs`, dictionnaires `ZeroAllowed` et `ReadElsewhere` ~305-330) : ces champs valent 0 au sec dans la session factice → ajoutés à `ZeroAllowed` ; tant qu'un prompt suivant ne les lit pas, aussi à `ReadElsewhere`, avec le commentaire `plan 40 : lu au prompt NN`. Les prompts 04 et 05 retirent ces dernières.

## Scénarios headless (prompt 03)

- « gerbe : publication des adversaires » : piste plate mouillée (1 mm), un adversaire à 100 km/h ; `OpponentState.WaterSprayKgPerS` égal aux débits du solveur adverse ; `FrameView.SprayCars[1].Wheels[w].JetKgPerS > 0` ; `SprayPuffCount > 0` après 1 s ; 0 octet alloué par `SprayPublisher.Fill` ; au sec, tout vaut 0.
