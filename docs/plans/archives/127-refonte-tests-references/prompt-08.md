# Prompt 08 — Projet banc

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-projets.md](contrat-projets.md), [contrat-portage.md](contrat-portage.md), [contrat-inventaire.md](contrat-inventaire.md).

- **Objectif** : créer `tests/RacingGame.Bench`, y porter les sites `porte:Bench` (contrôles de `Bench/` et sites de genre `banc`) et remplacer le palier `bench` de `tools/test.ps1`.
- Fichiers de départ : `inventaire-restes.tsv`, `src/RacingGame.Physics.Headless/Bench/CostBench.cs`, `RealtimeBench.cs`, `FfbRateBench.cs`, `PilotAxisDelayBench.cs`, `src/RacingGame.Physics.Headless/Registres/RealtimeAdversaireChecks.cs` (`RealtimeAdversaireChecks.Register`), `ControlsCockpitChecks.cs`, `src/RacingGame.Physics.Headless/Program.cs` (option `--bench`), `tools/test.ps1` (`Test-BenchDiff`, palier `bench`, `bench-si-diff`), `tools/native/run-bench.ps1`. Le sous-agent ne cherche rien d'autre.
- **À faire** :
  1. projet et solution `tests/bench.slnf` ; `xunit.runner.json` non parallèle (contrat) ; entrées dans `RacingGame.sln` et `tests/ProjectGraph.props`.
  2. un `Fact` par contrôle de banc, corps et seuils inchangés ; lignes `~` et `AVERT` conservées sur la sortie du test ; allocations en collection `Allocations`.
  3. `tools/test.ps1` : palier `bench` = `dotnet test tests/bench.slnf` (`-Only` = filtre) ; `bench-si-diff` avec le motif `^tests/RacingGame\.Bench/` en plus de l'actuel.
  4. `tests/README.md` : paragraphe du projet, machine au repos.
- **Ne pas** : changer un seuil ou une cadence (les fréquences par défaut sont impératives) ; élargir une tolérance ; lancer le banc complet (un contrôle à la fois, `-Only`, machine au repos, aucune autre charge). Un `AVERT` de cadence se signale et se confirme au repos.
- **Contrôles** : contrat de portage, avec `./tools/test.ps1 -Palier bench -Only <fragment>` pour un contrôle par fichier de banc ; relever tout `AVERT`.
- **Critère de sortie** : commit `test(plan 127): projet banc`. Acquis : contrôles portés par fichier, `AVERT` relevés, `Skip`, nom exact du palier.
