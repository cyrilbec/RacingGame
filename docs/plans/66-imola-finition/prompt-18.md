# Prompt 18 — Essence cyprès d'Italie (italian_cypress)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : créer l'essence `italian_cypress` (cyprès d'Italie, Cupressus sempervirens « Stricta »), présente autour d'Imola (Émilie-Romagne), selon `content/vegetation/README.md`, section « Méthode d'ajout d'une essence » (lire cette section seule). Aucune essence n'existait pour ce climat.
- Fichiers de départ : `tools/content/blender/vegetation/species/slash_pine.py` (modèle), `hd_tree.py`, `common.py` (`BUDGETS`), `content/vegetation/species.json`, tableau de `tools/content/blender/vegetation/README.md`.
- Morphologie : flèche étroite et sombre, rameaux courts en écailles serrés autour de l'axe, tronc droit à écorce brune fibreuse, feuillage vert très foncé ; le module du conifère `slash_pine` sert de base (écailles en cartes denses).
- Dimensions cibles (à ±15 %) : hauteur 20 m, rayon de couronne 1,6 m, rayon de tronc 0,25 m. Photos : recherche automatique par un sous-agent `Explore` (6 à 10 images libres, `<dépôt>-ressources/references/arbres/italian_cypress/`, `SOURCES.md`) comme au README ; aucune demande à l'utilisateur ; composante sans photo : signalée, pas inventée.
- Créer `species/italian_cypress.py` (données seules, 5 lignes de morphologie en tête, `PARAMS["budgets"]` = 6 000 / 1 500 / 400). Puis `./tools/content/blender/vegetation/build-vegetation.ps1 -Species italian_cypress -NoPreview` : trois variantes, LOD0 à LOD2, sorties dans `content/vegetation/italian_cypress/` (hors git). Deux exécutions : mêmes octets. Un aperçu au plus, jamais de boucle d'aperçus ; ne pas ouvrir d'images si les extras et budgets suffisent.
- Registre : ajouter l'entrée à la **fin** de `species.json` (rang après `lombardy_poplar`), avec `foliageNormal`, `"fixedCardNormals": true`, `"alphaMipScale": 0.04` ; ajouter la ligne du tableau du README des outils. Propriétaire exclusif de ces deux fichiers dans la chaîne 16 → 17 → 18 ; ne pas modifier les autres essences.
- Pas d'import Godot (prompt 12, qui relance le lanceur pour les mipmaps). Vent : suivre la section vent du README de `content/vegetation` si elle existe (extras, canaux), sinon le dire.
- Contrôles : `python -I -m json.tool content/vegetation/species.json` ; scripts de relevé : triangles par LOD, `heightM`, `crownRadiusM`, `trunkRadiusM` dans les tolérances ; deux exécutions identiques.
- Critère de sortie : triangles par LOD, dimensions mesurées, rang dans le registre, photos retenues dans « Acquis ».
