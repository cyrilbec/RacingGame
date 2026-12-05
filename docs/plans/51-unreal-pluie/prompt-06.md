# Prompt 06 — Gouttes sur le pare-brise

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-effets.md](contrat-effets.md) (« Pare-brise »).

- Objectif et périmètre : `FRacingWindscreen` (cible de rendu des gouttes, effacement par les lames), matériau du pare-brise avec réfraction des gouttes, motif de diagnostic `-rgwindscreendebug=1` (damier en UV). — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/WindscreenDropRaster.cs`, `WindscreenWater.cs`, `WindscreenRain.cs`, shaders `WindscreenGlass.gdshader`, `WindscreenDrops.gdshader` (références), `RacingCarPawn.cpp`, `tools/unreal/build_materials.py`, `/Game/Generated/Materials/Car/M_RgCarGlass` (plan 50).
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p06 -Views car -State pluie` (diagnostic puis normal).
- Critère de sortie : damier aligné sur le pare-brise en diagnostic ; gouttes visibles sur `avant34` en mode normal ; essai en jeu listé (vue intérieure, essuyage).
