# Prompt 03 — Compilations

Modèle : Sonnet, thinking low

- Objectif et périmètre : réduire `build debug` + `build release` (Acquis 01 et 02) sans perdre de couverture de compilation. Si les deux réunis pèsent moins de 10 % du `total` du prompt 02 : aucun changement, statut `Fait` avec cette mention.
- Fichiers de départ : `tools/verify.ps1` (étapes `build debug` et `build release`, lignes ~96-100, `$buildTarget`, `$buildOptions`) ; `RacingGame.sln` ; `src/*/*.csproj` (références de projet). Le sous-agent ne cherche rien d'autre.
- Pistes, dans l'ordre ; garder celles qui gagnent plus de 5 s :
  1. Le build Debug de la solution compile aussi `RacingGame.Physics.Headless` en Debug, inutile (les scénarios tournent en Release). Remplacer par la compilation Debug des seuls projets nécessaires à Godot, à condition que la réunion « Debug des projets choisis » ∪ « Release du headless et de ses références » couvre tous les projets de `RacingGame.sln` (`dotnet sln list`) ; sinon ajouter les manquants.
  2. Lancer les deux compilations en même temps après un `dotnet restore RacingGame.sln` unique, chacune avec `--no-restore` ; échec si l'une des deux échoue, sorties affichées dans l'ordre.
- Scénarios d'itération : aucun.
- Mesure : deux passes complètes (exception aux validations répétées) ; une erreur de compilation volontaire dans un projet hors Client (puis retirée) doit faire échouer `verify.ps1`.
- Acquis proposés : pistes gardées ; durées `build debug`/`build release` avant et après ; `total` médian.
- Critère de sortie : deux passes complètes réussies, erreur volontaire détectée.
