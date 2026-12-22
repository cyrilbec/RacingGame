# Prompt 10 — Sonde : végétation saisonnière et lointaine

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-sondes.md](contrat-sondes.md).

- Objectif : sonde B du contrat. Lecture seule du contenu ; aucun fichier de `content/` modifié.
- Fichiers de départ : `content/vegetation/species.json`, `content/vegetation/README.md`, `content/vegetation/<essence>/` (GLB et atlas d'imposteurs), `src/RacingGame.Frontend/Scene/MaterialClasses.cs`, `src/RacingGame.Frontend/Scene/GrassLayout.cs`, `content/stages/road_atlanta/` et `content/stages/imola_2024/` (`dressing.json`, `materials_look.json`). Outil de cuisson des imposteurs : `git grep -n "impostor" -- tools` (une recherche).
- Lecture des GLB par script Python (`pygltflib`, ou Blender en arrière-plan) écrit dans le dossier temporaire de la session, pas dans le dépôt.
- Scénarios : aucun.
- Critère de sortie : section « Sonde B » écrite dans `docs/plans/archives/heure-nuit-saisons-sondes.md`, avec tableau par essence et estimation corrigée.
