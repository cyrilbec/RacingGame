# Prompt 07 — Grillages et câbles

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif : grillages nets et stables à toute distance (maille ni disparue ni grise pleine), fils et barbelés sans scintillement, ombres ajourées.
- Famille `grillage` : couverture alpha conservée selon le niveau de mipmap (même principe que `alpha_mip_scale` de `Track/Vegetation.gdshader`), anisotropie ; clé de `materials_look.json` de Sebring sur les matériaux `SEBRING_5WIREFENCE`, `SEBRING_METALBARS`, grillages `ac_*` (à relever dans le GLB), active en Haut.
- Fichiers de départ : `Track/SurfaceFamilies.cs` (~9-135), `Track/StageMaterials.Families.cs` (~47-90), `Track/Foliage.gdshader`, `content/stages/sebring/materials_look.json`.
- Contrôles : `verify_stage_materials.gd`, vues `beton-ligne`, `tour*` ; une vue `grillage` rasante à ajouter.
- Critère de sortie : planche `sf-p07` ; matériaux classés et `gpu_ms` dans « Acquis ».
