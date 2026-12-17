# Prompt 01 — Synchro avec la campagne

Modèle : Sonnet, thinking low

- Objectif : intégrer dans la branche `feature/perf-decors-pipeline` la branche `campagne/perf-affichage` (plan 128 intégré, correctif `fix/godot-erreurs-res`), compiler, vérifier les symboles dont dépend ce plan. Aucun autre changement de code.
- Étapes : `git merge campagne/perf-affichage` (message `merge: campagne/perf-affichage dans feature/perf-decors-pipeline`) ; conflit : garder les deux côtés, jamais le plan 132 écrasé. Puis `dotnet build RacingGame.sln -c Debug --nologo -v q`.
- Symboles à retrouver par grep (un seul manquant = `Bloqué (information manquante : <symbole>)`, rien de commité de plus) :
  - `SmallSceneryMeters` dans `SceneRules` (`src/RacingGame.Host/SceneRules.cs`), `SceneConstants`, macro `RG_SMALL_SCENERY_METERS` (`src/RacingGame.Host.Native/include/rg_host.h`) ; la constante a disparu de `StageMaterials.Scenery.cs` (lue dans `SceneConstants`).
  - `HostRenderSetting.StaticShadows` (114), `SunShadowDistance` (116) ; `RenderSettingTable.Preset` et `IsDecidedByHost` ; `RenderSettingsApply.Decided` ; export `rg_host_render_setting_effective`.
  - `FrameView.RenderSchedule` et `RenderScheduleState`.
  - Correctif des occulteurs : `git log ecf40703..HEAD --oneline -- src/clients/RacingGame.Client.Godot/Track/StageOccluders.cs` n'est pas vide.
- Contrôle : `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer, les signaler).
- Compte rendu : écrire en « Acquis » les noms exacts retrouvés (accesseur Godot des valeurs décidées par l'hôte, signature de `RenderSettingTable.Preset`, présence du correctif) et l'état des fichiers `Track/StageVisualLoader.cs` et `Track/StageMaterials.Scenery.cs` (modifiés ou non par les plans 130 et 131 déjà fusionnés).
- Critère de sortie : fusion commitée, build sans erreur, symboles présents.
