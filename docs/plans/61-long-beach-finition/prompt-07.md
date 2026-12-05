# Prompt 07 — Grillages et bannières

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : grillages nets à toute distance (famille `grillage` du plan 60 : `frame_barr_lb_chainlink*`, `fence`, `wire`), poteaux métalliques ; bannières posées sur grillage opaques (clé `opaque` ou matériau propre).
- D'abord la liste des matériaux de bannières semi-transparentes, relevée sur images et dans le GLB.
- Contrôles : `verify_stage_materials.gd` (journaux `FAMILLES`, `OPAQUES`) ; vues `grillage`, `tour*`.
- Critère de sortie : planche `lb-p07` ; comptes et `gpu_ms` dans « Acquis ».
