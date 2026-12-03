# Prompt 01 — Relevé des sources d'options

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : rendre les contrats exécutables sans recherche. Aucun code de production ; seuls les deux contrats changent (et « Acquis » proposé). Les noms de l'hôte sont recalés dans les contrats (2026-12-03).
  - Préalable : `feature/launcher` tirée de `main` à jour.
  - `contrat-options.md` : remplir chaque `R` (niveaux ABS et TC, application de `car.damage`, cartes moteur hors partie, constantes de `view.*`) par un symbole et son fichier. `render.quality` : relever dans `RenderQualitySettings` le point d'application (`RacingGameRoot` ~155), la lecture de `--quality` et la correspondance des noms Bas/Moyen/Haut/Ultra. Pour chaque « à créer » : magasin d'origine et chemin actuel d'écriture (touches cockpit pour ABS, TC, répartition, cartographie ; `SimulationSettings` pour la fréquence), et signature du membre à ajouter à `HostSettings`.
  - `contrat-session.md` : liste exacte des fichiers et dossiers de `user://` copiés par `CopyMissing` (magasins JSON, `.cfg` dont `render_quality.cfg`, `controls/`, rejeux) ; ordre entre `CopyMissing` et `LegacySettingsImporter.Run` ; tous les lecteurs de `LegacySettingsImporter.SettingsDirectory` (dont `ControlsHost` ~60).
  - Relever pour les prompts 06, 07 et 17 : membres de démarrage du menu (`VehicleSelectionMenu.StartStage` ~308, `RacingGameRoot.EnterWithPackages` ~60) et, pour les scripts `tools/*.gd` qui instancient le menu (19 au 2026-12-03, dont `capture_track_render`, `capture_car_render`, `bake_far_height`, `measure_windscreen_gpu`), les nœuds pilotés, regroupés par nœud (« Acquis » proposé, 3 lignes au plus).
- Fichiers de départ : `src/RacingGame.Host/HostSettings.cs` (vues ~44-72, `HostSettings` ~81, `ImportSimulation` ~149), `src/RacingGame.Host/HostSettings.Catalogs.cs` (~11-43), `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs` (qualité ~132-135), `src/RacingGame.Client/Assembly/RenderQualitySettings.cs`, `src/RacingGame.Frontend/Settings/`, `src/RacingGame.Controls/VehicleSettings.cs`, `src/RacingGame.Client/Assembly/LegacySettingsImporter.cs` (~16, ~32, ~42, ~53-65).
- Une option sans source : la noter « à créer » avec le magasin d'origine ; ne pas l'inventer.
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_plans.py`.
- Critère de sortie : plus aucun `R` seul dans les contrats ; chaque « à créer » a un magasin et une signature.
