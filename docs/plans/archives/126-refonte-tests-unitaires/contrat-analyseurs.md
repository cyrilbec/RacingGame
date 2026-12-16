# Contrat — tests des règles de l'analyseur

Lu par les prompts 03 et 04. Projet `tests/RacingGame.Analyzers.Tests` créé au prompt 02.

## Modèle de test

- Un test = une source C# minimale, les fichiers additionnels que la règle lit (`AdditionalFiles`), les options globales (`build_property.MSBuildProjectDirectory`) et le nom d'assemblage compilé, avec les diagnostics attendus (code, ligne, fragment du message) ou aucun.
- Outil : `CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>` de `Microsoft.CodeAnalysis.Testing` sur le cadre de référence de l'exécution. Chaque règle a au moins un cas qui casse (un diagnostic précis) et un cas qui passe (témoin).
- Les messages exacts ne sont figés que par leur fragment utile (nom de l'élément fautif), comme les `Fragments` des cas de `GardeFousScenarios`.

## Règles et cas de départ (les cas de `GardeFousScenarios.*.cs`, méthodes `AnalyseurCases`, `PhysiqueCases`, `DeterminismeCases`, `Cases`)

| Prompt | Analyseur | Codes | Source des cas |
|---|---|---|---|
| 03 | `SimpleRulesAnalyzer` | RG2001, RG2002, RG2006 | `AnalyseurCases` |
| 03 | `DeterminismAnalyzer` | RG2009 (membre refusé, type exempté par la liste, entrée de liste sans type) | `DeterminismeCases` |
| 03 | `PhysicsDirectionAnalyzer` | RG2003, RG2004, RG2005 | `PhysiqueCases` |
| 04 | `SourceTextAnalyzer` | RG2007, RG2008, RG2010, RG2011 | `AnalyseurCases` |
| 04 | `ContractLogicAnalyzer` | RG1005 | `Cases` (cas « G5 ») |
| 04 | `NativeParityAnalyzer` | RG1003, RG1004 | `Cases` (cas « G3 » et « G4 », en-tête `rg_host.h` fourni en fichier additionnel) |

Un cas qui lit un fichier du dépôt (liste d'adaptateurs, `rg_host.h`) l'embarque sous forme de texte minimal dans le test, sauf `rg_host.h` lu en entier depuis `TestPaths.Source`.

## Retrait des cas de sonde

Un cas de `GardeFousScenarios` dont la règle Roslyn est testée ici est retiré de la sonde (la liste `Cases`, la méthode et le fichier devenus vides). Restent dans la sonde (`ContournementCases`, `ReglesCases`, cas « G1 », « G2 », « G4 rg_frame_view.h ») : les cas RG0001, RG0002, RG0004 à RG0009, RS0030 et les témoins nécessaires à ces cas. `GardeFousScenarios.Verify` garde ses sondes G6 et G7 (`UnrealBoundary`, `ActiveEverywhere`, `UnrealVocabulary`). La ligne de `gel.txt` de la sonde ne change pas : c'est le même contrôle.
