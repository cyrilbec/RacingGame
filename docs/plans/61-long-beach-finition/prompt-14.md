# Prompt 14 — Parcs, sols et massifs

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : fin des aplats vert menthe et jaunes : pelouse (herbe style 2), allées, dalles et gravier avec grain ; buissons et massifs (`scrub`, `saw_palmetto`) ; mouchetis autour des couronnes corrigé (alpha de la végétation).
- D'abord relever les matériaux des aplats dans le GLB et la vue `aerien`.
- Sous-bois : `place_undergrowth.py`, entrées ajoutées à `vegetation.json` sans changer les existantes.
- Contrôles : `verify-vegetation.ps1` ; mêmes octets en deux passes ; vues `parc`, `aerien`, `epingle`.
- Critère de sortie : planche `lb-p14` ; instances et `gpu_ms` dans « Acquis ».
