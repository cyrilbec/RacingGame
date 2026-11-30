# Contrat — chargement (SessionInfo)

Lu par les prompts 01, 04, 05, 09, 11, 18. Fichiers : `src/RacingGame.Host/SessionInfo*.cs`, `GameHost.Info.cs`.

## Règles

- `GameHost.Info` (type `SessionInfo`) est lu une fois après `Start`, valable jusqu'à `Dispose`. DTO immuables (`record`, tableaux en lecture seule) ; aucun type de `Physics`, `Session`, `Frontend`, `Controls`. Positions et directions déjà converties par `EngineCoordinates`, unités SI.
- Le client n'ouvre plus de manifeste physique : il assemble ses nœuds depuis `SessionInfo`. Le manifeste `vehicle.json` reste lu par l'hôte ; la section visuelle (`visual`, ancrages, écran de tableau de bord, voyants, essuie-glaces, cockpit) est copiée dans `SessionInfo.Vehicle.Visual` sous forme de DTO.
- Contenu fourni par le client à l'hôte (`HostContent`, déclaré dans `RacingGame.Host`) : lecture d'octets et listage par chemin relatif au package, dossier utilisateur, identifiant du moteur (`HostEngine` : `Godot`, `Unreal`, `Unity`) ; l'hôte l'adapte aux types de `Frontend`. Le client n'importe ni `IContentStore` ni `EngineCoordinates`.

## Disposition (relevée au prompt 01 dans `VehicleAssembler`, `RacingGameRoot._Ready`, `RubberOverlay`, `VehicleView*`, `MinimalHud`)

Chemins relatifs à `src/RacingGame.Client`. `VehicleSpecs`, `StageSetup`, `VehiclePackageDefinition` : `src/RacingGame.Physics/Configuration`, `RacingGame.Session`. Longueurs en mètres, angles en radians. Prompts : 04 véhicule, 05 piste et contenu, 09 essuie-glaces et dégâts, 11 gomme et eau.

