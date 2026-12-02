# Chantier « Launcher » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-11-30)

- **Symptôme** : les options de partie (véhicule, spéciale, météo, gomme, carburant, cockpit, fréquence) ne vivent que dans des écrans Godot écrits à la main (`VehicleSelectionMenu`, 334 lignes) ; un autre moteur (Unreal à terme) devrait tout réécrire, règles d'affichage comprises. Les réglages sont dans `user://`, propre à Godot ; les manifestes exportés sont dans le `.pck`.
- **Réussi si** : (1) scénarios « options : » verts, `frontière : launcher` vert, empreinte du solveur inchangée ; (2) en jeu : depuis le launcher Avalonia, choisir Porsche 911 GT3 Cup, Imola, pluie, 40 L, 2 adversaires, lancer Godot ; la partie démarre sans menu avec ces réglages ; Échap ouvre le panneau d'options, ABS modifié s'applique tout de suite ; quitter, le launcher repasse en écriture et affiche la valeur d'ABS changée.
- **Priorité** : indépendance au moteur avant durée du chantier.
- **Hors périmètre** : commandes, profils, liaisons, FFB (plans 23 et 24) ; canal entre processus (second écran) ; intégration Unreal.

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

## Options étudiées

| Option | Verdict |
|---|---|
| Launcher seul avec vues écrites à la main sur les DTO de `HostSettings` | Écartée : chaque moteur réécrit ses menus, règles de visibilité comprises. |
| **Catalogue d'options déclaratif dans `Host`, lu par un lecteur générique (Godot, launcher, Unreal plus tard)** | Retenue : une option nouvelle ne demande aucun code moteur. |
| Interface web unique (WebView2, Ultralight en jeu) | Écartée : moteur web dans le processus du jeu, intégration Godot immature. Reste possible pour un second écran par-dessus le catalogue. |

Technologie du launcher : Avalonia (XAML, Skia, liaisons compilées, AOT possible), choisie face à WPF (vieillissant), WinUI 3 (déploiement), WebView2 (pont JS). La règle « aucun paquet NuGet » reçoit une exception limitée à `RacingGame.Launcher` (décision de l'utilisateur, 2026-11-30).

## Décisions (2026-11-30)

- Plan exécuté après le merge du plan 22. Le prompt 01 recale les contrats sur les noms réels produits par le plan 22 (`HostSettings`, catalogues, jumelle de `ReplayConditions`) ; le catalogue d'options est une couche sur `HostSettings`, le plan 22 n'est pas modifié.
- Dossier utilisateur `%APPDATA%\RacingGame` défini par `Host` ; Godot copie au premier lancement les fichiers manquants depuis `user://`, sans écraser.
- Données hors moteur : manifestes, audio et géométrie physique lus par `Host` depuis un dossier de contenu (`content/` à côté de l'exécutable exporté, dossier du projet client en développement). Chaque moteur n'empaquette que le visuel ; Unreal copiera le même dossier (`DirectoriesToAlwaysStageAsNonUFS`).
- Launcher lancé par exécutable configurable (console Godot de `Godot_exe` par défaut en développement). Pendant une partie, le launcher est en lecture seule (verrou `session.lock` tenu par le jeu) ; pas de canal entre processus.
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

## Suite

- Second écran ou tablette : WebSocket local sur `OptionCatalog` et `HostCommands`.
- Plan 23 : retirer de `ControlsScreen` les réglages cockpit doublés par le panneau d'options.
- Unreal : exposer `OptionCatalog` et `SessionRequest` dans l'API C (`rg_host_*`).
