# Prompt 03 — Palmiers : washingtonia HD

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : remplacer les palmiers 3D du mod par des `washingtonia` HD (quelques `sabal` pour les petits).
- Relevé sur le GLB d'origine : composantes de `PalmTrunk` (et des matériaux de couronne `Tree_Palm_G_001_a.001`, `VEG_Tree_Palm_Top_001_Leaves.001`) : pied, hauteur, rayon ; couronne sans tronc proche : rattachée au sol. Instances ajoutées à `vegetation.json` sans changer les 682 existantes ; triangles retirés par un générateur de la chaîne réversible (lot `lots/long_beach.json` sans `kerbs`, recette avec clé `trackside`).
- Fichiers de départ : `tools/content/assetto_corsa/extract_card_trees.py` (~160-260), `vegetation/long_beach.json`, `tools/content/trackside/build_trackside.py`, `place_objects.py` (composantes), `content/vegetation/species.json`.
- Aussi : les autres matériaux de palmiers du mod encore sombres, après inventaire.
- Contrôles : chaîne deux fois (mêmes octets) ; `verify-vegetation.ps1` (couloir libre) ; test Python synthétique ; positions à moins de 0,3 m des originaux (p95).
- Critère de sortie : planche `lb-p03` ; palmiers remplacés, triangles retirés, `gpu_ms` dans « Acquis ».
