# Prompt 09 — Synchro

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : réunir les prompts 03 à 08 dans la branche du plan. Si leurs branches `wip/` existent (exécution parallèle), les fusionner une à une (`--no-ff`) ; résoudre les conflits des `switch` (`RacingRenderSettings.cpp`, `RenderSettingsApply.cs`), de `rg_effects_materials.py`, `verify_render_look.gd` et de la ligne `RG_RENDER_SETTINGS` en gardant tous les ajouts. Exécution en série : seulement les contrôles.
- Puis : le garde-fou « rendu : réglages traités par les deux clients » est vert (aucun manque) ; chaque réglage déclaré figure une fois dans la ligne `RG_RENDER_SETTINGS` de chaque moteur concerné.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1 -Base racinggame-github/main` ; `tools/unreal/build-materials.ps1`, `build.ps1`, `test.ps1` ; build Godot et `verify_render_look.gd`.
- Correction d'un échec : dans ce prompt (régression d'un prompt de la vague) ; échec préexistant sur la base : signalé, pas corrigé.
- Critère de sortie : tout ce qui précède vert ; commit de fusion.
