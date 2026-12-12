# Prompt 02 — Contournements refusés au build

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-msbuild.md](contrat-msbuild.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : créer `src/GardeFous.targets` avec la section `RG0002` du contrat MSBuild.
- Fichiers de départ : `src/Directory.Build.targets` (tâche `RgProjectGraphTask`), `src/RacingGame.Physics.Headless/GardeFousScenarios.cs` (`Cases`, `Violations`, `ActiveEverywhere`).
- L'analyseur n'est pas encore branché partout : la vérification de présence dans `@(Analyzer)` porte sur les projets où `Directory.Build.targets` le référence.
- Scénarios d'itération : `RG_ONLY=garde-fous`.
- Critère de sortie : un cas par ligne du tableau `RG0002` échoue au build avec ce code ; témoins et solution complète compilent.
