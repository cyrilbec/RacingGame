# Prompt 17 — Intégration des essences

Modèle : Sonnet, thinking low (étapes de l'intégration du contrat, rien à concevoir).

Contrats à lire : [contrat-essences.md](contrat-essences.md).

- Objectif : intégrer les GLB des 8 essences produits en parallèle, selon la section « Intégration » du contrat : build, import Godot, `verify-vegetation.ps1` sur les 4 circuits, tableau du README des essences, `sync-assets.ps1 -Collect`, commit unique.
- Une essence sans ses 3 GLB : la signaler, `Bloqué (échec : <id> GLB absents)`, sans rien commiter pour elle.
- Fichiers de départ : `tools/content/blender/vegetation/README.md` (tableau « Essences »), `species/<id>.py` des 8 essences (première ligne de description).
- Scénarios d'itération : aucun.
- Critère de sortie : `verify-vegetation.ps1` vert sur les 4 circuits ; GLB au magasin ; commit.
