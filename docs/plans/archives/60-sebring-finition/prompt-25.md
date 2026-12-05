# Prompt 25 — Preuves et performance

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md).

- Objectif : tenir le budget et prouver le résultat ; corriger les défauts visuels restants.
- Captures `sf-fin` (sec) et `sf-fin-mouille` comparées à `sf-avant*`, plus une série `-Quality Ultra`. Toutes les vues `gpu: true` ≤ 16,7 ms en Haut ; sinon appliquer l'ordre de réduction du contrat.
- Tableau avant / après : `gpu_ms` par vue, triangles du GLB, instances, durée de chargement du circuit.
- Imola et Daytona capturés : identiques à `main`.
- Contrôles : `RG_ONLY=dents :|dalles :|json|frontière|architecture`, `verify_trackside.gd`, `verify_ribbons.gd`, `verify-vegetation.ps1`, `verify_wet_track.gd`, `verify_stage_materials.gd`, tests Python de `tools/content/trackside/` ; banc `--bench`.
- Critère de sortie : tableau dans « Acquis ». Budget intenable : `Bloqué` avec la répartition du coût.
