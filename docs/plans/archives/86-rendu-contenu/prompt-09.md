# Prompt 09 — Synchro

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : réunir les prompts 04 à 08 dans la branche du plan. Branches `wip/` présentes (exécution parallèle) : les fusionner une à une (`--no-ff`), en gardant tous les ajouts dans `RacingRenderSettings.cpp`, `RenderSettingsApply.cs`, `RacingVegetationLook.cpp`, `rg_materials.py` (une seule `MPC_RgVegetation` à deux scalaires), `import_content.py`, `verify_render_look.gd`. Exécution en série : seulement les contrôles.
- Puis : garde-fou « rendu : réglages traités par les deux clients » sans manque pour les réglages de ce plan ; chaque réglage déclaré une fois dans la ligne `RG_RENDER_SETTINGS` de chaque moteur concerné ; import complet d'Imola sans erreur, rapport `stageRender` avec `scan`, `displacement` (si déclaré) et `scatter`.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1 -Base racinggame-github/main` ; `tools/unreal/prepare.ps1 -Force` ; `build.ps1`, `test.ps1` ; build Godot et `verify_render_look.gd`.
- Correction d'un échec : dans ce prompt ; échec préexistant sur la base : signalé, pas corrigé.
- Critère de sortie : tout ce qui précède vert ; commit de fusion.
