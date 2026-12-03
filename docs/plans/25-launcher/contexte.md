# Chantier « Launcher » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-11-30)

- **Symptôme** : les options de partie (véhicule, spéciale, météo, gomme, carburant, cockpit, fréquence) ne vivent que dans des écrans Godot écrits à la main (`VehicleSelectionMenu`, 334 lignes) ; un autre moteur (Unreal à terme) devrait tout réécrire, règles d'affichage comprises. Les réglages sont dans `user://`, propre à Godot ; les manifestes exportés sont dans le `.pck`.
- **Réussi si** : (1) scénarios « options : » et « natif : » verts, `frontière : launcher` vert, empreinte du solveur inchangée ; (2) en jeu : depuis le launcher Avalonia, choisir Porsche 911 GT3 Cup, Imola, pluie, 40 L, 2 adversaires, lancer Godot ; la partie démarre sans menu avec ces réglages ; Échap ouvre le panneau d'options, ABS modifié s'applique tout de suite ; quitter, le launcher repasse en écriture et affiche la valeur d'ABS changée ; (3) ajout du 2026-12-03 : pendant cette partie Godot, le launcher bascule sur Unreal, choisit Mercedes-AMG GT3, Imola, qualité Bas, et lance Unreal ; les deux jeux tournent ensemble, chacun sur son dossier de réglages.
- **Priorité** : indépendance au moteur avant durée du chantier.
- **Hors périmètre** : commandes, profils, liaisons, FFB (plans 23 et 24) ; canal entre processus (second écran) ; dans Unreal : panneau d'options en jeu (lecteur UMG) et API C du catalogue.

## Faits établis (relevés le 2026-11-30, avant le plan 22)

- `HostOptions` porte déjà `VehicleId`, `StageId`, `FuelLoadKg`, `DriverMassKg`, `RubberLevel`, `Conditions`, `ReplayPath` (`src/RacingGame.Host/HostOptions.cs` ~52-89) ; `GameHost.Create` ~74-103 ; seul argument utilisateur : `--replay` (`Gameplay/ReplayLauncher.cs` ~20) et `--controls-simulator`.
- Menu unique : `VehicleSelectionMenu` (spéciale, gomme, préréglage météo, échelle, eau initiale, intensité, graine, composé, carburant en litres, masse du pilote). Tout s'applique au départ suivant. Carburant et masse : statiques en mémoire, non persistés ; dernier véhicule et spéciale : non persistés.
- Réglages JSON : `weather-settings.json`, `rubber-levels.json`, `simulation-settings.json` (Frontend, `SettingsFile.Write`, `AtomicJsonFile`), `vehicle-settings.json` et `controls/controls-profiles.json` (Controls). Dossier : `user://` via `LegacySettingsImporter.SettingsDirectory`. Aucun verrou entre processus : dernier écrivain gagne.
- Échap en course ouvre `ControlsScreen` (`RacingGameRoot._UnhandledKeyInput` ~212).
- `DirectoryHostContent` existe déjà dans `RacingGame.Host/HostContent.cs`. Export Godot : `include_filter` met `vehicles/*/vehicle.json`, `vehicles/*/audio/*`, `stages/*.json`, `stages/*.bin` dans le `.pck`.
- 16 scripts `tools/verify_*.gd` (et `measure_windscreen_gpu.gd`) instancient `VehicleSelectionMenu.tscn` et pilotent `%Vehicles`, `%Stages`, `%StartButton`.
- `ArchitectureScenarios` : `Graph` ~15-31, NuGet interdit ~79, AOT ~218-231, projets découverts par `*.csproj`. `verify.ps1` compile `RacingGame.sln`.

## Recalage (2026-12-02)

Depuis la création : plans 22 (21c4396), 24, 26 à 30 mergés ; plan 31 en cours sur `feature/calibrage-reel` (sans lien) ; plan 23 pas encore écrit.

