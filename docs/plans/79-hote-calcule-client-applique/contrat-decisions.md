# Contrat — devenir de chaque service

Lu par les prompts 01, 02, 04 à 10. « Publié » = écrit par un publieur sous `IFramePublisher` (0 octet par `Tick`), lu par Godot et Unreal. Les noms de champs exacts sont fixés au prompt 01 dans [contrat-champs.md](contrat-champs.md).

## Présentation (`IPresentationServices`, `src/RacingGame.Host.Contract/IPresentationServices.cs`)

| Membre | Devenir | Godot aujourd'hui | Unreal aujourd'hui (à retirer) | Lot |
|---|---|---|---|---|
| `CreateKeychain`, `KeychainTwistFrame`, `IKeychainDynamics` | publié : `FrameView.Keychain` complet (position, vitesse, torsion, direction, tension, écrasement) ; contacts par `AnchorsCommand.KeychainContacts` | `Vehicle/VehicleKeychain.cs:153` | `RacingCarSoftParts.cpp:206-209` | 06 |
| `CreateDriverBody`, `IDriverBodyDynamics` | publié : pose du pilote | `Vehicle/VehicleDriverMotion.cs:46` | `RacingCarSoftParts.cpp:46-51` | 06 |
| `CreateWindowNet`, `IWindowNetDynamics` | publié : état du filet | `Vehicle/VehicleWindowNet.cs:49` | `RacingCarSoftParts.cpp:62-69` | 06 |
| `CreateWindscreenWater`, `IWindscreenWater`, `IWindscreenDrops` | simulé par l'hôte ; géométrie par la commande du pare-brise ; lu par les tampons (`IHostBuffers`, `rg_host_windscreen_water`) | `Vehicle/WindscreenRain.cs:51` | aucun (déjà par l'hôte) | 07 |
| `CreateDashboardLights`, `ReadDashboardLights`, `IDashboardLights` | publié : état des voyants dans `DashScreen` ; configuration dans la description du véhicule | `Vehicle/VehicleDashboardLights.cs:35`, `Vehicle/VehicleAssembler.cs:22` | aucun (voyants à ajouter) | 07 |
| `CreateDashboardRehearsal`, `IDashboardRehearsal`, `IWiperRehearsal` | répétition jouée par l'hôte (action), publiée dans `DashScreen` et `Wipers` | `Vehicle/VehicleView.Dashboard.cs:117`, `Vehicle/VehicleWiper.cs` | aucun | 07 |
| `TryGetDashboardSignalIndex` | indices publiés dans la description du véhicule | `Vehicle/VehicleView.Dashboard.cs:102` | table jumelle `RacingDashboardScreen.h:8` | 08 |
| `ComputeCameraAnchors` | Godot envoie la boîte de caisse (`rg_host_set_body_bounds` / équivalent du contrat) ; ancres publiées | `Vehicle/VehicleView.cs:329` | aucun (déjà par l'hôte) | 08 |
| `TryMeasureTire` | les deux clients envoient les points bruts du pneu ; l'hôte mesure | `Vehicle/VehicleTireDeformation.cs:186` | mesure `RacingCarTires.cpp:28` | 08 |
| `SelectWakeCars` | publié : voitures du sillage | `Track/WakeField.cs:38` | sélection `RacingEnvironment.cpp:282-340` | 09 |
| `ComputeWeatherLook` | Godot lit `WeatherLookView` déjà publié | `Assembly/WeatherLook.cs:40` | aucun | 09 |
| `BuildVergeMap` | carte des bas-côtés calculée par l'hôte une fois, lue par un tampon (comme Unreal, `RacingGroundFields.cpp:98-122`) | `Track/VergeField.cs:52` | aucun | 09 |
| `ScatterUnit`, `HashChunk` | placements d'herbe publiés (description de spéciale ou tampon) | `Track/GrassBlades.cs:477` | tirage porté, `RacingGrass.cpp:36` | 09 |
| `ToGodotPosition`, `ToIsoPosition`, `ToGodotRotation`, `ToEngineDirection` | retirés du contrat ; conversion dans `CoordinateConverter.cs` (Godot) | `CoordinateConverter.cs:16-26` | conversion locale | 10 |

## Menus et réglages (Godot)

| Élément | Devenir | Lot |
|---|---|---|
| `Assembly/SessionSetup.cs`, `Gameplay/ReplayLauncher.cs` | supprimés ; `tools/godot/hitch_lap.gd`, `verify_stage_replay.gd`, `verify_vehicle.gd` lancent Godot avec `--session <fichier>` écrit par `dotnet run --project src/RacingGame.Physics.Headless -- --write-session <véhicule> <spéciale> [--replay <fichier>]` | 04 |
| `Vehicle/VehicleCatalog.cs`, `Track/StageCatalog.cs` | supprimés ; chemins par `SessionInfo` (`StageScene.VisualModel`, `Vehicle.Scene`) et `IContentSource` | 04 |
| `Track/WeatherMenuSettings.cs`, `Track/RubberLevelSettings.cs`, `Assembly/LegacySettingsImporter.cs` | supprimés (le launcher écrit ces réglages) | 04 |
| `Assembly/RenderQualitySettings.cs` | lit qualité, affichage, effets dans `SessionInfo` (lecture seule, comme Unreal) ; `--quality` et `--fx-off` restent des options du client | 04 |
| `Controls/ControlsHost.cs:115` `SetMirror` | action de contrôle de l'hôte, commune aux deux moteurs | 05 |
| Rejeu | choix dans le launcher (page « Partie ») → `SessionStart.ReplayPath` ; verdict par l'hôte à la création, erreur rendue par `SessionInfo` ou événement | 05 |

## Dettes constatées au plan 78, hors présentation et menus

Aucune entrée dans `src/contrat-utilitaires.txt` ni nouvelle exception : la dette disparaît avec son code.

| Dette | Devenir | Lot |
|---|---|---|
| `RG1005` : `DashboardView.IsAvailable`, `DashboardView.TryGet` | méthodes retirées du contrat ; les clients lisent les champs bruts déjà publiés | 07 |
| `RG1005` : `StageView.IsRunning`, `IsFinished`, `SimulationActive`, `Delta`, `Best` | propriétés calculées retirées ; ce qui est une règle (écart, meilleur temps) est publié par l'hôte en champ déclaré au prompt 02, le reste se lit sur la donnée brute | 09 |
| `RG1005` : `StageInfo.OverlayReady` | champ rempli par l'hôte à la description de la spéciale | 09 |
| `RG0001` : liaisons `fmod/fmod*.cs` compilées hors du projet | les quatre fichiers suivis passent par `git mv` dans `src/RacingGame.Audio.Fmod/Bindings/` (les DLL restent dans `fmod/`) ; `tools/fmod_bank_inspect/fmod_bank_inspect.csproj` suit | 10 |
