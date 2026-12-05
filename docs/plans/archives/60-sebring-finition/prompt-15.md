# Prompt 15 — Pont, stands et murs

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif : le pont, le bâtiment et la voie des stands et les murs béton gagnent relief, salissures, coulures et traces de contact ; les structures bleues aplaties du pont retrouvent volume et ombres ; affiches nettes (filtrage anisotrope).
- Vérifier d'abord la cause sur chaque élément (matériau, normales, ombres, texture) avant de corriger ; relever les noms dans le GLB.
- Géométrie manquante simple (arêtes, joints de blocs) : rubans ou matériau, jamais de modification des obstacles.
- Fichiers de départ : `content/stages/sebring/materials_look.json`, `materials.json`, `Track/TrackSurface.gdshader`, `StageMaterials.cs`. Photos : `C:\Projets\RacingGame-ressources\references\sebring\`.
- Contrôles : `verify_stage_materials.gd` ; vues `pont`, `depart`, `tour*`.
- Critère de sortie : planche `sf-p15` ; défauts restants dans « Acquis ».
