# Prompt 14 — Réglages et menus

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : `HostSettings` (obtenu par `GameHost.Settings`) et `GameHost.Create` couvrent les réglages et menus : réglages utilisateur par véhicule (`VehicleUserSettings` : mouvement de vue, mode de dégâts, ABS, TC, répartition, cartographie), réglages de caméra libre (`FreeCameraSettings`), réglages météo et gomme (`WeatherMenuSettings`, `RubberLevelSettings`), conditions de rejeu (`ReplayConditions`), importation des anciens réglages. Rejeu, catalogues, simulations et tableau de bord : prompts 15 à 17.
  - Tests d'abord : « frontière : équivalence réglages et menus » : lecture et écriture de chaque réglage par la façade égalent l'état du magasin JSON (`VehicleSettingsStore`, `ProfileStore`, `Frontend.Settings`) ; `ReplayConditions` jumelle comparée par réflexion.
  - Les DTO (`VehicleOption`, `StageOption`, `WeatherSettingsView`, `RubberSettingsView`, `UserSettingsView`) sont déclarés dans `RacingGame.Host` ; le client édite par `HostSettings`, l'hôte persiste. Classe mince sur `ControlsService.Cockpit` et les magasins existants : aucune logique nouvelle.
  - `HostOptions` se construit côté client par des types de `Host`, sauf les fabriques de backends FMOD et DirectInput (plan 23) ; l'argument `--replay` et le menu passent par `ReplayConditions` jumelle.
  - Migrer `VehicleSelectionMenu.cs` (~147, hors catalogues : prompt 15), `WeatherMenuSettings.cs`, `RubberLevelSettings` (lecture et écriture), `WetTrackVerifier.cs`, `SkidMarkVerifier.cs`, `LegacySettingsImporter.cs` (reste au client : il lit `ConfigFile` et appelle l'hôte), `ChaseCamera.Free.cs` (`FreeCameraSettings`), `RacingGameRoot.cs` (`VehicleUserSettings`, `Create`). Les membres à couvrir sont ceux des « Acquis » du prompt 13 ; ne rien ajouter qui n'y soit pas.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs`, `src/RacingGame.Client/Track/WeatherMenuSettings.cs`, `src/RacingGame.Client/Assembly/LegacySettingsImporter.cs`, `src/RacingGame.Client/RacingGameRoot.cs`, `src/RacingGame.Host/HostOptions.cs`, `ControlsService.cs` (`Cockpit` ~99, `ReloadVehicleSettings` ~350).
- Ne pas toucher aux écrans de commandes, à `ControlsHost.cs`, `ForceFeedbackPanel.cs`, `ForceFeedbackGraph.cs`, `StudioBankLocator.cs` (plan 23).
- Cliquet : retirer les lignes des fichiers migrés ; le cliquet « frontière » diminue, il ne doit pas augmenter. Les lignes de rejeu, catalogues, simulations et tableau de bord restent pour les prompts 15 à 17.
- Scénarios d'itération : `RG_ONLY=frontière|host|réglages` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, cliquet « frontière » en baisse (jamais en hausse), empreinte inchangée, premier lancement avec anciens `.cfg` toujours migré (scénario « frontend : réglages » vert).
