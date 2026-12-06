# Prompt 05 — Unreal : calques de surface

Modèle : Sonnet, thinking high (graphe de matériau construit par script, cinq calques)

Contrats à lire : [contrat-vocabulaire.md](contrat-vocabulaire.md).

- Objectif : une fonction de matériau par `SurfaceLayerKind` (`Streaks`, `SlabTint`, `WallBlocks`, `SoilDetail`, `RoadTone`), créée par script (`unreal.MaterialEditingLibrary`) dans `tools/unreal/`, branchée sur les instances des matériaux de `Match` par leurs paramètres ; modèle visuel : shaders Godot `SurfaceDetail.gdshaderinc` (l.53-56, l.247-253), `AcMultilayer.gdshader` (l.40-41), `SoilGround.gdshader`.
- Gestionnaires `HANDLERS` correspondants, journal `applied …`.
- Scénarios d'itération : `RG_ONLY=vocabulaire` ; `tools/unreal/build.ps1`.
- Critère de sortie : cinq types présents dans `HANDLERS` ; build vert ; captures non demandées (contrôle à l'œil par l'utilisateur).