| Champ de `SessionInfo` | Origine | Lu par |
|---|---|---|
| `Vehicle.Id`, `Vehicle.DisplayName` | `VehiclePackageDefinition.Id`, `DisplayName` | `Vehicle/VehicleSelectionMenu.cs` (catalogue : prompt 15) |
| `Vehicle.Dynamics.WheelRadiusMeters` | `VehicleSpecs.WheelRadiusMeters` | `Vehicle/VehicleView.cs`, `VehicleView.Wheels.cs` |
| `Vehicle.Dynamics.FrontWheelRadiusMeters` | `VehicleSpecs.FrontWheelRadiusMeters` (= arrière sans clé) | `Vehicle/VehicleView.cs`, `VehicleView.Wheels.cs`, `VehicleTireEmissions.cs` |
| `.WheelbaseMeters`, `.FrontAxleOffsetMeters`, `.RearAxleOffsetMeters`, `.FrontTrackMeters`, `.RearTrackMeters` | `VehicleSpecs` (mêmes noms) | `Vehicle/VehicleView.cs`, `VehicleView.Wheels.cs`, `VehicleView.Cockpit.cs` |
| `.CenterOfMassHeightMeters`, `.CenterOfMassLateralOffsetMeters`, `.CenterOfMassFromAxleMidpointMeters` | `VehicleSpecs` (mêmes noms) | `Vehicle/VehicleView.cs`, `VehicleView.Wheels.cs`, `VehicleView.Cockpit.cs` |
| `.SuspensionTravelFrontMeters`, `.SuspensionTravelRearMeters` | `VehicleSpecs.GetSuspension(front).TravelMeters` | `Vehicle/VehicleView.Wheels.cs` ~121 |
| `.StaticSagMeters` | `GameHost.StaticSagMeters` (`Composed.StaticSagMeters`) | `RacingGameRoot.cs` ~181 (`car.Bind`) |
| `.SteeringRatio`, `.MaxRoadWheelAngleRad` | `VehicleSpecs.SteeringRatio`, `EffectiveMaximumRoadWheelAngleRadians` | `RacingGameRoot.cs` ~179-180 |
| `.EngineIdleRpm`, `.EngineRedlineRpm` | `VehicleSpecs` (mêmes noms) | `Assembly/VehicleAssembler.cs` ~23, `Vehicle/VehicleView.cs` ~327 |
| `.WaterAlarmC`, `.OilAlarmC` | `VehicleSpecs.EngineThermal` ?? `EngineThermalSpecs.DefaultWaterAlarmC`, `DefaultOilAlarmC` (valeur résolue) | `Assembly/VehicleAssembler.cs` ~24-25 |
| `.FuelCapacityKg`, `.FuelDensityKgPerLiter` | `VehicleSpecs.FuelCapacityKg`, `GameHost.FuelDensityKgPerLiter` | `Assembly/VehicleAssembler.cs` ~26, `RacingGameRoot.cs` ~267 |
| `.PitLimitKph` | `VehicleSpecs.PitLimiter?.SpeedLimitKph` ?? `PitLimiterSpecs.DefaultSpeedLimitKph` (valeur résolue) | `Assembly/VehicleAssembler.cs` ~26 |
| `.EngineMapNames[]` | `VehicleSpecs.Cockpit?.EngineMaps[].Name` | `Assembly/VehicleAssembler.cs` ~27 |
| `.ForwardGearCount` | `GameHost.ForwardGears` (`Definition.Physics.Gearbox.ForwardRatios.Count`) | `RacingGameRoot.cs` ~236 (`ControlsScreen.Open`) |
| `.Spawn.Position`, `.Spawn.Rotation` | `GameHost.Spawn` (`VehicleSpawn`), converti par `EngineCoordinates` | `RacingGameRoot.cs` ~183-184 |
| `.DamageZones[10]` (`MaxCrushMeters`), `.HasDamageSpecs` | `VehicleSpecs.Damage?.Zone(z).MaxCrushMeters` (0,4 sans section : valeur par défaut du client) | `Vehicle/VehicleDamageVisualizer.cs` ~24 |
| `Vehicle.Visual.Model` | `VehicleVisualConfiguration.Scene` (chemin relatif au package) | `Vehicle/VehiclePackageLoader.cs` ~10-17 |
| `.ImportedWheelRadiusMeters` | `VehicleVisualConfiguration.ImportedWheelRadiusMeters` | `Assembly/VehicleAssembler.cs` ~20 |
| `.ImportedFrontWheelRadiusMeters` | `VehicleVisualConfiguration.ResolveImportedFrontWheelRadiusMeters()` (clé facultative, sinon rayon importé) | `Assembly/VehicleAssembler.cs` ~22 |
| `.Nodes` (`Harness`, `WindowNet`, `CenterMirror`, `Windshield`, `SideMirrors[]`, `RearCameraScreen`) | `VehicleVisualConfiguration.Nodes` | `Vehicle/VehicleView.cs` ~233, `VehicleHarness.cs`, `VehicleWindowNet.cs`, `VehicleMirrors.cs` |
| `.CenterMirror` (`IsCamera`, `YawDegrees`, `PitchDegrees`) | `CenterMirrorMode`, `CenterMirrorYawDegrees`, `CenterMirrorPitchDegrees` | `Vehicle/VehicleView.cs` ~233, `VehicleMirrors.cs` |
| `.Keychain` (activé, modèle, longueur, masse, amortissement, ressort, torsion, contact) | `VehicleKeychainConfiguration` copié, `ToSettings()` appliqué par l'hôte | `Vehicle/VehicleKeychain.cs` |
| `.TireDeformation` (`Enabled`, `TireMeshes[4]`) | `VehicleTireDeformationConfiguration` (les gains vont à l'hôte, qui calcule la forme : prompt 07) | `Vehicle/VehicleTireDeformation.cs` |
| `.Wipers` (par lame : `Node`, `PivotMarker`, `SweepAngleDeg`, `RestAngleDeg`, `PhaseDeg`, `RadiusMeters` ; `Motor.Marker`) | `VehicleWipersConfiguration` (partie géométrie ; moteur et friction restent à l'hôte) | `Vehicle/VehicleWiper.cs` ~52 (prompt 09) |
| `.RainLight` (`Node`, `Mode`, `FrequencyHz`) | `VehicleRainLightConfiguration` | `Vehicle/VehicleView.Wheels.cs` ~195-210 |
| `.CabinLighting` (`Center`, `Size`, `AmbientRgb`, `AmbientEnergy`, `ReflectionIntensity`, `Enabled`) | `VehicleCabinLightingConfiguration` | `Vehicle/VehicleView.Cockpit.cs` ~218-235 |
| `.DashboardLights` (`MasterSignal`, intensités, éléments : type, nœuds, signal, seuils, couleurs, clignotement, priorité) | `DashboardLightsConfiguration` copié, noms de signaux inchangés | `Vehicle/VehicleDashboardLights.cs`, `VehicleView.Dashboard.cs` |
| `.DashboardDisplay`, `.LapTimerDisplay` (nœud, taille en pixels, UV, mise en page, pages, première page) | `DashboardDisplayConfiguration` copié | `Vehicle/VehicleDashboardDisplay.cs`, `VehicleView.Dashboard.cs` |
| `Stage.Id` | `GameHost.StageId` | `RacingGameRoot.cs` ~104 (`StageCatalog.LoadVisual`) |
| `Stage.RoadLengthMeters` | `StageSetup.Course.Road.Length` | `Track/RubberOverlay.cs` ~39 |
| `Stage.OverlayMesh` (`Positions`, `Normals`, `Uvs`, `Indices`) | `RubberOverlayGeometry.Build(Terrain.Triangles, Course.Road)`, calculé par l'hôte, positions et normales converties | `Track/RubberOverlay.cs` ~42, ~125-141 (prompt 11) |
| `Stage.Rubber` (`StationCells`, `LateralCells`, `HalfWidthMeters`), `Stage.Water` (`StationCells`, `LateralCells`, `WetnessReferenceMeters`), absents sans état de gomme ou d'eau | `TrackRubberState.Grid`, `TrackWaterState.Layout`, `Settings` | `Track/RubberOverlay.cs` ~98-185 (prompt 11) |

Retirés de la disposition v1 du plan : `Vehicle.Wheels[4]` (largeur de pneu, géométrie, profil `TireHudProfile` : le client n'en lit aucune, la forme et le profil du HUD sont publiés par l'hôte, contrat-frameview), `Vehicle.Dynamics` « masse volumique du carburant » séparée (incluse), « répartition de frein par défaut » et « affaissement » hors `StaticSagMeters` (aucune lecture client), `Conditions` (le client ne lit que la météo et le composé du HUD : `Weather.HudVisible`, `TireCompound` de `FrameView`) et `Cockpit` (réglages de commandes : `HostSettings`, prompt 14, plan 23).

Entrées du client que l'hôte attend après la construction de la scène (contrat-entrees, `HostCommands`) : `SetWipers` (`WiperSpecs` résolus sur le modèle, remplace `HostOptions.WiperSpecsProvider`, prompt 09), `SetTireGeometry` (prompt 07), `SetWeatherBase` (prompt 10).

Reste hors `SessionInfo` : le rejeu à ouvrir (`ReplayFile`, `ReplayVerdict`, prompt 15), les catalogues de véhicules et de spéciales de `VehicleSelectionMenu` (prompt 15), le décor de la spéciale (scène Godot `StageCatalog.LoadVisual`, lue par le client via `HostContent`).

Tout champ ajouté à `SessionInfo` cite sa lecture actuelle dans un commentaire `///` d'une ligne (fichier client, ligne).

## Cas de référence

Scénario « frontière : équivalence chargement » : pour le véhicule et la spéciale par défaut, chaque nombre de `SessionInfo` égale la valeur lue aujourd'hui par le client dans `VehicleSpecs`, `StageSetup` et `VehiclePackageDefinition` (égalité exacte pour les `float` copiés).
