# Prompt 09 — Unreal : végétation et herbe selon la saison

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-contenu-saisons.md](contrat-contenu-saisons.md), [contrat-vue-saisons.md](contrat-vue-saisons.md).

- Objectif : comme le prompt 08, côté Unreal : variantes nues importées en Nanite (`tools/unreal/rg_vegetation_import.py`), paramètres de matériau par essence (feuillage, palette, pousse), herbe (`RacingGrass.h`), choix du maillage au chargement (`RacingVegetation.cpp`).
- Matériaux et paramètres créés par script (`tools/unreal/`), jamais à la main.
- Frontière : chaque champ de `SeasonView` est maintenant lu par les deux clients. Scénarios d'itération : `RG_ONLY=frontière|vue du ciel`.
- Critère de sortie : frontière verte, compilation Unreal verte, `./tools/unreal/prepare.ps1` propre.
