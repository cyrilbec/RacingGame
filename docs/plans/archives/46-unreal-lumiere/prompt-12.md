# Prompt 12 — Mirage de chaleur

Modèle : Sonnet, thinking low (portage d'un shader de post-traitement vers un matériau généré).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-post.md](contrat-post.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif : section « Mirage » du contrat de post-traitement et la ligne « Mirage » de la table de qualité.
- Fichiers de départ :
  - `src/clients/RacingGame.Client.Godot/Gameplay/Post/HeatHaze.glsl` (105 lignes) : référence à porter.
  - `tools/unreal/build_materials.py` et `tools/unreal/rg_materials.py` (prompt 08) : ajouter `M_RgHeatHaze`.
  - Nouveau `src/clients/RacingGame.Client.Unreal/Shaders/RgHeatHaze.ush`.
  - `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingEnvironment.cpp` : instance dynamique, poids, paramètres `Heat` et `RoadZ` ; `RacingRenderQuality.cpp`.
- Dans un matériau de post-traitement, la couleur de scène se lit par le nœud de texture de scène (entrée de post-traitement 0) avec des coordonnées décalées ; la profondeur par la texture de scène de profondeur. La position monde se reconstruit depuis la profondeur et la direction de vue.
- Planches : `./tools/unreal/build-materials.ps1`, puis `-Tag p12 -Stage imola_2024 -State sec -Quality Haut` (chaleur forcée à 1) et `-Tag p12-froid -State couvert` (chaleur nulle).
- Scénarios d'itération : aucun. `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie :
  - `RG_MATERIAL M_RgHeatHaze ok` ; planches valides (contrat-outils.md) ;
  - contrôle à l'œil (ouvrir les PNG) : ondulation au ras de la route au loin sur `ligne` et `vitesse` en `sec`, aucune déformation à moins de 40 m ni dans le ciel ;
  - sur `p12-froid`, `gpu_ms` de `ligne` égal à celui de la planche `p11` en état `couvert` à 5 % près (poids nul, effet sans coût).
- Acquis à proposer : coût en `gpu_ms` sur `ligne` (écart `p12` moins `p11`).
