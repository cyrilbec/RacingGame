# Chantier « alignement-clients » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-07)

- **Symptôme** : Godot et Unreal passent par le même contrat (`RacingGame.Host.Contract`, API C en miroir vérifiée par `RG1003`/`RG1004`), mais n'en utilisent pas les mêmes parties. Unreal n'appelle jamais 22 des 56 exports ; Godot n'a pas le rendu de rejeu hors temps réel. Aucun contrôle ne compare les commandes utilisées par chaque client, et « champs consommés (Unreal) » se satisfait d'une ligne de journal (`RacingViewReadout.cpp`).
- **Réussi si** : le scénario « frontière : couverture du contrat » passe avec ses tables de dérogations vides ; « champs consommés » passe pour les deux clients sans compter `RacingViewReadout.cpp` ; ajouter un 3e client se réduit à une entrée du registre des clients. Essai en jeu, dans les deux moteurs : caméra libre (bascule, vol, souris), ciel couvert qui assombrit la scène, panneau de télémétrie (touche), personnages qui se balancent ; rendu d'un rejeu en images dans Godot.
- **Priorité** : symétrie stricte des deux moteurs par le même contrat (règle impérative de l'utilisateur), puis durée du chantier.
- **Hors périmètre** : physique, FFB, boucle temps réel (aucun banc requis) ; mode `pathtracer` du rendu Unreal (sans équivalent Godot) ; les différences de technique de rendu qui donnent le même résultat (sondes de reflet, LUT, occlusion précalculée de Godot contre Lumen et le post-traitement d'Unreal).

## Faits établis (2026-12-07)

- Exports jamais appelés par Unreal : `rg_diag_solver_hash`, caméra libre (`set_free_camera`, `present_free`, `free_camera_dragging`, `ground_height`), `set_viewer`, `set_telemetry_visible`, `set_weather_base`, `set_rain_override`, `adjust_cockpit`, `adjust_seat`, `duplicate_profile`, `set_simulated_*`, `force_tire_shape`, `settle_soft_parts`, `rehearse_dashboard`, `rehearse_wipers`, `paint_rubber_fixture`, `publish_water_fixture`, `replay_command`.
- Météo : `WeatherLookModel.Compute` (`RacingGame.Frontend/Weather`) rend des valeurs absolues à partir d'une base sèche que Godot mesure sur sa scène et envoie (`SetWeatherBase`, `RacingGameRoot.cs` ~168). Unreal n'envoie rien et n'applique que `fog_density`, `adjustment_saturation`, `off_road_wetness` (`RacingEnvironment.cpp` ~31, ~34, ~224) ; le reste n'est lu que par `RacingViewReadout.cpp` ~55.
- Télémétrie : l'hôte bascule `TelemetryVisible` sur la touche (`GameHost.Compose.cs` ~248) et émet `HostAction.ToggleTelemetryPanel`. Godot bascule son panneau sur l'événement et réécrit le drapeau de l'hôte à chaque image (`SetTelemetryVisible(ffbPanel.HubVisible)`, `RacingGameRoot.cs` ~292). Unreal tient un drapeau local (`RacingHostSubsystem.cpp` ~263). C'est un état en double, avec une décision prise dans chaque client.
- Caméra libre : entièrement calculée par l'hôte (`InputRouter`, `CameraRig`) ; Godot envoie des opérations (`ChaseCamera.Free.cs`) et applique la pose de `FrameView.Camera`. Unreal applique la pose (`RacingCarPawn.cpp` `ApplyCamera` ~986) mais n'envoie aucune opération.
- Personnages : `TracksideSway` (Godot) décide par le préfixe `person_` et porte le shader (amplitude 0,025, vitesse 1,4, hauteur 1,6 m, phase `INSTANCE_ID × 1,7`). `TracksideFlag` fait de même avec `flag_pole`. Rien dans le contrat ni dans `content/trackside/assets.json` ; aucun équivalent Unreal.
- Rejeu hors temps réel : Unreal seul (`RacingReplayRenderer`, `tools/unreal/render-replay.ps1`, `SessionStart.OfflineStep`/`ReplayCameras`). L'hôte .NET sait déjà avancer hors temps réel (`GameHost.Tick.cs` `AdvanceOffline`) ; Godot code `OfflineStep = false` (`RacingGameRoot.cs` ~73-79).
- Exports de vérification : utilisés par les `tools/godot/verify_*.gd` à travers des relais C# du client Godot ; aucun n'est résolu dans `RacingHostApi.cpp` ; 20 tests d'automatisation Unreal, lancés par `tools/unreal/test.ps1` en `-nullrhi`.

## Options et décisions (2026-12-07, choix de l'utilisateur)

- **Météo** : l'hôte publie des facteurs et des poids sans unité ; chaque moteur les applique à sa propre lumière. `SetWeatherBase` disparaît. Écartée : faire envoyer sa base par Unreal (contrat inchangé, mais chaque moteur garderait un relais et `SkyAffect` n'a pas d'équivalent Unreal).
- **Télémétrie** (décision de rédaction, dans l'esprit du choix météo) : l'hôte seul tient la visibilité et la publie dans `FrameView` ; `SetTelemetryVisible` disparaît, ainsi que la bascule locale de chaque client.
- **Rendu de rejeu** : porté sur Godot (Movie Maker, pas fixe). Écartée : le classer comme propre à Unreal.
- **Exports de vérification** : portés dans les tests d'automatisation Unreal. Écartée : les classer comme vérification réservée à Godot.
- **Personnages** : règle dans le cœur (comportement publié par modèle de bord de piste). Extension de rédaction : `flag_pole` reçoit le même traitement, la règle étant de même nature (nom de contenu codé dans Godot).
- **Garde-fous** : registre des clients générique, relevé exclu de la preuve de lecture, scénario de couverture du contrat avec dérogations transitoires nommant le prompt qui les supprime. Ces contrôles sont écrits en premier : les prompts suivants ont pour critère de sortie de vider leur entrée.

## Pré-mortem

- Couverture prouvée par une recherche textuelle qui se satisfait d'un appel mort ou d'un journal → règle « appelé hors du fichier de liaison » et relevé exclu (contrat du registre).
- Facteurs météo appliqués à une base Unreal mal choisie (lux, unités) → base relevée sur les composants du moteur au démarrage, jamais codée ; essai en jeu du ciel couvert dans les deux moteurs.
- Tests Unreal impossibles à lancer sans Unreal sur la machine de l'agent → `AVERT` signalé (`AGENTS.md`), essai demandé à l'utilisateur après `tools/unreal/prepare.ps1`.
- Rendu Godot hors temps réel dont la cadence diffère d'Unreal → même tâche JSON et même nommage des images que `render-replay.ps1` d'Unreal.
