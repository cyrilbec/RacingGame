# Contrat — outils hérités du plan 60

Lu par tous les prompts sauf 20. Le prompt 01 complète ce fichier avec les noms exacts et les colonnes de l'inventaire. Habillage, `place_undergrowth.py` et `person_*` viennent des prompts 19, 20 et 23 du plan 60 : absents tant qu'ils ne sont pas faits.

| Besoin | Outil du plan 60 |
|---|---|
| Lot d'un circuit (vibreurs, objets, familles d'images) | `tools/content/trackside/lots/<id>.json` ; recette `tools/content/assetto_corsa/recipes/<id>.json`, clé `trackside` |
| Chaîne réversible du GLB | `./tools/content/build-trackside.ps1 -Stage <id>` (`glb_edit.py`) ; jamais `-Store` depuis un worktree |
| Piles de pneus, habillage | `TracksideField.cs` ; `dressing.json` par `place_dressing.py` et `dressing/<id>.json` |
| Rubans de chaussée | `ribbons.json`, `RoadRibbons.cs`, `build_marks.py`, `verify_ribbons.gd` |
| Familles et aspect | `materials_look.json` : `families`, `familiesMinQuality`, `grass`, `look`, `opaque` ; familles `grillage`, `tole`, `toile`, `crepi`, `vitrage`, `vehicule` |
| Bibliothèques | `content/trackside/` (`build-trackside-library.ps1`), `content/vegetation/` (`saw_palmetto`, `scrub`, `slash_pine` en plus des anciennes) |
| Sous-bois | `place_undergrowth.py` |

Documentation : `tools/content/trackside/README.md`, `content/stages/README.md`, `src/clients/RacingGame.Client.Godot/Track/README.md`.

## Règles

Toute nouveauté est pilotée par un fichier ou une clé de Long Beach ; les autres circuits ne changent pas. `obstacles.json` et `terrain.bin` ne changent jamais. Objets sans collision, derrière le premier obstacle. Textures CC0 ou générées (`SOURCES.md`) ; inventaire et photos éventuelles : `C:\Projets\RacingGame-ressources\references\long_beach\`, jamais en texture ; aucune marque réelle ajoutée.
