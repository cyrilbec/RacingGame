# Contrat — travail en parallèle

Un seul worktree, `../RacingGame-imola-finition` (branche `feature/imola-finition`). La vague 1 (prompts 02 à 11 et 13) y travaille en même temps.

## Vague 1 : interdits

Godot, import, chaîne `build-trackside.ps1`, captures, mesures GPU ; README partagés. Blender : réservé aux prompts 16 à 18 (un seul à la fois, chaîne 16 → 17 → 18). `dotnet` : réservé au prompt 05. Chaînes et imports : prompts 12, 14 et 15. Un contrôle impossible sans eux est reporté et dit, pas contourné.

## Fichiers propres (un seul écrivain)

| Fichier | Prompt |
|---|---|
| `place_objects.py` et son test | 02 |
| `Track/TrackSurface.gdshader`, `SurfaceDetail.gdshaderinc`, `StageMaterials.Walls.cs` | 04 |
| `lots/imola_2024.json`, recette (ou équivalent noté au prompt 01), `kerbs.json`, `build_kerbs.py`, scénarios headless | 05 |
| `Track/GrassGround.gdshader`, `SoilGround.gdshader`, `StageMaterials.cs` | 06 |
| `build_patches.py`, `ribbons.json`, `dressing/imola_2024_patches.json`, `Track/RoadSurface.gdshader`, `StageMaterials.Road.cs` | 07 |
| config de végétation du circuit, `extract_card_trees.py`, `content/stages/imola_2024/vegetation.json` (si le modèle a des cartes d'arbres) | 08 |
| `content/trackside/` et scripts de la bibliothèque | 09 |
| `tools/content/blender/vegetation/species/{plane_tree,lombardy_poplar,italian_cypress}.py`, `content/vegetation/species.json`, tableau du README des outils de végétation | 16, 17, 18 (dans l'ordre) |
| `Track/RoadReflectionProbes.cs`, `Assembly/WorldEnvironmentBuilder.cs` | 10 |
| `place_dressing.py`, `dressing/imola_2024.json`, `content/stages/imola_2024/dressing.json` | 11 |
| `place_undergrowth.py`, `dressing/imola_2024_horizon.json` | 13 |

## Fichiers partagés : fragments

Ne pas éditer `materials_look.json` ni le lot (sauf son propriétaire) : écrire `docs/plans/archives/66-imola-finition/fragments/pNN.materials_look.json` ou `pNN.lot.json`, dans la structure du fichier cible, avec les seules clés à ajouter ou changer. `families` d'un fragment : **seulement les règles à ajouter** (le prompt 12 les concatène), jamais la liste complète. `multilayer` : par matériau, un matériau dans un seul fragment (sols au 06, chaussée au 07). `familiesMinQuality: "Haut"` : fragment du 09.

Changement voulu chez un autre propriétaire : le décrire dans `fragments/pNN.demande.md`. Autre source commune : retouche ciblée (`Edit`, jamais `Write`), non commitée (prompt 12), signalée dans `pNN.demande.md`.

## Commit et économie

- Commit de ses seuls fichiers propres et fragments : `git add <chemins>` puis `git commit -m <message> -- <chemins>` ; `index.lock` : réessayer. Jamais `git add -A`, `stash`, `checkout` ni `reset`. Un changement d'autrui dans `git status` n'est pas à traiter.
- Scratchpad partagé : travailler dans un sous-dossier `pNN/`.
- `inventaire.tsv` : le filtrer par script, ne jamais l'afficher en entier. Ne pas charger le GLB sauf besoin de géométrie. Aucune image ouverte sauf décision impossible autrement (5 au plus).
- Noms de matériaux à suffixe `.001` : échapper le point dans les expressions et rejouer chaque expression sur l'inventaire.
