# Prompt 05 — Sabal

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-procede.md](contrat-procede.md), [contrat-arbre.md](contrat-arbre.md).

- Objectif : refaire `sabal` (*Sabal palmetto*) en HD d'après les photos de l'utilisateur, avec `hd_palm.py`.
- Repères actuels : tronc court de 6 à 7 m à gaines croisées en losange, environ 24 palmes costapalmées arquées, couronne ronde, sans jupe.
- Livrables : `species/sabal.py` en données, textures propres, entrée `species.json`. Puis retirer `palm.py` et ses branches dans `build.py` et `common.py`, devenues sans usage.
- Fichiers de départ : `hd_palm.py`, `species/washingtonia.py`, `species/sabal.py` (ancien), `build.py`, `common.py` (`build_variant` ~672).
- Ne pas modifier le rendu de `washingtonia`.
- Scénarios d'itération : aucun ; contrôle : `tools/godot/verify-vegetation.ps1`.
- Critère de sortie : étapes du contrat « déroulé d'un arbre » réussies, livraison comprise ; aucune référence restante à `palm.py`.
