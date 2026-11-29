# Prompt 16 — Réglages, menus, rejeu au démarrage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : `HostControls` et `GameHost.Create` couvrent le reste : réglages utilisateur par véhicule (`VehicleUserSettings` : mouvement de vue, mode de dégâts, ABS, TC, répartition, cartographie), réglages de caméra libre (`FreeCameraSettings`), réglages météo et gomme (`WeatherMenuSettings`, `RubberLevelSettings`), catalogues de véhicules et de spéciales (`VehicleCatalog`, `StageCatalog`), conditions de rejeu (`ReplayConditions`), importation des anciens réglages.
  - Tests d'abord : « frontière : équivalence réglages et menus » : lecture et écriture de chaque réglage par la façade égalent l'état du magasin JSON (`VehicleSettingsStore`, `ProfileStore`, réglages de `Frontend.Settings`) ; les catalogues exposés (identifiants, noms, composés de pneus) égalent ceux de `VehicleCatalog` et `StageCatalog` sur le contenu de `src/RacingGame.Client` ; `ReplayConditions` jumelle comparée par réflexion.
  - Les DTO (`VehicleOption`, `StageOption`, `WeatherSettingsView`, `RubberSettingsView`, `UserSettingsView`) sont déclarés dans `RacingGame.Host` ; le client édite par `HostControls`, l'hôte persiste.
  - `HostOptions` se construit côté client par des types de `Host` seulement (identifiants, `HostContent`, `HostEngine`, drapeaux) ; l'argument `--replay` et le menu passent par `ReplayConditions` jumelle.
  - Migrer `VehicleSelectionMenu.cs` (~147), `WeatherMenuSettings.cs`, `RubberLevelSettings` (lecture et écriture), `WetTrackVerifier.cs`, `SkidMarkVerifier.cs`, `LegacySettingsImporter.cs` (reste du client si Godot-spécifique : il lit `ConfigFile` et appelle l'hôte), `ChaseCamera.Free.cs` (`FreeCameraSettings`), `RacingGameRoot.cs` (`VehicleUserSettings`, `Create`).
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs`, `src/RacingGame.Client/Track/WeatherMenuSettings.cs`, `src/RacingGame.Client/Assembly/LegacySettingsImporter.cs`, `src/RacingGame.Client/RacingGameRoot.cs`, `src/RacingGame.Host/HostOptions.cs`, `HostControls*.cs`.
- Cliquet : à la fin de ce prompt, ne restent que les lignes `…|Audio` et `…|Controls` liées à FMOD et DirectInput (prompt 17) ; vérifier la liste.
- Scénarios d'itération : `RG_ONLY=frontière|host|réglages` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, empreinte inchangée, premier lancement avec anciens `.cfg` toujours migré (scénario « frontend : réglages » vert).
