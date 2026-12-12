# Contrat — garde-fous MSBuild

Lu par les prompts 02 et 03. Fichier : `src/GardeFous.targets`, importé par `src/Directory.Build.targets` (à la racine de `src/` pour que `CopyTree` le recopie). Tâches en ligne `RoslynCodeTaskFactory`, comme `RgProjectGraphTask`. Chaque erreur nomme le fichier fautif et porte son code.

## RG0002 — contournement (cible `BeforeTargets="CoreCompile"`, tous les projets)

| Refusé | Lu dans |
|---|---|
| `dotnet_diagnostic.<RG\d{4} ou RS0030>.severity` différent de `error` ; tout `dotnet_analyzer_diagnostic[.category-*].severity` à `none`, `silent`, `suggestion` ou `warning` | `@(EditorConfigFiles)`, `@(GlobalAnalyzerConfigFiles)` (vérifier qu'un `.editorconfig` de sous-dossier y figure, sinon les chercher) |
| `CodeAnalysisRuleSet` non vide | propriété |
| `RunAnalyzers` ou `RunAnalyzersDuringBuild` = `false` | propriétés |
| `NoWarn` ou `WarningsNotAsErrors` contenant `RG\d{4}` ou `RS0030` | propriétés évaluées |
| `RacingGame.Analyzers` absent de `@(Analyzer)` là où il est branché ; analyseur BannedApi absent sur un projet « client » | items |
| `#pragma warning disable` sans code, ou visant `RG*`/`RS0030` ; `SuppressMessage` sur ces codes | texte de `@(Compile)` (mêmes expressions que `GardeFousScenarios.Violations`) |
| `ImportDirectoryBuild` | texte du `.csproj` |

`GardeFousScenarios.Violations` garde seulement `ImportDirectoryBuild` et le fichier de dettes (un import désactivé coupe aussi ce contrôle).

## Règles de projet (cible `BeforeTargets="ResolveProjectReferences"`)

| Code | Règle | Détail |
|---|---|---|
| `RG0005` | SDK | `Godot.NET.Sdk/…` pour `RacingGame.Client.Godot`, `Microsoft.NET.Sdk` ailleurs (attribut `Sdk` du `.csproj`) |
| `RG0006` | tâche `<MSBuild Projects>` du `.csproj` | liste exacte = nouvel attribut `BuildTasks` de `RgProject` (`RacingGame.Composition` pour Godot et Launcher, vide ailleurs) ; aucun de ces projets aussi en `ProjectReference` |
| `RG0007` | AOT | `IsAotCompatible` vrai et `WarningsAsErrors` contenant les codes IL de `ArchitectureScenarios.AotWarnings` ; exemptés par un attribut `Aot="false"` de `RgProject` : `Client.Godot`, `Launcher`, `Physics.Headless`, `Analyzers`, `HeaderGenerator` |
| `RG0008` | 500 lignes au plus par fichier de `@(Compile)` sous le dossier du projet (hors `obj/`) | pas pour `Physics.Headless` ; code tiers listé dans `src/code-tiers.txt` (les quatre `Bindings/fmod*.cs`) ; une entrée sans fichier est une erreur ; aucune autre exception |
| `RG0009` | aucun `vehicle.json`, `stage.json`, `vegetation.json`, `species.json` sous le dossier du projet | ignorer `bin/`, `obj/`, `.godot/` et les points d'analyse (jonctions vers `content/`) |
