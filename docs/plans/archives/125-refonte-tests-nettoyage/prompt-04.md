# Prompt 04 — RacingGame.DevTools et outils purs

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-projets.md](contrat-projets.md), [contrat-outils.md](contrat-outils.md).

- **Objectif** :
  - créer `src/RacingGame.DevTools`, dont le `Program.cs` analyse les drapeaux ;
  - y déplacer les outils des lignes « 04 » du contrat des outils : fichiers `SessionWriter.cs`, `FfbReplay.cs`, `RoadFramesTool.cs`, `BankReportTool.cs`, `OptimalLapDiagnosis.cs`, `FfbPhysicsBenchmark.cs`, `FfbRealtimeCadenceBenchmark.cs`, plus la méthode `LapDriver.Report` (classe `LapDriverReport`, règle de scission) ;
  - la partie de `HeadlessOptions` qui analyse ces drapeaux part dans une classe `DevToolsOptions`. Usage et messages sont repris à l'identique.
- **Headless** : ces drapeaux sont retirés de `Program.cs` et de `HeadlessOptions`. Passé à Headless, un tel drapeau rend le code 2 avec le message `<drapeau> : outil déplacé dans RacingGame.DevTools (dotnet run --project src/RacingGame.DevTools -c Release -- <drapeau> …)`.
- **Appelants** : chaque appelant des lignes « 04 » est mis à jour, avec le chemin de dll du contrat des projets. `tools/godot/verify_vehicle.gd` lance aujourd'hui `dotnet run --no-build` sur le projet Headless pour `--write-session` : il vise désormais DevTools. Les docs qui citent ces drapeaux sont corrigées.
- **Ne pas modifier** : la logique des outils ; aucune assertion ni aucun libellé de contrôle.
- **Validation** :
  - build Release de DevTools et de Headless ;
  - invariant `RG_LIST`, sans écart ;
  - lancement de contrôle de chaque drapeau, selon le contrat des outils ;
  - `python -I tools/check_docs.py` sans nouvelle erreur ;
  - `./tools/rg-only-from-diff.ps1 -Check`.
- **Critère de sortie** : commit `refactor(plan 125): outils purs dans RacingGame.DevTools`.
