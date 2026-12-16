# Contrat — socle des projets de tests

Lu par le prompt 02. Les prompts suivants s'appuient sur ses « Acquis » ; un prompt peut ajouter un projet ou une référence à `tests/ProjectGraph.props`, pas renommer.

## Projets (dossiers sous `tests/`, SDK `Microsoft.NET.Sdk`)

| Projet | Références (ProjectReference) | Rôle |
|---|---|---|
| `RacingGame.Tests.Support` | `RacingGame.Physics` | bibliothèque : chemins, chargement des véhicules, ordre aléatoire, culture |
| `RacingGame.Physics.Tests`, `.Session.Tests`, `.AI.Tests`, `.ForceFeedback.Tests`, `.Controls.Tests`, `.Audio.Tests`, `.Frontend.Tests`, `.Host.Tests` | l'assemblage testé (`RacingGame.<X>`) et `RacingGame.Tests.Support` | unitaires |
| `RacingGame.Analyzers.Tests` | `RacingGame.Analyzers`, `RacingGame.Tests.Support` | règles Roslyn |
| `RacingGame.Architecture.Tests` | `RacingGame.Host`, `RacingGame.Host.Contract`, `RacingGame.Tests.Support` | règles lues sur sources et assemblages |

Chaque projet : `Aot="false"` dans le graphe, `OutputType` Exe (xUnit v3), un fichier `xunit.runner.json` copié en sortie (`parallelizeTestCollections` vrai, `maxParallelThreads` `default`), un fichier `Socle.cs` avec un test `Le_projet_teste_son_assemblage` (le nom de l'assemblage testé figure dans la liste attendue). Aucun autre test.

## Fichiers à créer

- `tests/Directory.Build.props` : importe `..\src\Directory.Build.props`, puis `ConcurrentGarbageCollection` à `false`, `IsPackable` à `false`.
- `tests/Directory.Build.targets` : importe `ProjectGraph.props` (celui de `tests/`) puis `..\src\Directory.Build.targets`.
- `tests/ProjectGraph.props` : une entrée `RgProject` par projet ci-dessus, `Category="tests"`, `Aot="false"`, `References` comme dans le tableau, `Packages` de la liste ci-dessous.
- `tests/unit.slnf` (les 8 projets d'assemblage) et `tests/architecture.slnf` (`Analyzers.Tests`, `Architecture.Tests`) ; les 11 projets entrent dans `RacingGame.sln`, dossier de solution `tests`.

## Paquets (versions : dernières stables au moment du prompt, notées dans les Acquis)

`xunit.v3`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` pour chaque projet de tests ; `Support` prend le paquet minimal qui fournit les interfaces d'ordre (`xunit.v3.extensibility.core`) ; `Analyzers.Tests` ajoute `Microsoft.CodeAnalysis.CSharp.Analyzer.Testing` (vérificateur `DefaultVerifier`, aucun adaptateur xUnit) et `Microsoft.CodeAnalysis.CSharp`. Toute entrée de `tests/ProjectGraph.props` liste exactement ses paquets (RG0001).

## Contenu de `RacingGame.Tests.Support`

- `TestPaths` : `Repository` (remonte depuis `AppContext.BaseDirectory` jusqu'au dossier de `RacingGame.sln`), `Source` (`src/`), `Content` (`content/`), `Vehicles` (`content/vehicles`), `VehicleManifest(id)`.
- `TestVehicles` : `ReferenceId` (`2024_porsche_992_gt3_r`), `SecondId` (`mercedes_amg_gt3`), `Specs(id)` = `VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id)).Physics.ToVehicleSpecs()`, sans variante d'environnement (le A/B de `HarnessLoader` n'existe pas en test).
- `SeededOrder` : implémente `ITestCaseOrderer` et `ITestCollectionOrderer`, mélange avec `System.Random` semé par la variable d'environnement `RG_TEST_SEED` (entier) ; absente, la graine vient de `Random.Shared` et s'écrit sur `Console.Error` (`graine : <n>`). Une entrée est ajoutée à `src/determinisme-adaptateurs.txt` (RG2009) avec sa raison.
- `InvariantCultureFixture` : fixture d'assemblage qui pose `CultureInfo.DefaultThreadCurrentCulture` et `DefaultThreadCurrentUICulture` à la culture invariante.
- Chaque projet de tests porte `[assembly: TestCaseOrderer(typeof(SeededOrder))]`, `[assembly: TestCollectionOrderer(typeof(SeededOrder))]`, `[assembly: AssemblyFixture(typeof(InvariantCultureFixture))]` et une classe `[CollectionDefinition("Allocations", DisableParallelization = true)]`.

## Règles de build modifiées (minimum)

- `src/RacingGame.Analyzers/SimpleRulesAnalyzer.cs`, `Check` : RG2001 admet un ami dont le nom commence par `RacingGame.` et finit par `.Tests` ; le message le dit.
- `src/GardeFous.targets`, `RgProjectRulesTask` : RG0008 ne s'applique pas aux projets dont le nom finit par `.Tests` (comme `RacingGame.Physics.Headless`).
- `InternalsVisibleTo Include="RacingGame.<X>.Tests"` dans les `csproj` de Physics, Session, AI, ForceFeedback, Controls, Audio, Frontend et Host ; les entrées de Headless restent.
- Les sondes de `GardeFousScenarios` copient `src/` seul : elles ne changent pas. `ArchitectureScenarios.VerifyProjects` non plus.

## `tools/test.ps1`

Paliers `unit` et `architecture` ajoutés à `ValidateSet` et à `tout` (en tête). `unit` : `dotnet test tests/unit.slnf -c Release` ; `architecture` : `dotnet test tests/architecture.slnf -c Release`. `-Only` devient `--filter "FullyQualifiedName~<fragment>"`. Le script tire une graine (`Get-Random`) si `RG_TEST_SEED` est absente, la pose et l'écrit (`Graine : <n>`), imprime une ligne `DUREE` par palier (`Measure-Step`). Ne pas modifier `verify.ps1`.
