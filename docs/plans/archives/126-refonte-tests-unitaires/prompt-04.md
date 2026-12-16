# Prompt 04 — Tests des règles de contrat, de saisie et de parité

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-analyseurs.md](contrat-analyseurs.md).

- **Objectif** : tester `SourceTextAnalyzer`, `ContractLogicAnalyzer` et `NativeParityAnalyzer` (lignes « 04 »), retirer les cas de sonde redondants, puis créer les règles désignées `analyseur:<RGnnnn>` par `inventaire.tsv` qui n'existent pas encore.
- Fichiers de départ : `src/RacingGame.Analyzers/SourceTextAnalyzer.cs`, `ContractLogicAnalyzer.cs`, `NativeParityAnalyzer.cs`, `AnalyzerReleases.Unshipped.md` ; `src/RacingGame.Physics.Headless/GardeFousScenarios.Analyseur.cs` (`AnalyseurCases`), `GardeFousScenarios.cs` (`GardeFousScenarios.Cases`, cas « G3 », « G4 », « G5 ») ; `inventaire.tsv` du plan (lignes `architecture` de cible `analyseur:`) ; `tests/RacingGame.Analyzers.Tests` (utilitaire de test du prompt 03, voir ses Acquis).
- **Étapes** :
  1. Tester chaque règle (casse, passe) comme au prompt 03. `NativeParityAnalyzer` : fournir `rg_host.h` et la liste `contrat-utilitaires.txt` en fichiers additionnels, assemblage `RacingGame.Host.Native` ; `ContractLogicAnalyzer` : assemblage `RacingGame.Host.Contract`.
  2. Retirer de `GardeFousScenarios` les cas RG1003, RG1004 (hors `rg_frame_view.h`, qui est RG0004), RG1005, RG2007, RG2008, RG2010 et RG2011.
  3. Pour chaque ligne `analyseur:<RGnnnn>` non encore couverte par un analyseur : écrire la règle dans l'analyseur le plus proche (numéro libre suivant dans `AnalyzerReleases.Unshipped.md`), ses tests, puis le build complet de `src/` pour constater qu'aucun projet n'est cassé. S'il n'y en a aucune, passer l'étape. Une règle qui casse le build de plus de trois fichiers existants est abandonnée : la ligne passe en `test:<raison>` dans l'inventaire et le prompt 05 ou 06 la porte.
- **Ne pas modifier** : la sémantique des règles existantes ; les cas MSBuild de la sonde.
- **Contrôles** : build Release de `src/RacingGame.Host.Native`, `tests/RacingGame.Analyzers.Tests` et Headless ; `./tools/test.ps1 -Palier architecture -Only Analyzers.Tests` ; `RG_ONLY="garde-fous"` ; `./tools/rg-only-from-diff.ps1 -Check`.
- **Critère de sortie** : commit `test(plan 126): règles de contrat, de saisie et de parité testées`. Acquis : nombre de tests par analyseur, règles créées, lignes de l'inventaire changées de cible.
