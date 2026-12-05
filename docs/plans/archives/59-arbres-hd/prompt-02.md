# Prompt 02 — Chêne laurier

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-procede.md](contrat-procede.md), [contrat-arbre.md](contrat-arbre.md).

- Objectif : refaire `laurel_oak` (*Quercus laurifolia*) en HD d'après les photos de l'utilisateur. Essence la plus plantée (3151 arbres) : le budget prime.
- Repères actuels, à confronter aux photos : tronc droit dégagé jusqu'à 4 m, 5 à 6 charpentières à 55-68°, dôme rond plus haut que large, feuilles étroites et claires, sans mousse ni branche rampante.
- Livrables : `species/laurel_oak.py` en données (modèle : `species/live_oak.py`), nouvelle table `PRIMARIES`, textures propres à l'essence, entrée `species.json`.
- Fichiers de départ : `species/live_oak.py`, `species/laurel_oak.py` (ancien), `hd_tree.py` (`build_primaries` ~117, `build_clumps` ~169), `build.py`.
- Ne pas modifier le rendu de `live_oak` : un changement du socle garde ses valeurs par défaut.
- Scénarios d'itération : aucun ; contrôle : `tools/godot/verify-vegetation.ps1`.
- Critère de sortie : étapes du contrat « déroulé d'un arbre » réussies, livraison comprise.
