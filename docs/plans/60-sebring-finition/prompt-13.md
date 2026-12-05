# Prompt 13 — Sols de bord de piste et herbe

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif (clé `grass.style = 2`, Sebring) : brins courbés et texturés au lieu d'éclats plats ; touffes de tailles variées ; grandes variations sèches et vertes visibles d'en haut ; bande de terre et de gravillons au bord de l'asphalte et des vibreurs, sans arête franche ; herbe rase et usée près de la piste.
- Fichiers de départ : `Track/GrassBlades.cs`, `GrassBlades.gdshader`, `GrassGround.gdshader`, `GrassCommon.gdshaderinc`, `StageMaterials.cs` (~192-210), `content/stages/sebring/materials_look.json`, `materials.json` (`ac_ml_26`).
- Couchage et arrachement de l'herbe (`GrassDamageField`) conservés. Aucun brin sur l'asphalte ni à travers les vibreurs.
- Contrôles : `verify_stage_materials.gd` ; vues `rasant`, `vibreur`, `aerien`, `tour*`.
- Critère de sortie : planche `sf-p13` ; `gpu_ms` dans « Acquis ».
