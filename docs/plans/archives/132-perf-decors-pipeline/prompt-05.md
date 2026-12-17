# Prompt 05 — Godot : réglage et application du regroupement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-decor.md](contrat-decor.md).

- Objectif : Godot applique le plan au chargement de la spéciale (`Track/StageSceneryBatching.cs`) sous le réglage `GodotSceneryBatching` (117). Pas de formule de partition dans le client : il lit le plan.
- Avant d'éditer `StageVisualLoader.cs` : si le plan 131 est déjà fusionné dans la branche (`git log --oneline -- src/clients/RacingGame.Client.Godot/Track/StageVisualLoader.cs` après le prompt 01), rebaser ses modifications et noter les conflits dans le compte rendu ; sinon l'ordre d'application sera revérifié au prompt 09.
- Fichiers de départ :
  - `src/RacingGame.Host.Contract/HostRenderData.cs` (`HostRenderSetting` : ajouter `GodotSceneryBatching = 117` ; commentaire : 118 à 120 réservés, inutilisés) ; `src/RacingGame.Host/Options/RenderSettingTable.cs` (ligne du groupe `World` et préréglage 1 aux quatre qualités par le mécanisme `Preset` du plan 128, comme `GodotBodyReflectionRefresh`) ; `src/RacingGame.Launcher/OptionHelp.cs` (description et coût, `render.set.godot_scenery_batching`).
  - `src/clients/RacingGame.Client.Godot/Assembly/RenderSettingsApply.cs` (un `case` avec commentaire « lu par `StageVisualLoader` ») et `Assembly/RenderQualitySettings.cs` (`SceneryBatching`, sur le modèle de `SceneryDistance` et de l'accesseur `Decided` ; pas de tableau de préréglage dans le client).
  - `src/clients/RacingGame.Client.Godot/Track/StageVisualLoader.cs` (`Load` : appel de `StageSceneryBatching.Apply(visual, description.Scenery, RenderQualitySettings.SceneryDistance)` tout au début du bloc `if (!shared)`, sous `description is not null` et `RenderQualitySettings.SceneryBatching`).
  - `src/clients/RacingGame.Client.Godot/Track/StageMaterials.Scenery.cs` (`LongestSide` : repère de la chaîne des parents à réutiliser, rendre accessible au besoin).
- Écrire `StageSceneryBatching` exactement selon la section « Godot » du contrat (éligibilité du membre, fusion par matériau, `MultiMesh`, portée de visibilité, méta `rg_merged`, ligne `FUSION`). Compter les nœuds avant et après par un seul parcours.
- Contrôles : `./tools/test.ps1 -Palier unit,architecture` (« rendu : réglages traités par les deux clients », aide, catalogue, « natif : en-tête à jour » si l'en-tête change : `HeaderGenerator --write`). Ne pas lancer Godot (prompt 06).
- Critère de sortie : preuve 4 complète (réglage 117) et compilation du client Godot.
