# Prompt 02 — Relevé des sources

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md), [contrat-controles.md](contrat-controles.md), [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : rendre les contrats exécutables sans recherche. Aucun code de production ; seuls les contrats changent (et « Acquis » proposé).
  - `contrat-options.md` : remplir chaque `R` par un symbole et son fichier (niveaux ABS et TC, `car.damage`, cartes moteur hors partie, constantes de `view.*`, écritures « à créer » avec la signature du membre de `HostSettings`) ; groupe `ffb` : un descripteur par champ de `ForceFeedbackSettings` réglé par `ControlsScreen.Feedback.cs` ou `ForceFeedbackPanel` (id, type, bornes citées, libellé, unité, dépendance à `UsesMixSettings`), bornes de `ffb.gain`, fréquences de `ffb.rate` et leur magasin ; `render.quality` (`RenderQualitySettings`, `--quality`).
  - `contrat-controles.md` : remplacer chaque `P` : identifiants de périphérique et de profil, champs de `AxisCalibration`, d'un échantillon, d'une liaison affichée, de `ForceFeedbackTelemetry` ; onglets de `ControlsScreen` (dont pneus) et, pour chacun, membres de `ControlsService` appelés et destination (option ou `HostControls`) ; lectures de présentation du client (`RacingGameRoot.Presentation.cs`, `ControlsHost.cs`) et champ `FrameView` cible.
  - `contrat-lien.md` : chemin exact de l'action `Reset` (nouvel essai) utilisé par `restart`.
  - `contrat-session.md` : fichiers de `user://` copiés par `CopyMissing`, ordre avec `LegacySettingsImporter.Run`, lecteurs de `LegacySettingsImporter.SettingsDirectory`.
  - « Acquis » proposé (3 lignes au plus) : pour les scripts `tools/*.gd` qui instancient `VehicleSelectionMenu`, nœuds pilotés regroupés par nœud (prompt 14).
- Fichiers de départ : `src/RacingGame.Host/HostSettings.cs` (~44-81, `ImportSimulation` ~149), `HostSettings.Catalogs.cs`, `ControlsService.cs`, `ControlsService.Driving.cs`, `src/RacingGame.Client/ControlsUi/*.cs`, `Gameplay/ForceFeedbackPanel.cs`, `Gameplay/ForceFeedbackGraph.cs`, `RacingGameRoot.Presentation.cs`, `Controls/ControlsHost.cs`, `Assembly/LegacySettingsImporter.cs`, `Assembly/RenderQualitySettings.cs`, `src/RacingGame.Controls/` (`AxisCalibration.cs`, `ControlProfile.cs`, `ForceFeedbackRuntime.cs`).
- Une source introuvable : « à créer » avec son magasin, jamais inventée.
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_plans.py`.
- Critère de sortie : plus aucun `R` ni `P` seul dans les contrats.
