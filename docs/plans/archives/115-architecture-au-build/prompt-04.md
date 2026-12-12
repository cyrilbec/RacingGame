# Prompt 04 — Analyseur partout et règles simples

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-analyseur.md](contrat-analyseur.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : brancher l'analyseur dans tous les projets, puis `RG2001`, `RG2002`, `RG2006`, `RG2007`, `RG2008`, `RG2010`, `RG2011` et les deux ajouts `RS0030`.
- Fichiers de départ : `src/Directory.Build.targets`, `src/RacingGame.Analyzers/` (`ContractLogicAnalyzer`, `NativeParityAnalyzer`), `ArchitectureScenarios` (`VerifyNativeCalls`, `VerifyInternalsVisibleTo`, `VerifySinglePauseCaller`, `VerifyGearboxKind`, `VerifyConfigFileOwner`, `VerifyCoordinateConversions`, `VerifyGodotResolverException`), `FrontiereScenarios` (`InputToken`, `ImageOnlyHits`, `LauncherToken`), `GardeFousScenarios.WriteGodotProject`.
- À retirer des scénarios après preuve : les méthodes citées (pour `VerifyGodotResolverException`, seule la recherche dans les sources : la cohérence des listes reste) ; `InputToken` ; `DllImport|LibraryImport|Process\.Start` de `LauncherToken`. `VerifyClientComposition` reste.
- Scénarios d'itération : `RG_ONLY=garde-fous|architecture|frontière : client image|frontière : launcher`.
- Critère de sortie : chaque règle a sa preuve ; solution complète compilée sans nouvelle exception ; empreintes non touchées.
