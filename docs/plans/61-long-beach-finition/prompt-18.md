# Prompt 18 — Preuves et performance

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md).

- Objectif : tenir le budget, prouver le résultat, corriger les défauts restants.
- Captures `lb-fin` (sec), `lb-fin-mouille` comparées à `lb-avant*`, et une série `-Quality Ultra`. Vues `gpu: true` ≤ 16,7 ms en Haut.
- Tableau avant / après : `gpu_ms`, triangles du GLB, instances, durée de chargement.
- Sebring et Imola capturés : identiques à `main`.
- Contrôles : `RG_ONLY=dents :|dalles :|json|frontière|architecture`, `verify_trackside.gd`, `verify_ribbons.gd`, `verify-vegetation.ps1`, `verify_wet_track.gd`, `verify_stage_materials.gd`, tests Python.
- Critère de sortie : tableau dans « Acquis ». Budget intenable : `Bloqué` avec la répartition du coût.
