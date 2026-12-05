# Prompt 04 — Herbe en brins

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-sols.md](contrat-sols.md) (« Herbe »).

- Objectif et périmètre : `ARacingGrass`, maillage de brin généré, matériau d'herbe, densité par préréglage. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/GrassBlades.cs`, `GrassBlades.gdshader` (références), `tools/unreal/build_materials.py`, `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRenderQuality.cpp`.
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p04 -State sec -Quality Haut` (Imola et Sebring).
- Critère de sortie : contrôle à l'œil sur `rasant` et `vibreur` : herbe en relief au bord de piste, aucune herbe sur la route ; `gpu_ms` Haut dans les Acquis.
