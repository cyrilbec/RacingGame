# Contrat — entrées et événements

Lu par les prompts 12 à 17. Fichiers : `src/RacingGame.Host/HostCommands.cs`, `HostEvents.cs`, `HostControls*.cs`, `GameHost.cs`.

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
| `SetAnchors(in AnchorsCommand)` | `Anchors` (écriture) | ancrages de caméra lus par le client dans sa scène |
| `Replay(in ReplayCommand)` | écritures de `ReplayController` | pause, vitesse, saut, sortie |
| `SetTimeScale(float)` | `TimeScale` | |

## HostEvents (hôte → client, file)

`bool TryDequeueEvent(out HostEvent e)` : `HostEvent` plat (`Kind` int, `Action` int, `Value` float, `Text` `Utf8Text32`). Remplace `TryDequeueAction`, `Notice`, `CockpitMessage` ; les durées d'affichage restent dans le client.

## HostControls (réglages et écrans de commandes)

Façade DTO sur `ControlsService`, pour `ControlsHost`, `ControlsScreen*`, `ForceFeedbackPanel`, `ForceFeedbackGraph`, `FreeCameraSettings`, `VehicleUserSettings` : périphériques, profils actifs et édités, liaisons, calibration, état lu chaque image (`InputsView`), télémétrie FFB, réglages par véhicule, catalogues d'actions. Le prompt 13 relève toutes les méthodes appelées par le client (liste inscrite dans les « Acquis » du prompt 13) et les répartit sur les prompts 14 à 16 :
- 14 : périphériques, profils, liaisons, `ControlCatalog` ;
- 15 : calibration, retour de force (panneau, graphe, essai du menu) ;
- 16 : réglages utilisateur par véhicule, caméra libre, réglages météo et gomme, catalogues de véhicules et de spéciales, rejeu au démarrage (`ReplayConditions`).

## Cas de référence

Chaque prompt écrit un scénario « frontière : équivalence entrées <domaine> » : une séquence d'appels de la façade produit le même état de `ControlsService` (profil, liaison, calibration) que la séquence directe, comparé champ à champ.
