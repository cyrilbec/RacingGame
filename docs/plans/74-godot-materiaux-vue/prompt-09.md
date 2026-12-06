# Prompt 09 — Unreal lit les rôles de la description (lots 03 et 04)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-description.md](contrat-description.md), [contrat-inventaire.md](contrat-inventaire.md) (lots 03 et 04, colonne Unreal).

- Objectif : les scripts d'import Unreal appliquent les rôles de `rg_scene.describe_stage(id)["roles"]` : `opaque` (matériau rendu opaque), `road` (classe route), `soilLook` (classe sol), `matte` (sans reflet), `fullDetail`, `water`, `walls`, `posters`, `streaks`, `underpassCasters`, `hiddenNodes` (nœud non importé ou masqué), `flagNodes`. Un rôle sans équivalent applicable : lu, consigné et inscrit dans `UnrealNotRead` du scénario C avec la raison `[moteur] …` (une ligne, selon la colonne Unreal de l'inventaire) ; jamais recalculé ni relu dans `materials_look.json`.
- Fichiers de départ : `tools/unreal/rg_ground_import.py` (`classify` ~36-60 : classes déjà alimentées par `soilMaterials`, `grassMaterials`, `foliageMaterials`), `rg_grass.py` (~314-325), `import_content.py` (import des maillages et matériaux de la spéciale), `rg_ground_materials.py` (matériaux), `rg_scene.py` (`describe_stage`, inchangé). Les points d'entrée exacts sont ceux de la colonne Unreal de l'inventaire.
- Contraintes : Unreal n'est pas lancé (une seule instance dans la campagne ; essai final). Chaque fichier modifié passe `python -I -m py_compile`. Ne pas modifier `FrontiereMateriauxScenarios.cs` hors `UnrealNotRead` (seule table autorisée). Aucun `json.load` sur un fichier de contenu de spéciale.
- Scénarios d'itération : `RG_ONLY=Unreal lit la description|frontière|architecture` (C reste rouge pour les clés de `values`).
- Critère de sortie : chaque clé de `roles` apparaît en code dans `tools/unreal/*.py` ou dans `UnrealNotRead` justifiée ; aucune ligne de code ne contient `materials_look` ; `py_compile` vert. Essai en jeu à lister : Unreal réimporté (`prepare.ps1 -Force`), Road Atlanta et Sebring.
