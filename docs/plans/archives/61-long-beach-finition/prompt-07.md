# Prompt 07 — Grillages et bannières

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : grillages nets à toute distance (famille `grillage` du plan 60 : `frame_barr_lb_chainlink*`, `fence`, `wire`), poteaux métalliques ; bannières posées sur grillage opaques (clé `opaque`).
- Liste des matériaux de bannières semi-transparentes : colonne alpha de l'inventaire et nom des images.
- Données seules (fragment `materials_look`) ; aucun code.
- Contrôles : `python -I -m json.tool` sur chaque JSON modifié ; `verify_stage_materials.gd` (Godot, un seul processus à la fois).
- Critère de sortie : matériaux par famille et `opaque` dans « Acquis ».
