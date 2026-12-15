# Prompt 07 — Unreal : matrices de couleur et frange

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-couleur.md](contrat-couleur.md), [contrat-mesure.md](contrat-mesure.md).

- Objectif et périmètre : l'import d'Unreal cuit les trois matrices publiées dans les matériaux, et la frange colorée est abaissée. Client Unreal et `tools/unreal/` seulement ; aucun fichier de `content/` modifié.
- Fichiers de départ : `tools/unreal/rg_look_import.py` (table champ du contrat → fonction d'import ; fonctions de la chaussée, du sol et du seuil d'alpha) ; `tools/unreal/rg_layer_materials.py` (fonction de matériau de la chaussée) ; `tools/unreal/rg_ground_materials.py` et `tools/unreal/rg_ground_import.py` (sol herbeux) ; `tools/unreal/rg_grass.py` (brins) ; `tools/unreal/rg_vegetation_import.py` (feuillage) ; `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingLookOptics.cpp` (intensités de frange par niveau). Le sous-agent ne cherche rien d'autre.
- Matrices : sections « Application dans un client » et « Cuisson et effet attendu » du contrat. Aucun littéral de couleur ni poids de luminance ajouté.
- Frange : dans `RacingLookOptics.cpp`, les intensités de frange des trois niveaux du réglage d'effets d'objectif passent de `0 ; 0,6 ; 1,5` à `0 ; 0,2 ; 0,5`. Rien d'autre ne change (reflet, flou, préréglage par qualité).
- Contrôle d'image : après `./tools/unreal/prepare.ps1` (réimport déclenché par les scripts modifiés), capture `p124-unreal-<circuit>` des quatre circuits ; commande `stats` de `tools/look/render_compare.py` sur ce dossier et sur `captures/rendu-unreal/p124-etat0-<circuit>` : moyenne de chaque vue égale à 0,005 près (la frange ne déplace pas la moyenne ; le contenu ne porte encore aucune matrice hors `albedo`, déjà rendu ainsi).
- Scénarios d'itération : `RG_ONLY="matrices de couleur|couverture du contrat|sans règle|aucun client ne cite|formules en double|réglages traités par les deux clients"` ; `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1` (échecs préexistants admis : voir le contrat de mesure).
- Critère de sortie : tous ces contrôles passent, couverture des matrices de végétation comprise ; contrôle d'image tenu sur les quatre circuits ; `gpu_ms` moyen de Sebring relevé (`gpu.txt`) et comparé à la référence d'« Acquis » ; « Acquis » proposé : noms des paramètres de matériau, `gpu_ms`.
