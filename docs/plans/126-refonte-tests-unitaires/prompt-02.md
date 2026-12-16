# Prompt 02 — Socle des projets de tests

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-socle.md](contrat-socle.md).

- **Objectif** : créer les 11 projets de tests, leurs règles de build et les paliers `unit` et `architecture` de `tools/test.ps1`, sans porter aucun contrôle.
- Fichiers de départ : `src/Directory.Build.props`, `src/Directory.Build.targets`, `src/ProjectGraph.props`, `src/GardeFous.targets` (règle RG0008 de la tâche des règles de projet), `src/RacingGame.Analyzers/SimpleRulesAnalyzer.cs` (`SimpleRulesAnalyzer.Check`), `src/determinisme-adaptateurs.txt`, `tools/test.ps1`, `RacingGame.sln`, les `csproj` de Physics, Session, AI, ForceFeedback, Controls, Audio, Frontend et Host (pour `InternalsVisibleTo`).
- **Étapes** : exécuter le contrat dans l'ordre : règles de build, `tests/ProjectGraph.props`, projet `Tests.Support`, un projet d'assemblage complet (build, un test qui passe), puis les dix autres sur le même modèle, solution et filtres, paliers de `tools/test.ps1`.
- **Difficulté connue** : l'interaction entre `RgProjectGraphTask` et le graphe de `tests/` (entrées `RgProject` additionnelles, `Root` pointant sur `src/`) et le double référencement de `RacingGame.Analyzers` dans `Analyzers.Tests` (analyseur injecté par `src/Directory.Build.targets`, plus référence normale). Si une règle de build ne se laisse pas appliquer sans changer son sens, s'arrêter : `Bloqué (échec : <règle et message>)`.
- **Ne pas modifier** : les règles RG0001 à RG0009 et RG2xxx autres que les deux assouplissements du contrat ; `verify.ps1` ; `ArchitectureScenarios`.
- **Contrôles** : build Release de `tests/unit.slnf` et `tests/architecture.slnf` sans avertissement ; `./tools/test.ps1 -Palier unit,architecture` deux fois (graines différentes) : 11 tests passent ; build Release de `src/RacingGame.Physics.Headless` ; `RG_ONLY="architecture : dépendances des projets|gel|garde-fous"` ; `python -I tools/check_plans.py`.
- **Critère de sortie** : commit `test(plan 126): socle des projets de tests xUnit`. Acquis : versions des paquets, noms exacts des types de `Support`, commande des paliers.
