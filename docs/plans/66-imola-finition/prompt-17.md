# Prompt 17 — Essence peuplier d'Italie (lombardy_poplar)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md), [contrat-flore.md](contrat-flore.md).

- Objectif : créer l'essence `lombardy_poplar` (peuplier d'Italie, Populus nigra « Italica »), présente autour d'Imola (Émilie-Romagne), (essence manquante de la flore d'Imola, contrat-flore) selon `content/vegetation/README.md`, section « Méthode d'ajout d'une essence » (lire cette section seule).
- Fichiers de départ : `tools/content/blender/vegetation/species/slender_oak.py` (modèle), `hd_tree.py`, `common.py` (`BUDGETS`), `content/vegetation/species.json`, tableau de `tools/content/blender/vegetation/README.md`.
- Morphologie : port en fuseau étroit et dressé, charpente de branches courtes plaquées contre l'axe, tronc droit à écorce grise sillonnée, feuille triangulaire à losangique tremblante, couronne dense jusqu'au sol ou haute selon l'âge.
- Dimensions cibles (à ±15 %) : hauteur 26 m, rayon de couronne 2,5 m, rayon de tronc 0,35 m. Photos : sous-agent `Explore` (6 à 10 images libres, `<dépôt>-ressources/references/arbres/lombardy_poplar/`, `SOURCES.md`) comme au README ; aucune demande à l'utilisateur ; composante sans photo : signalée.
- Créer `species/lombardy_poplar.py` (données seules, `PARAMS["variants"]` à 5 entrées nettement différentes : port, charpente, miroir, rotation, échelle, branches supprimées ; 5 lignes de morphologie en tête, `PARAMS["budgets"]` = 9 000 / 3 000 / 800). Puis `./tools/content/blender/vegetation/build-vegetation.ps1 -Species lombardy_poplar -NoPreview` : **cinq variantes** (`_v0` à `_v4`, `build.py --variants 5` ; vérifier que le lanceur le transmet, sinon l'ajouter sans changer les autres essences), LOD0 à LOD2, sorties dans `content/vegetation/lombardy_poplar/` (hors git). Deux exécutions : mêmes octets. Aucune boucle d'aperçus.
- Registre : ajouter l'entrée à la **fin** de `species.json` (rang après `plane_tree`), avec `"variants": 5` (clé nouvelle ; absente = 3, lue par le prompt 13), `foliageNormal`, `"fixedCardNormals": true`, `"alphaMipScale": 0.04` ; ajouter la ligne du tableau du README des outils. Propriétaire exclusif de ces deux fichiers dans la chaîne 16 → 17 → 18 ; ne pas modifier les autres essences.
- Pas d'import Godot (prompt 12, qui relance le lanceur pour les mipmaps). Vent : section vent du README de `content/vegetation`, si elle existe.
- Contrôles : 5 GLB par niveau présents et 5 silhouettes distinctes (écart de hauteur, de rayon de couronne ou de nombre de triangles d'au moins 4 % entre deux variantes quelconques, relevé par script) ; `python -I -m json.tool content/vegetation/species.json` ; scripts de relevé : triangles par LOD, `heightM`, `crownRadiusM`, `trunkRadiusM` dans les tolérances ; deux exécutions identiques.
- Critère de sortie : triangles par LOD, dimensions mesurées, rang dans le registre, photos retenues dans « Acquis ».
