# Prompt 14 — Familles de matériaux dès Haut

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif : familles actives en Haut pour Sebring (`familiesMinQuality`), familles `tole`, `toile`, `crepi`, `vitrage` ajoutées, et classement des matériaux de Sebring (relever dans le GLB : tentes `RACEDAY_TENTS`, hangars, bâtiments, vitres, béton).
- Vitrage : reflets des sondes et du ciel. Toile : transparence au soleil légère. Les décalques et affiches gardent leur texture d'origine.
- Fichiers de départ : `Track/SurfaceFamilies.cs`, `StageMaterials.Families.cs` (~73-90), `Track/TrackSurface.gdshader`, `SurfaceDetail.gdshaderinc`, `Assembly/RenderQualitySettings.cs` (~42-59).
- Contrôles : `verify_stage_materials.gd` (journal `FAMILLES sebring …`) ; Imola capturé avant et après : identique.
- Critère de sortie : planche `sf-p14` ; comptes par famille et `gpu_ms` dans « Acquis ».
