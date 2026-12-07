# Chantier « alignement-clients » — index

Orchestrateur : Haiku, thinking low

Objectif : Godot et Unreal utilisent exactement les mêmes fonctions de l'hôte, ce qu'un contrôle vérifie pour chaque client d'un registre générique (un 3e moteur = une entrée).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 84-alignement-clients

## Règles communes

- Interface commune impérative : une donnée ou une règle qui manque à un moteur s'ajoute au contrat d'hôte, jamais dans un seul client.
- Chaque prompt retire de `NotRead` / `Derogation` les entrées qui le nomment ; une entrée qui reste en fin de prompt est un échec.
- Unreal absent de la machine : validation Unreal partielle signalée (`AVERT`), sans échec.
- Validation : règle de `AGENTS.md` ; scénarios ciblés par prompt, suite complète et `verify-quick -Client all` au prompt 11.

## Contrats figés

- [contrat-registre-clients.md](contrat-registre-clients.md) : registre des clients, lecteurs, scénarios de couverture et tables fermées.
- [contrat-meteo-telemetrie.md](contrat-meteo-telemetrie.md) : facteurs météo, vue 16, télémétrie tenue par l'hôte.
- [contrat-bord-de-piste.md](contrat-bord-de-piste.md) : `TracksideBehaviorKind`, constantes de balancement.
- [contrat-rendu-rejeu.md](contrat-rendu-rejeu.md) : rendu d'un rejeu en images dans Godot.
- [contrat-tests-unreal.md](contrat-tests-unreal.md) : liaison et tests Unreal des exports de vérification.

## Acquis

- Prompt 01 : `ClientRegistry`/`ClientSource`, `IClientReader` (`ReadsViewField`, `UsesEntryPoint`, `SetsSessionOption`, `VocabularyErrors`) et lecteurs `cs`/`cpp` dans `src/RacingGame.Physics.Headless` ; `ClientRegistry.NotRead[client]` remplace `UnrealNotRead`.
- Prompt 01 : `RacingViewReadout.cpp` exclu de la preuve de lecture ; 79 champs Unreal en attente (68 prompt 04 dont 7 `weather.look.*`, 4 prompt 05 `camera.free_*`).
- Prompt 01 : libellés « frontière : champs consommés (<client>) », « frontière : dégâts lus par tous les clients », « vocabulaire : tous les clients ».
- Prompt 02 : « frontière : couverture du contrat (<client>) » (`FrontiereCouvertureScenarios.cs`) ; tables `Derogation` par client (Unreal 22, Godot 2), format « plan 84, prompt NN : raison », lues par « aucune exception sans plan ».
- Prompt 02 : `CsClientReader.DataEquivalents` rempli ; dérogations hors liste : Unreal `rg_content_describe_stage` → prompt 08 ; Godot `ReplayCameras` → prompt 07.
- Prompt 03 : `WeatherLookView` en facteurs (vue 16) et `FrameView.TelemetryPanelVisible` ; exports `rg_host_set_weather_base` et `rg_host_set_telemetry_visible` supprimés (56 exports) ; constantes `CloudAmbient*`, `CloudFog*`, `CloudSkyAffect` (`RG_CLOUD_*`).
- Prompt 03 : table `FrontiereConstantesScenarios.UnrealDerogation` (7 entrées, « plan 84, prompt 04 ») à vider au prompt 04 ; Godot lit la télémétrie dans la vue (`FfbTelemetryHud.ShowPanel`). Banc non lancé : obligatoire après modification de `RacingGame.Host`.
- Prompt 04 : Unreal applique `weather.look` en facteurs à la base sèche relevée au démarrage (`RG_CLOUD_*`) ; panneau de télémétrie piloté par `telemetry_panel_visible` ; `rg_host_set_viewer` appelé avant chaque tick ; relevé des champs dans `RacingHud` (`DrawViewReadout`) ; `UnrealDerogation` vide ; `NotRead["Unreal"]` vide. Build Unreal non confirmé, essai en jeu requis (ciel couvert, panneau de télémétrie, écouteur audio).
- Prompt 05 : `RacingHostSubsystem::SetFreeCameraOp`, `IsFreeCameraDragging`, `SendReplayCommand` enveloppent `rg_host_set_free_camera`, `rg_host_free_camera_dragging`, `rg_host_replay_command` ; `ARacingCarPawn::PresentFreeCamera` lit `camera.free_*` et capture la souris ; `ARacingHud::Replay*` envoie les commandes de rejeu. Essai en jeu requis (bascule, vol, zoom, regard, sortie, commandes du rejeu).
- Prompt 05 : build Unreal sérialisé entre worktrees (« Build.bat is already running ») : compter ~17 min.
- Fusion 05 : `telemetrie.panneau-visible` ajouté à `besoins.json` (plan 84) pour classer `frame.telemetry_panel_visible` ; l'entrée reste en attente jusqu'au prompt 04.
- Prompt 08 : liaison des exports de vérification Unreal (pointeurs API de vérification, enveloppes avec journalisation) ; le lecteur de couverture reconnaît l'export lié par ctypes dans `tools/unreal/rg_scene.py` ; `rg_content_describe_stage` sort de `Derogation` Unreal (22 → 20). Non vérifié (consigne : aucun build ni test).
- Prompt 09 : `URacingHostSubsystem::bSimulatedControls` (à fixer avant CreateHost) active les périphériques simulés ; tests Commandes dans `VerificationCommandsTest.cpp` ; dérogations Unreal « prompt 09 » retirées. Non vérifié.
- Prompt 10 : `VerificationPresentationTest.cpp` (7 tests `RacingGame.Verification.Presentation.*`) ; dérogations « prompt 10 » retirées. Non vérifié. Seuils des assertions déduits des headers, non confirmés.
- Prompt 07 : `tools/godot/render-replay.ps1` (Movie Maker + `--replay --offline-step --replay-cams`, images `frame_%06d.png`) ; `OfflineStep` et `ReplayCameras` ne sont plus des dérogations Godot ; `-Start` non pris en charge. ffmpeg absent : pas de `video.mp4`.
- Prompt 06 : `TracksideBehaviorKind {None, PersonSway, FlagWave}` dans `TracksideModelInfo.Behavior` (clé `behavior` de `assets.json`) ; 11 constantes de présentation (17 au total) ; scripts Unreal lisent les macros via `tools/unreal/rg_constants.py`. Non exécuté côté Unreal : essai en jeu requis.

## Prompts

- [Prompt 01 — Registre des clients et preuve de lecture sans relevé](prompt-01.md) — Fait
- [Prompt 02 — Scénario « couverture du contrat »](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Météo en facteurs et télémétrie tenue par l'hôte](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Unreal : météo, télémétrie, écoute audio, relevé à l'écran](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Unreal : caméra libre](prompt-05.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 06 — Personnages et drapeaux : règle dans le cœur](prompt-06.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 07 — Godot : rendu d'un rejeu en images](prompt-07.md) — Fait — dépend de 02
- [Prompt 08 — Unreal : liaison des exports de vérification](prompt-08.md) — Fait — dépend de 05
- [Prompt 09 — Tests Unreal : commandes](prompt-09.md) — Fait — dépend de 08 — non vérifié
- [Prompt 10 — Tests Unreal : présentation et caméra libre](prompt-10.md) — Fait — dépend de 08 — non vérifié
- [Prompt 11 — Finalisation](prompt-11.md) — Fait — dépend de 04, 05, 06, 07, 09, 10 — sans verify, docs à jour à faire
