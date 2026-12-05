# Prompt 06 — Pneus, glissières et poteaux sur tout le circuit

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-lot.md](contrat-lot.md), [contrat-bord.md](contrat-bord.md).

- Objectif : `objects` du lot de Sebring à 0-5844.
- D'abord l'inventaire par famille (composantes, remplacées, conservées avec la raison). Comprendre pourquoi des bouts de glissière restent d'origine (`RAIL_MIN_LENGTH`, `place_objects.py` ~26 et ~139-198) et corriger si la règle reste simple. `tyre_front` (murs) reste d'origine.
- Écart d'emprise p95 < 0,15 m par famille (le générateur le contrôle). Famille qui échoue : la limiter aux composantes conformes, le dire.
- Pas de trou : comparer toutes les vues `tour*`.
- Contrôles : tests Python de `tools/content/trackside/` ; chaîne deux fois (mêmes octets) ; `verify_trackside.gd` ; `verify_vegetation.gd` ; `git diff --stat` sans `obstacles.json` ni `terrain.bin`.
- Critère de sortie : planche `sf-p06` ; instances par objet, triangles retirés, durée de chaîne, `gpu_ms` dans « Acquis ».
