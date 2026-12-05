# Prompt 06 — Murs béton

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : blocs avec joints, arêtes écaillées, coulures, traces de pneus et de peinture à hauteur de roue ; fin du blanc brûlé (albédo et `look.exposure`).
- D'abord mesurer la surexposition (part de pixels à 255, vue `murs`) et ses causes (albédo, émission, `COLOR_0`, exposition).
- Blocs instanciés `barrier_block` à la place de `BARR_variaton*` seulement si les composantes sont régulières et l'écart d'emprise p95 < 0,05 m ; sinon matériau et rubans ou décalques seuls.
- Les affiches des murs gardent leur texture, nettes (anisotropie).
- Fichiers de départ : `content/stages/long_beach/materials_look.json` (famille `beton`), `Track/TrackSurface.gdshader`, `SurfaceDetail.gdshaderinc`.
- Contrôles : `verify_stage_materials.gd` ; vues `murs`, `tour*`.
- Critère de sortie : planche `lb-p06` ; part de pixels à 255 avant / après et `gpu_ms` dans « Acquis ».
