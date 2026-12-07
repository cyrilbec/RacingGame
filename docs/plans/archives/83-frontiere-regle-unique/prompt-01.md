# Prompt 01 — Grille des murs calculée par le cœur et publiée

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-grille-murs.md](contrat-grille-murs.md).

- Objectif : `WallGroundGrid` (Frontend) calcule la grille selon le contrat ; la description de spéciale la porte (`StageSceneInfo.WallGround` côté contrat, clé `wallGround` du JSON de `rg_content_describe_stage`). Les clients ne changent pas dans ce prompt.
- Fichiers de départ : `src/RacingGame.Frontend/Scene/StageSceneDescription.cs` (classe l.6 : ajouter la grille) et son constructeur (trouver l'appelant de `new StageSceneDescription`) ; `src/RacingGame.Physics/Track/StagePackage.cs` l.30, l.58 (lecture de `route.json`, `RouteDefinition.Frames`) ; `src/RacingGame.Frontend/Scene/VergeMap.cs` (convention du plan du sol) ; `EngineCoordinates` / `CoordinateConverter` (Frontend) pour la conversion ; `src/RacingGame.Host.Contract/SceneInfo.cs` l.52-81 (`StageSceneInfo`) ; `src/RacingGame.Host/SessionInfoBuilder.cs` l.102, l.120 et `src/RacingGame.Host/HostSceneDescriptions.cs` l.12 (description → contrat) ; `SceneDescriptionJson.Stage` (`src/RacingGame.Host.Native`, appelé par `Exports.Content.cs` l.19).
- Scénarios : nouveau fichier `src/RacingGame.Physics.Headless/WallGroundScenarios.cs`, contrôle « murs : grille » enregistré dans `Program.cs` à côté des « contrat d'hôte : », avec les trois cas du contrat (égalité au bit ; le cas 3 recopie l'ancien algorithme Godot dans le scénario comme référence) et un contrôle du JSON (`wallGround` décodé = grille du contrat pour long_beach). Écrire ces cas avant le code.
- Ne pas toucher aux clients Godot et Unreal ni aux shaders. Respecter `RG1005` (contrat sans logique), 500 lignes par fichier, `ProjectGraph.props` inchangé.
- Itération : `RG_ONLY=murs : grille|contrat d'hôte|architecture|client de référence|natif`. Fin : headless complet.
- Critère de sortie : « murs : grille » vert, taille du JSON de long_beach journalisée ; aucune régression.
