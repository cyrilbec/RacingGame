# Prompt 03 — Tests des règles RG2001 à RG2009

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-analyseurs.md](contrat-analyseurs.md).

- **Objectif** : tester en mémoire `SimpleRulesAnalyzer`, `DeterminismAnalyzer` et `PhysicsDirectionAnalyzer` (lignes « 03 » du contrat), puis retirer de la sonde de build les cas devenus redondants.
- Fichiers de départ : `src/RacingGame.Analyzers/SimpleRulesAnalyzer.cs`, `DeterminismAnalyzer.cs`, `PhysicsDirectionAnalyzer.cs`, `ProjectScope.cs` (`ProjectScope.Has`, `ProjectScope.Directory`) ; `src/RacingGame.Physics.Headless/GardeFousScenarios.Analyseur.cs` (`AnalyseurCases`), `GardeFousScenarios.Determinisme.cs` (`DeterminismeCases`), `GardeFousScenarios.Physique.cs` (`PhysiqueCases`), `GardeFousScenarios.cs` (`GardeFousScenarios.Verify`) ; `tests/RacingGame.Analyzers.Tests`.
- **Étapes** :
  1. Une classe de tests par analyseur et un petit utilitaire de test commun (source, fichiers additionnels, assemblage, options globales) dans `tests/RacingGame.Analyzers.Tests`. Les sources sont celles des cas de `GardeFousScenarios` pour leur code, ramenées à ce qu'il faut à l'analyseur ; un cas qui passe par règle.
  2. Pour `DeterminismAnalyzer` : membre refusé dans un type non exempté (casse), même membre dans un type exempté de `determinisme-adaptateurs.txt` (passe), `*` (passe), entrée de liste sans type correspondant (casse, règle RG2009 de fin de compilation).
  3. Retirer de `GardeFousScenarios` les cas dont le code est testé ici (RG2001, RG2002, RG2006, RG2009, RG2003 à RG2005), selon la section « Retrait » du contrat, sans toucher au reste ni à `gel.txt`.
- **Ne pas modifier** : les analyseurs, leurs messages, leurs numéros ; aucun test ne se règle sur un message en entier.
- **Contrôles** : build Release de `tests/RacingGame.Analyzers.Tests` et de Headless ; `./tools/test.ps1 -Palier architecture -Only Analyzers.Tests` ; `RG_ONLY="garde-fous"` ; `./tools/rg-only-from-diff.ps1 -Check`.
- **Critère de sortie** : commit `test(plan 126): règles RG2001 à RG2009 de l'analyseur testées`. Acquis : nombre de tests par analyseur, cas retirés de la sonde.
