# Prompt 03 — Palmier des Canaries

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-essences.md](contrat-essences.md).

- Objectif : créer l'essence `canary_palm` (Palmier des Canaries) selon le contrat : module `species/canary_palm.py` sur `hd_palm`, 3 variantes, budgets et dimensions de la ligne `canary_palm` du tableau, entrée à la fin de `species.json`. Photos du prompt 01.
- Repères de morphologie à confirmer sur les photos : tronc épais en « ananas » (cicatrices de palmes serrées, base élargie), couronne dense et arrondie de 40 à 60 palmes arquées, pennées, vert franc, jupe de palmes sèches absente (taillée), dattes orange facultatives (omises).
- Fichiers de départ : `tools/content/blender/vegetation/species/washingtonia.py, hd_palm.py (PARAMS, make_materials, build_variant)`. Le socle gardé identique pour les essences existantes (mêmes GLB).
- Ne pas modifier les autres essences ni `vegetation.json`. Aucun PNG ouvert, aucune capture.
- Scénarios d'itération : aucun ; contrôle : `./tools/godot/verify-vegetation.ps1`.
- Critère de sortie : déroulé du contrat réussi, y compris le rangement des GLB au magasin.
