# Prompt 16 — Essence platane (plane_tree)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md), [contrat-flore.md](contrat-flore.md).

- Objectif : créer l'essence `plane_tree` (platane commun), présente autour d'Imola (Émilie-Romagne), (essence manquante de la flore d'Imola, contrat-flore) selon `content/vegetation/README.md`, section « Méthode d'ajout d'une essence » (lire cette section seule).
- Fichiers de départ : `tools/content/blender/vegetation/species/slender_oak.py` (modèle), `hd_tree.py`, `common.py` (`BUDGETS`), `content/vegetation/species.json`, tableau de `tools/content/blender/vegetation/README.md`.
- Morphologie : port large et ovale, tronc court et épais à écorce en plaques camouflage (gris, crème, olive), charpente en grosses branches ascendantes, feuille palmée large (15 à 20 cm), couronne dense en été.
- Dimensions cibles (à ±15 %) : hauteur 28 m, rayon de couronne 10 m, rayon de tronc 0,45 m. Photos : recherche automatique par un sous-agent `Explore` (6 à 10 images libres, `<dépôt>-ressources/references/arbres/plane_tree/`, `SOURCES.md`) comme au README ; aucune demande à l'utilisateur ; composante sans photo : signalée.
- Créer `species/plane_tree.py` (données seules, `PARAMS["variants"]` à 5 entrées nettement différentes : port, charpente, miroir, rotation, échelle, branches supprimées ; 5 lignes de morphologie en tête, `PARAMS["budgets"]` = 15 000 / 5 000 / 1 200). Puis `./tools/content/blender/vegetation/build-vegetation.ps1 -Species plane_tree -NoPreview` : **cinq variantes** (`_v0` à `_v4`, `build.py --variants 5` ; vérifier que le lanceur le transmet, sinon l'ajouter sans changer les autres essences), LOD0 à LOD2, sorties dans `content/vegetation/plane_tree/` (hors git). Deux exécutions : mêmes octets. Un aperçu au plus, aucune boucle d'aperçus.
- Registre : ajouter l'entrée à la **fin** de `species.json` (rang après `hickory`, dernière entrée du bloc du plan 67 ; ne jamais insérer avant), avec `"variants": 5` (clé nouvelle ; absente = 3, lue par le prompt 13), `foliageNormal`, `"fixedCardNormals": true`, `"alphaMipScale": 0.04` ; ajouter la ligne du tableau du README des outils. Propriétaire exclusif de ces deux fichiers dans la chaîne 16 → 17 → 18 ; ne pas modifier les autres essences.
- Pas d'import Godot (prompt 12, qui relance le lanceur pour les mipmaps). Vent : section vent du README de `content/vegetation`, si elle existe.
- Contrôles : 5 GLB par niveau présents et 5 silhouettes distinctes (écart de hauteur, de rayon de couronne ou de nombre de triangles d'au moins 4 % entre deux variantes quelconques, relevé par script) ; `python -I -m json.tool content/vegetation/species.json` ; scripts de relevé : triangles par LOD, `heightM`, `crownRadiusM`, `trunkRadiusM` dans les tolérances ; deux exécutions identiques.
- Critère de sortie : triangles par LOD, dimensions mesurées, rang dans le registre, photos retenues dans « Acquis ».
