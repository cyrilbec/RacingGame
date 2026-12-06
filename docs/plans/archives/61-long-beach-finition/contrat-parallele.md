# Contrat — travail en parallèle

Un seul worktree, `../RacingGame-long-beach-finition`. La vague 1 (prompts 03, 05 à 11, 13, 14, 17) y travaille en même temps.

## Vague 1 : interdits

Godot, import, chaîne `build-trackside.ps1`, captures, mesures GPU ; `dotnet` et Godot ne sont pas lancés en parallèle (un processus à la fois, enchaînés par les sous-agents, sauf prompt 09) ; README partagés. Les chaînes et imports restent aux prompts 21, 18 et 20. Un contrôle impossible sans eux est reporté, pas contourné.

## Fichiers propres (un seul écrivain)

| Fichier | Prompt |
|---|---|
| `recipes/long_beach.json`, `vegetation.json` de Long Beach, `build_trackside.py`, `glb_edit.py` | 03 |
| `content/trackside/` et scripts de la bibliothèque | 05 |
| `build_marks.py`, `ribbons.json`, `RoadRibbons.cs` | 08 |
| `lots/long_beach.json`, `kerbs.json`, `build_kerbs.py`, scénarios headless | 09 |
| `Track/TrackSurface.gdshader`, `SurfaceDetail.gdshaderinc` | 06 |
| `Track/VegetationField.cs` et son shader | 14 |
| `Track/RoadReflectionProbes.cs`, `Assembly/WorldEnvironmentBuilder.cs` | 17 |

## Fichiers partagés : fragments

Ne pas éditer `materials_look.json` ni `lots/long_beach.json` (sauf son propriétaire) : écrire `docs/plans/61-long-beach-finition/fragments/pNN.materials_look.json` ou `pNN.lot.json`, avec les seules clés à ajouter ou changer, dans la structure du fichier cible. Générateur à changer chez un autre propriétaire : le décrire dans `fragments/pNN.demande.md`.

`Track/StageMaterials.cs` et autres sources communes : retouches ciblées (`Edit`, jamais `Write`) ; relire et recommencer si l'édition échoue ; ne pas les commiter (prompt 21).

## Commit et économie

- Commit de ses seuls fichiers propres et fragments : `git add <chemins>` puis `git commit -m <message> -- <chemins>` ; `index.lock` : réessayer. Jamais `git add -A`, `stash`, `checkout` ni `reset`. Un changement d'autrui dans `git status` n'est pas à traiter.
- `inventaire.tsv` : le filtrer par script, ne jamais l'afficher en entier. Ne pas charger le GLB sauf besoin de géométrie. Aucune image ouverte sauf décision impossible autrement (5 au plus).