- Plan 22 : façade `HostSettings` (`Open`, `Weather`/`SetWeather`, `RubberLevel`/`SetRubberLevel`, `Vehicle` en `UserSettingsView`, `SetInteriorFov`, `SetViewMotion`, `SetDamageMode`), catalogues `HostSettings.Vehicles`/`Stages` (`VehicleOption` sans id : dossier de `ManifestPath`), jumelle `HostConditions`, `HostContent.UserDataDirectory`. Les `⟨…⟩` des contrats sont remplacés ; le prompt 01 ne fait plus que le relevé des sources.
- Manques de `HostSettings` : écriture d'ABS, TC, répartition, cartographie (lecture seule dans `UserSettingsView`) ; fréquence de simulation (seul `ImportSimulation`) ; cartes moteur hors partie (`SessionInfo.EngineMapNames` seulement après `Compose`) ; bornes de masse du pilote (40 à 150 dans le `.tscn`).
- Plan 29 et IA dans l'hôte : `HostOptions.Opponents` (31 au plus, `FrameView.MaxOpponents`), lus seulement par `--opponents` (`RacingGameRoot.ReadOpponentIds`), absents du menu.
- Trois véhicules (`porsche_992_gt3_cup`, `2024_porsche_992_gt3_r`, `mercedes_amg_gt3`) ; spéciales en paquets `stages/<id>/` ; `include_filter` porte aussi `assets/sky/*` et `stages/*.tscn`.
- 16 scripts `tools/*.gd` (dont `measure_windscreen_gpu.gd`) citent `VehicleSelectionMenu`, inchangé (334 lignes).

## Recalage (2026-12-03)

