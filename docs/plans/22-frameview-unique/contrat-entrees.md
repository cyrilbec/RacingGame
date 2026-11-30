# Contrat — entrées et événements

Lu par les prompts 12 à 14. Fichiers : `src/RacingGame.Host/HostCommands.cs`, `HostEvents.cs`, `HostSettings*.cs`, `GameHost.cs`.

## Règles

- Thread : tout appel depuis le thread du moteur uniquement (règle « Threads » de `docs/ARCHITECTURE.md`) ; aucun verrou ajouté ; aucune allocation par image dans le chemin courant (`Tick`, `TryDequeueEvent`, lecture d'état).
- Types : structs, DTO et énumérations déclarés dans `RacingGame.Host` (jumelles des types de `Controls`, `ForceFeedback`, `Session`, `Camera` quand elles existent, comparées par scénario). Aucun type de ces projets dans une signature publique.
- Chaque surface est une façade mince sur les types existants (`ControlsService`, `ReplayDirector`, `CameraRig`) ; aucune règle nouvelle, aucune copie de logique.

## HostCommands (client → hôte, ponctuel)

| Méthode | Remplace | Note |
|---|---|---|
| `Send(HostAction)` | `GameHost.SendAction` | valeurs 0 à 13 inchangées |
| `SetFocused(bool)`, `NotifyKey(int, long)` | `SetFocused`, `NotifyKeyPress` | |
| `SetFreeCamera(in FreeCameraCommand)` | `SetFreeCameraInput` | DTO jumeau de `FreeCameraInput` |
| `SetViewer(in ViewerCommand)` | `SetViewerPose` | DTO jumeau de `ViewerPose` |
| `SetAnchors(in AnchorsCommand)` | `Anchors` (écriture) | ancrages, rétroviseurs et tête lus par le client dans sa scène (détail plus bas) |
| `Replay(in ReplayCommand)` | écritures de `ReplayController` | pause, vitesse, saut, sortie |
| `SetTimeScale(float)` | `TimeScale` | |

## HostEvents (hôte → client, file)

`bool TryDequeueEvent(out HostEvent e)` : `HostEvent` plat (`Kind` int, `Action` int, `Value` float, `Text` `Utf8Text32`). Remplace `TryDequeueAction`, `Notice`, `CockpitMessage` ; les durées d'affichage restent dans le client.

## HostSettings (réglages et menus, prompt 14)

Façade DTO mince sur `ControlsService.Cockpit` et les magasins existants, pour `VehicleSelectionMenu`, `WeatherMenuSettings`, `RubberLevelSettings`, `FreeCameraSettings`, `VehicleUserSettings`, `LegacySettingsImporter` : réglages utilisateur par véhicule, caméra libre, réglages météo et gomme, catalogues de véhicules et de spéciales, rejeu au démarrage (`ReplayConditions` jumelle). Le prompt 13 relève les membres appelés par ces fichiers (« Acquis » du prompt 13).

`HostControls` (périphériques, profils, liaisons, calibration, télémétrie FFB) et le projet `RacingGame.Host.Platform` relèvent du plan 23 ; d'ici là, `ControlsHost`, `ControlsScreen*`, `ForceFeedbackPanel`, `ForceFeedbackGraph` gardent leurs accès, listés au cliquet.

## Membres appelés par le client (relevé du prompt 01)

Chemins relatifs à `src/RacingGame.Client`. « Reste » : accès conservé au cliquet jusqu'au plan 23.

### `GameHost`

| Membre | Appelé par | Devient | Prompt |
|---|---|---|---|
| `Create(HostOptions)`, `Compose`, `Start`, `Dispose` | `RacingGameRoot.cs` ~74, ~126, ~211 | inchangés (`HostOptions` perd `WiperSpecsProvider`, `Conditions`, `RubberLevel` au profit de DTO) | 09, 14 |
| `Tick(double, ref FrameView)`, `Buffers` | `RacingGameRoot.cs` ~248-251 | inchangés | 03 |
| `Presented` | `RacingGameRoot.cs` ~254-262 (`Latest`, `Vehicle`, `AttemptChanged`) | `FrameView` ; `AttemptChanged` : le client compare `FrameView.AttemptId` | 06 à 12 |
| `Specs`, `StaticSagMeters`, `FuelDensityKgPerLiter`, `ForwardGears`, `Spawn`, `StageId`, `Stage` | `RacingGameRoot.cs` ~104, ~178-184, ~236, ~267 ; `Assembly/VehicleAssembler.cs` | `SessionInfo` | 04, 05 |
| `Weather`, `Water`, `Conditions` | `RacingGameRoot.cs` ~250, ~272 ; `RacingGameRoot.Presentation.cs` ~52-69 | `FrameView.Weather` | 10 |
| `Rubber`, `Water` (grilles) | `RacingGameRoot.cs` ~165-167 ; `Track/RubberOverlay.cs` | `SessionInfo.Stage` et `HostBuffers` | 11 |
| `Replay` (`ReplayStatus`) | `Gameplay/ReplayController.cs` ~115, ~145 | `FrameView.Replay` | 12 |
| `Camera` (`CameraRig`), `Anchors` (écriture) | `RacingGameRoot.cs` ~212, ~285, ~288 ; `Gameplay/ChaseCamera*.cs` | `FrameView.Camera`, `HostCommands.SetAnchors` | 12 |
| `IsRunning` | `RacingGameRoot.Presentation.cs` ~29 | `FrameView.Stage.Flags` bit 2 | 08 |
| `SetFreeCameraInput`, `SetViewerPose` | `RacingGameRoot.cs` ~287-291 | `HostCommands.SetFreeCamera`, `SetViewer` | 13 |
| `SendAction(HostAction)` | `RacingGameRoot.cs` ~235, ~240 ; `Gameplay/ReplayController.cs` ~131-151 ; `ControlsUi/ControlsScreen.cs` (délégué) | `HostCommands.Send` | 13 |
| `TryDequeueAction`, `Notice`, `CockpitMessage` | `RacingGameRoot.cs` ~252, ~213-214 | `TryDequeueEvent` | 13 |
| `Controls` (`ControlsService`) | `RacingGameRoot.cs` ~215 ; `Gameplay/ReplayController.cs` ~127 | reste (sauf `Cockpit` : prompt 14) | plan 23 |
| `NotifyKeyPress`, `SetFocused` | `Controls/ControlsHost.cs` ~94-100 (par `ControlsService`, pas `GameHost`) | `HostCommands.NotifyKey`, `SetFocused` | 13 |

### `ControlsService` et `ControlsHost` (relais Godot)

| Membre | Appelé par | Devient | Prompt |
|---|---|---|---|
| `InputHud` (`InputHudState`), `InputHudVisible`, `SuspensionHubVisible` | `RacingGameRoot.Presentation.cs` ~13-23, ~47 | `FrameView.Inputs` | 08 |
| `LookDirection` | lu par `GameHost.Tick` seul | aucun appel du client | |
| `Cockpit` : `Current` (`VehicleUserSettings`), `CenterMirrorAdjustable` (écriture), `CameraSettingsChanged` | `RacingGameRoot.cs` ~215, ~296-305 | `HostSettings` (vehicle), événement `HostEvent` | 14 |
| `Cockpit` : `AdjustCockpit`, `AdjustSeat`, `SetMirror` | `Controls/ControlsHost.cs` ~134-140 (API de vérification) | `HostSettings` | 14 |
| `Cockpit` : `SetInteriorFov`, `ResetFov`, `ResetSeat`, `SetViewMotion`, `SetDamageMode`, `SetMirror`, `SetMirrorCustom`, `ResetMirrors` | `ControlsUi/ControlsScreen.cs` ~256-390 | `HostSettings` (vehicle) | 14 |
| `ReloadVehicleSettings` | `Controls/ControlsHost.cs` ~119 | `HostSettings` | 14 |
| `Update`, `Flush`, `Dispose`, `AddBackend`, constructeur et `ControlsServiceOptions` | `Controls/ControlsHost.cs` ~54-100 | reste | plan 23 |
| `ActiveProfile` (`Transmission`), `GearDiagnostic`, `IsEditing`, `BeginEditing`, `EndEditing`, `Apply`, `Library`, `Devices`, `Samples`, `SimulationRate`, `ForceFeedbackRate`, `Feedback`, `FeedbackStatus`, `InputStatus`, `LoopMetrics`, `ProfileNotice`, `Set*`, `StartFeedbackTest`, `StopFeedbackTest`, `GetFeedbackStatus`, `ConfirmGearPosition`, `EngagedGear`, `RequestedGear`, `IsGearConfirmationRequired`, `DuplicateActiveProfileNamed`, `IsFocused` | `Controls/ControlsHost.cs` ~31-120 ; `ControlsUi/ControlsScreen*.cs` ; `Gameplay/ForceFeedbackPanel.cs`, `ForceFeedbackGraph.cs` ; `RacingGameRoot.Presentation.cs` ~17-27 | reste (`HostControls`) | plan 23 |

### `ReplayDirector` (appelé par l'hôte seul ; le client agit par `HostAction`)

| Membre | Déclenché par | Prompt |
|---|---|---|
| `TogglePause`, `SpeedUp`, `SpeedDown`, `Restart` | `HostAction.ReplayTogglePause`, `ReplaySpeedUp`, `ReplaySpeedDown`, `ResetAttempt` (`Gameplay/ReplayController.cs` ~131-151) | 13 |
| `Status` (`UserPaused`, `Ended`, `TimeScale`, `SimulationSeconds`, `LatestTick`, `StageProgress`, `AwaitingStart`) | `FrameView.Replay` | 12 |
| `Speeds`, `StepCount`, `SetSpeed` | `ReplayController` lit `StepCount` et les vitesses dans son propre `ReplayFile` ; `DurationSeconds` n'est lu nulle part | 14 |

### `CameraRig` appelé par `ChaseCamera` (le client ne le tient plus après le prompt 12)

| Membre | Devient | Prompt |
|---|---|---|
| lecture : `ViewIndex`, `View`, `FovDegrees`, `Seat`, `LookYawRadians`, `IsLookingBack`, `FreeActive`, `FreeFlying`, `FreeDistanceMeters`, `FreeElevationDegrees`, `FreePivotIso`, `FreeDescription`, `InteriorFovDegrees` | `FrameView.Camera` ; `LookYawRadians`, `FreeDescription`, `InteriorFovDegrees` sans lecteur hors `ChaseCamera` : retirés | 12 |
| écriture : `ToggleView`, `ToggleFreeCamera`, `FreeToggleCarFrame`, `FreeToggleMode`, `ResetFreeCamera`, `ResetPresentation`, `FreeLook`, `FreePan`, `FreeZoom`, `FreeAdjustFov`, `FreeAdjustFlySpeed`, `FreeAddAngles`, `FreeFly`, `FreeSnap`, `FreeSetMode`, `Seat`, `InteriorFovDegrees`, `LookDirection`, `GroundHeightIso` (délégué de hauteur du sol), `ConsumeListenerReset`, `FreeCameraNotice` (événement), `PresentFree` | `HostCommands.SetFreeCamera` (`FreeCameraCommand` : bascules, souris, vol, angles) et événements ; `GroundHeightIso` est répondu par l'hôte (`Terrain`) ; `PresentFree` (vérification) quitte le client | 12, 13 |

## Entrées complémentaires créées par le relevé

| Méthode | Contenu | Remplace | Prompt |
|---|---|---|---|
| `SetAnchors(in AnchorsCommand)` | `Hood`, `Interior` (présence), `Rear` (`CameraAnchors`) et `SideMirrorLeft`, `SideMirrorRight` (présence), `HeadOffset` (`Vector3`), `HeadPitchDownRad`, `HeadRollLeftRad` (`ChaseCamera.PrepareRig`) | `Anchors`, `CameraRig.SideMirrorsIso`, `HeadOffsetIso`, `HeadPitchDownRadians`, `HeadRollLeftRadians` | 12 |
| `SetWipers(in WipersCommand)` | `WiperSpecs` résolus sur le modèle : cadre de vitre, pivots, moteur | `HostOptions.WiperSpecsProvider` (`RacingGameRoot.cs` ~101, `Vehicle/VehicleView.Cockpit.cs` ~211) | 09 |
| `SetTireGeometry(int wheel, float outer, float rim, float half)` | `TireVisualGeometry` mesurée sur le maillage du pneu | `VehicleTireDeformation.GeometryOf` | 07 |
| `SetWeatherBase(in WeatherBaseCommand)` | `WeatherLookBase` capturée dans la scène (soleil, ambiance, ciel, brouillard) | constructeur de `Assembly/WeatherLook.cs` | 10 |
| `SetRainOverride(float)` (négatif = suit la météo) | intensité imposée de 0 à 1 | `RacingGameRoot.SetRainForVerification` (`tools/verify_rain_render.gd`) | 10 |

## Cas de référence

Chaque prompt écrit un scénario « frontière : équivalence entrées <domaine> » : une séquence d'appels de la façade produit le même état d'hôte et de magasins (caméra, rejeu, réglages) que la séquence directe, comparé champ à champ.
