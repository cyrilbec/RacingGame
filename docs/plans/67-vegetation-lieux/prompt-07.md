# Prompt 07 — Pin à encens

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-essences.md](contrat-essences.md).

- Objectif : créer l'essence `loblolly_pine` (Pin à encens) selon le contrat : module `species/loblolly_pine.py` sur `hd_tree`, 3 variantes, budgets et dimensions de la ligne `loblolly_pine` du tableau, entrée à la fin de `species.json`. Photos du prompt 02.
- Repères de morphologie à confirmer sur les photos : fût droit et nu sur 60 à 70 % de la hauteur, houppier étroit en dôme clair, aiguilles par trois de 12 à 22 cm (plus courtes que `slash_pine`), écorce brun-gris en plaques profondes.
- Fichiers de départ : `tools/content/blender/vegetation/species/slash_pine.py (données du pin d'Elliott à adapter), hd_tree.py`. Le socle gardé identique pour les essences existantes (mêmes GLB).
- Ne pas modifier les autres essences ni `vegetation.json`. Aucun PNG ouvert, aucune capture.
- Scénarios d'itération : aucun ; contrôle : `./tools/godot/verify-vegetation.ps1`.
- Critère de sortie : déroulé du contrat réussi, y compris le rangement des GLB au magasin.