Depuis le 2026-12-02 : plans 31 à 40 mergés (dont 33 validation rapide, 34 import de circuits AC, 36 et 37 rendu, 38 client Unreal, 39 arbres de Sebring, 40 gerbes d'eau). Aucun ne touche `HostSettings` ni `HostOptions`.

- Plan 38 : `RacingGame.Host.Native` (NativeAOT, 13 exports `rg_*`, `Exports.cs`, en-tête `include/rg_host.h`, liste contrôlée par `tools/native/publish-host.ps1`) et client `src/RacingGame.Unreal` : véhicule, spéciale, contenu et dossier de réglages lus dans `DefaultGame.ini` (`URacingHostSettings`), aucun argument. `rg_host_options.user_data_dir` NULL retombe sur le dossier de Godot (`NativeHost.cs` ~25) ; Unreal passe `Saved/RacingHost`. Exigence de l'utilisateur : Godot et Unreal tournent en même temps, sans fichier de réglages écrit par les deux.
- Qualité de rendu (plans 36-37) : `RenderQualitySettings` (Bas, Moyen, Haut, Ultra ; défaut Haut), argument `--quality` prioritaire, sinon `user://render_quality.cfg` lu par `LegacySettingsImporter` ; réglée seulement par `VehicleSelectionMenu` (338 lignes).
- Spéciales : `imola_2024` et `sebring` (JSON, `.bin`, `.glb`, `materials/` ; plus de `.tscn` dans `stages/`). Le visuel (`.glb`, textures) reste dans le paquet du moteur.
- 19 scripts `tools/*.gd` citent `VehicleSelectionMenu` (dont `capture_track_render`, `capture_car_render`, `bake_far_height`).
- Plan 33 : fin de prompt sur scénarios ciblés (`AGENTS.md`) ; `tools/rg-only-map.txt` associe les dossiers aux fragments (`src/RacingGame.Host/**` ne couvre pas « options : »).

Décisions de l'utilisateur (2026-12-03) :
- **Un dossier de réglages par client** : `%APPDATA%\RacingGame\<godot|unreal|unity>`, un verrou par dossier. Remplace le dossier unique. Réglages non partagés entre moteurs ; le launcher ouvre le dossier du moteur choisi. Écartés : dossier partagé avec jeux en lecture seule (ABS changé en jeu perdu), dossier partagé à propriétaire unique (dépend de l'ordre de lancement).
- **Qualité de rendu dans le catalogue** : `render.quality`, stockée par `Host` (`render-settings.json`) ; chaque moteur traduit les quatre niveaux (Godot : `RenderQualitySettings` ; Unreal : niveaux de `Scalability`). `--quality` reste prioritaire dans Godot.
- **Le launcher lance aussi Unreal** : `rg_host_options.session_path` (API 2), `-session=` lu par le client Unreal, profil de moteur dans le launcher. `Saved/RacingHost` n'est pas migré (client récent, réglages de test).

## Options étudiées

| Option | Verdict |
|---|---|
| Launcher seul avec vues écrites à la main sur les DTO de `HostSettings` | Écartée : chaque moteur réécrit ses menus, règles de visibilité comprises. |
| **Catalogue d'options déclaratif dans `Host`, lu par un lecteur générique (Godot, launcher, Unreal plus tard)** | Retenue : une option nouvelle ne demande aucun code moteur. |
| Interface web unique (WebView2, Ultralight en jeu) | Écartée : moteur web dans le processus du jeu, intégration Godot immature. Reste possible pour un second écran par-dessus le catalogue. |

Technologie du launcher : Avalonia (XAML, Skia, liaisons compilées, AOT possible), choisie face à WPF (vieillissant), WinUI 3 (déploiement), WebView2 (pont JS). La règle « aucun paquet NuGet » reçoit une exception limitée à `RacingGame.Launcher` (décision de l'utilisateur, 2026-11-30).

## Décisions (2026-11-30)

- Plan exécuté après le merge du plan 22. Le prompt 01 recale les contrats sur les noms réels produits par le plan 22 (`HostSettings`, catalogues, jumelle de `ReplayConditions`) ; le catalogue d'options est une couche sur `HostSettings`, le plan 22 n'est pas modifié.
- Dossier utilisateur `%APPDATA%\RacingGame` défini par `Host` ; Godot copie au premier lancement les fichiers manquants depuis `user://`, sans écraser. Recalé le 2026-12-03 : un sous-dossier par moteur.
- Données hors moteur : manifestes, audio et géométrie physique lus par `Host` depuis un dossier de contenu (`content/` à côté de l'exécutable exporté, dossier du projet client en développement). Chaque moteur n'empaquette que le visuel ; Unreal copiera le même dossier (`DirectoriesToAlwaysStageAsNonUFS`).
- Launcher lancé par exécutable configurable (console Godot de `Godot_exe` par défaut en développement ; Unreal : `UnrealEditor.exe <uproject> -game`). Pendant une partie, le launcher est en lecture seule sur le dossier du moteur qui joue (verrou `session.lock`) ; pas de canal entre processus.
- Échap en course ouvre le panneau d'options ; l'écran des commandes s'ouvre par un bouton du panneau. `ControlsScreen` et `ForceFeedbackPanel` ne changent pas (plan 23) ; les réglages cockpit présents dans les deux écrans passent par les mêmes magasins.
- Adversaires (2026-12-02) : `session.opponents` (nombre) et `session.opponentVehicle` (un seul modèle) ; `SessionRequest.Opponents` porte la liste ; `--opponents` reste prioritaire pour les essais. Grille mixte : plus tard, si besoin.
- Pas de type `Action` dans le catalogue : départ, retour au menu, commandes et quitter sont des boutons propres à chaque lecteur.

## Pré-mortem

- Menu générique moins lisible que l'écran actuel → essais en jeu aux prompts 06 et 08, groupes ordonnés, unités affichées.
- Scripts Godot cassés par le nouveau menu → prompt 07 dédié, API de vérification `StartMenu.SetOption`/`StartSession`.
- Bornes recopiées dans le catalogue → règle commune : constantes existantes référencées ; scénario « options : équivalence magasins ».
- Launcher et jeu écrivant en même temps → verrou, scénario « options : verrou de partie ».
- Export sans modèles d'export Godot installés → prompt 09 bloqué proprement, signalé.
- Le launcher importe un type du cœur par commodité → scénario « frontière : launcher ».

- (2026-12-03) Godot et Unreal se bloquent l'un l'autre → dossier et verrou par moteur ; scénario « natif : requête de session » (dossier Unreal distinct) ; essai simultané au prompt 18.
- (2026-12-03) Structure `rg_host_options` changée sans recompiler Unreal → `RG_API_VERSION` 2, taille contrôlée, `tools/unreal/build.ps1` et `test.ps1` au prompt 16.
- (2026-12-03) Scripts d'outils Godot (captures, cuisson) cassés par le retrait du menu → prompt 17 dédié, `--quality` conservé.

## Suite

- Second écran ou tablette : WebSocket local sur `OptionCatalog` et `HostCommands`.
- Plan 23 : retirer de `ControlsScreen` les réglages cockpit doublés par le panneau d'options.
- Unreal : panneau d'options en jeu (lecteur UMG) et `OptionCatalog` dans l'API C (`rg_host_*`).
