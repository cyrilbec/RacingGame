# Chantier « architecture au build » — index

Orchestrateur : Haiku, thinking low

Objectif : toute entorse aux règles 1 à 24 du cadrage fait échouer la compilation, avec un code et le fichier fautif.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 115-architecture-au-build

## Règles communes

- Aucune tolérance ni fichier de dettes : une violation existante bloque le prompt.
- Aucun changement de comportement du jeu : empreintes du solveur intactes.
- Validation : `RG_ONLY` à chaque prompt ; suite complète au dernier.

## Contrats figés

- [contrat-preuves.md](contrat-preuves.md) : preuves par build négatif, retrait des scénarios.
- [contrat-msbuild.md](contrat-msbuild.md) : `RG0002`, `RG0005` à `RG0009`.
- [contrat-analyseur.md](contrat-analyseur.md) : branchement, `RG2001` à `RG2011`, ajouts `RS0030`.

## Acquis

- Prompt 01 : RS0030 reproduit sur RacingGame.Client.Probe ; refusés : `.editorconfig` severity none et `-p:NoWarn=RS0030` ; passent : `-p:RunAnalyzers=false` et `#pragma warning disable RS0030` (à fermer au prompt 02).
- Prompt 01 : build RacingGame.sln après clean 10,42 s ; second build sans changement 3,06 s ; 0 erreur.
- Prompt 02 : `GardeFous.targets` importé par `Directory.Build.targets` ; RG0002 lit `@(EditorConfigFiles)`, `@(Analyzer)`, `@(Compile)` (hors obj/bin/.godot) ; les littéraux interdits (pragma, Suppress, ImportDirectoryBuild) sont coupés en chaînes dans toute source ou .targets lus par le dépôt.
- Prompt 02 : cas de retrait d'analyseur = cible csproj `BeforeTargets=CoreCompile` qui précède celle de GardeFous.targets ; nouveaux cas dans `GardeFousScenarios.<Domaine>.cs` via une méthode `xxxCases()` ajoutée à `Cases()`.
- Prompt 03 : RG0005 à RG0009 sont dans `RgProjectRulesTask` (`GardeFous.targets`) ; `RgProject` porte `BuildTasks` et `Aot="false"`, et `src/code-tiers.txt` liste le code tiers exempté de la taille.
- Prompt 03 : `VerifyProjects` ne compare plus que projets, références et paquets ; `VerifyAot`, `VerifyFileSizes` et `VerifyContentOutsideSrc` sont retirés. Le cas G2 utilise `NoWarn` `IL2026;IL2057` au lieu de `IsAotCompatible=false`.
- Prompt 04 : analyseur branché partout, RG2001/2002/2006/2007/2008/2010/2011 et RS0030 (ConfigFile, Process) prouvés par 9 cas, contrôles équivalents retirés des scénarios.
- Prompt 04 : le témoin launcher exige un restore préalable de Composition dans l'arbre temporaire (fait dans `Build`).
- Prompt 05 : RG2003, RG2004, RG2005 prouvés par build, chacun vu échouer (« diagnostic absent ») analyseur coupé puis réussir avec lui. Le cas « moins de 5 composants *Model » est prouvé par renommage du suffixe dans l'arbre temporaire.
- Prompt 05 : une constante n'est pas une référence de type dans l'IL ; l'analyseur ignore les `IFieldReferenceOperation` des champs `const`.
- Prompt 06 : RG2009 (`DeterminismAnalyzer`) lit appels, méthodes de groupe, créations et propriétés ; exceptions dans `src/determinisme-adaptateurs.txt` (`Assemblage;Type;raison`, `*`), entrée sans type = erreur ; descripteur de fin de compilation séparé (RS1037).
- Prompt 06 : 4 entrées de l'ancienne liste étaient superflues (aucun appel refusé) et n'ont pas été reprises ; `VerifyDeterminism` et les aides IL sont retirés.
- Prompt 07 : `check-boundary.ps1` en PreBuildSteps Win64 des deux TargetRules ; prouvé sur RacingGameEditor (échec nommant le fichier au 1er et 2e lancement, succès après retrait), sans build.ps1.
- Prompt 07 : réserve UBT : après invalidation du makefile, le premier build saute PreBuildSteps ; build.ps1 reste le filet. Cible Game non compilée.

## Prompts

- [Prompt 01 — Mesures préalables](prompt-01.md) — Fait
- [Prompt 02 — Contournements refusés au build](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Règles de projet au build](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Analyseur partout et règles simples](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Sens solveur et présentation](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Déterminisme au build](prompt-06.md) — Fait — dépend de 04
- [Prompt 07 — Frontière Unreal au pré-build](prompt-07.md) — Fait
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 05, 06, 07
