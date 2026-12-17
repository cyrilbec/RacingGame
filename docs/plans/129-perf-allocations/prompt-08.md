# Prompt 08 — Godot : herbe étalée et sans allocation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-conception.md](contrat-conception.md) (section F), [contrat-preuves.md](contrat-preuves.md).

- Objectif : au saut de caméra, remplir les pavés d'herbe sur plusieurs images (budget 4 ms, plus proche d'abord) au lieu de 60 à 76 ms en une image ; plus d'allocation en roulage établi.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/GrassBlades.cs` (`GrassBlades.Build`, `Fill`, `Take`, `Release`, `_pool`, `_live`, `BudgetMs`, `Slot`, accesseurs ajoutés au prompt 02), `src/clients/RacingGame.Client.Godot/Track/StageMaterials.Grass.cs` (construction de `GrassBlades`), `tools/godot/perf_ablation.gd` (`--grass-jump`, lecture seule), `artifacts/perf-allocations/base.md` (valeurs de base, si présent).
- Étapes :
  1. `Build` : supprimer le « tout d'un coup » du saut ; le budget vaut `JumpBudgetMs` après un saut (tant que `_missing` n'est pas vide depuis le saut), `BudgetMs` sinon ; au moins un pavé par image reste garanti, le plus proche en premier.
  2. Mesure (exclusif machine, mêmes conditions que le prompt 02) : `./tools/godot/perf-ablation.ps1 -GrassJump`. Si le pire `_Process` dépasse 6 ms ou si l'herbe met plus de 90 images à se compléter, un pavé seul est trop cher : scinder `Fill` en deux temps sur deux images (`Place(cell)` et tirages, puis remplissage des tampons par matériau) et remesurer. Deux itérations au plus, sinon `Bloqué (échec : pire _Process X ms)`.
  3. Allocations : `Fill` n'alloue plus de `List<Slot>` (pile de listes recyclées, `Release` les rend), `Take` ne crée plus de `Slot` en roulage établi (réserve préchauffée, section F : un `Slot` par image au plus, seulement quand `_missing` est vide).
  4. `_Process` : boucle `foreach` sur `_live` (dictionnaire de tuples) et `foreach` sur `_materials` à garder sans allocation (énumérateur de structure ou index) ; ne rien changer à l'aspect (ordre des rangs, densité, ombres).
- Ne pas modifier `GrassBlades.gdshader`, ni `StageMaterials.Grass.cs`, sauf une signature imposée par le préchauffage.
- Validation : `dotnet build RacingGame.sln -c Debug` puis `./tools/test.ps1 -Palier unit,architecture`. Mesure de roulage (collectes, sites `ALLOC`) au prompt 09.
- Critère de sortie : build et paliers verts ; `HERBE saut` dans les seuils du critère 9 (valeurs dans le compte rendu et dans `artifacts/perf-allocations/herbe.md`) ; `Build` ne contient plus de chemin « tout d'un coup ». Commit de `GrassBlades.cs`.
