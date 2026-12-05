# Prompt 03 — Maîtres de matériaux par rôle

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-carrosserie.md](contrat-carrosserie.md) (« Maîtres générés »).

- Objectif et périmètre : huit maîtres Substrate générés par `build_materials.py` dans `/Game/Generated/Materials/Car/`, avec les paramètres communs `Dirt`, `Wet` et `FilmTex`. Noms 5.8 des nœuds Substrate (couche verticale, brillance, surface fine) relevés dans les en-têtes `Engine/Source/Runtime/Engine/Classes/Materials/MaterialExpressionSubstrate.h`. Pas encore d'affectation à la voiture.
- Fichiers de départ : `tools/unreal/rg_materials.py`, `tools/unreal/build_materials.py`.
- Scénarios d'itération : `build-materials.ps1`.
- Critère de sortie : huit matériaux compilés sans erreur (journal `RG_MATERIAL`) ; le nom de l'entrée de brillance consigné dans les Acquis.
