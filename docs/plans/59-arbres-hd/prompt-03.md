# Prompt 03 — Chêne élancé

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-procede.md](contrat-procede.md), [contrat-arbre.md](contrat-arbre.md).

- Objectif : refaire `slender_oak` en HD d'après les photos de l'utilisateur (elles fixent l'espèce observée).
- Repères actuels : tronc droit dégagé jusqu'à 5 à 6 m, petites charpentières à 60-75°, couronne ovoïde étroite, sans mousse.
- Livrables : `species/slender_oak.py` en données, nouvelle table `PRIMARIES`, textures propres à l'essence, entrée `species.json`.
- Fichiers de départ : `species/live_oak.py`, `species/slender_oak.py` (ancien), `hd_tree.py` (`build_primaries` ~117, `build_clumps` ~169) ; le module HD du chêne laurier s'il existe déjà.
- Ne pas modifier le rendu des essences déjà refaites : un changement du socle garde leurs valeurs.
- Scénarios d'itération : aucun ; contrôle : `tools/godot/verify-vegetation.ps1`.
- Critère de sortie : étapes du contrat « déroulé d'un arbre » réussies, livraison comprise.
