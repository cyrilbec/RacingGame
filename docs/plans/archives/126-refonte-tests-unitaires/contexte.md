# Chantier « refonte des tests : unitaire et architecture » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Cadrage, symptôme, critères de réussite et pré-mortem : [cadrage-refonte-tests.md](../etudes/cadrage-refonte-tests.md) (option D, décidée le 2026-12-15). Ce plan est le deuxième des trois que prévoit la fiche. Le premier (plan 125, archivé : [contexte](../archives/125-refonte-tests-nettoyage/contexte.md)) a sorti les outils et le calibrage dans `RacingGame.Harness` et `RacingGame.DevTools`, rangé les scripts Godot dans `tests/godot/`, créé `tools/test.ps1` et gelé l'ancienne suite (`gel.txt`, contrôle « gel »). Le plan 3 (références, bout en bout, banc, suppression de l'ancien projet) s'écrira à son lancement.

## Faits établis (2026-12-16)

- Aucun projet de test xUnit n'existe : `tests/` ne contient que `godot/`. `src/Directory.Build.props` et `.targets` ne s'appliquent qu'à `src/` ; `src/ProjectGraph.props` est la source du graphe (RG0001) et `ArchitectureScenarios.VerifyProjects` exige que ses entrées soient exactement les `.csproj` de `src/`.
- Les règles de build qui frapperaient un projet de tests : RG0001 (entrée dans le graphe), RG0005 (SDK `Microsoft.NET.Sdk`), RG0007 (AOT, `Aot="false"` à déclarer), RG0008 (500 lignes par fichier, `RacingGame.Physics.Headless` seul exempté), RG2001 (`InternalsVisibleTo` : seuls `Headless` et `Harness` y ont droit), RG2009 (non-déterminisme : horloge, culture, aléa non semé ; liste `src/determinisme-adaptateurs.txt`).
- Les contrôles unitaires sont des `c.Run(libellé, méthode)` des `Registres/*Checks.cs` de `RacingGame.Physics.Headless`, qui échouent par exception. Les 21 registres appellent des classes `*Scenarios` du même projet ; `SuiteContext` fournit chargeurs et chemins. Un registre peut produire plusieurs libellés (boucle `foreach` par véhicule ou par client).
- `GardeFousScenarios.Verify` est un seul contrôle qui copie `src/` dans un dossier temporaire, y viole une règle et relance `dotnet build` (une cinquantaine de cas). Les cas visant une règle Roslyn (RG1003 à RG1005, RG2001 à RG2011) deviennent des tests en mémoire de `RacingGame.Analyzers` ; ceux des cibles MSBuild (RG0001, RG0002, RG0004 à RG0009, RS0030) ne s'y testent pas et restent dans cette sonde jusqu'au plan 3.
- L'analyseur n'a aucun test. `RacingGame.Analyzers` contient `ContractLogicAnalyzer`, `DeterminismAnalyzer`, `NativeParityAnalyzer`, `PhysicsDirectionAnalyzer`, `SimpleRulesAnalyzer` et `SourceTextAnalyzer`.
- Les scénarios d'architecture lisent des sources C#, C++ (Unreal), GDScript, JSON et des en-têtes, ou réfléchissent sur les assemblages. Ils ne sont pas convertibles en règles Roslyn, qui ne voient que le C# du projet compilé. Le cadrage admet dans ce cas un test d'architecture avec la raison écrite.

## Décisions

- 2026-12-16 : **xUnit v3** (recommandé par la fiche : parallélisme par défaut, capture de la console). Question ouverte de la fiche, tranchée ici ; l'utilisateur peut la rouvrir avant le lancement.
- 2026-12-16 : **règles de build de `tests/`** : `tests/Directory.Build.props` et `.targets` importent ceux de `src/`. Les projets de tests ont leur propre `tests/ProjectGraph.props` (catégorie `tests`), importé avant `src/Directory.Build.targets`. Le graphe de `src/` ne change pas, donc `VerifyProjects` non plus.
- 2026-12-16 : **assouplissements limités** : RG2001 admet un ami `RacingGame.*.Tests` ; RG0008 exempte les projets `*.Tests`, comme `Headless` aujourd'hui (les fichiers de scénarios déplacés dépassent souvent 500 lignes). Aucune autre règle ne change.
- 2026-12-16 : **un projet de support** `tests/RacingGame.Tests.Support` porte ce que les projets de tests partagent (chemins du dépôt, chargement des véhicules, ordre aléatoire à graine, collections). RG0001 interdit de compiler des sources hors du dossier du projet : un dossier partagé ne suffit pas.
- 2026-12-16 : **unitaire = court, sans circuit, sans processus, sans horloge**. Tout contrôle qui charge un circuit, lance un lanceur de tours, un processus, un tube nommé, l'hôte natif ou lit l'horloge reste dans l'ancienne suite (`reste`), pour les références du plan 3. Règles exactes : [contrat-classement.md](contrat-classement.md).
- 2026-12-16 : **un test par libellé**, `DisplayName` égal à l'ancien libellé (traçabilité), corps inchangé. Aucune assertion, aucun seuil ni aucune valeur attendue ne change. Une boucle d'enregistrement devient un `Theory`.
- 2026-12-16 : **architecture = `RacingGame.Architecture.Tests`** (lecture de sources et réflexion, sans session) **et `RacingGame.Analyzers.Tests`** (règles Roslyn). Une règle déjà garantie par un garde-fou de compilation est retirée avec la raison écrite, sans test. Les nouvelles règles Roslyn ne se créent que pour du C# d'un seul projet que l'inventaire désigne ; par défaut une règle devient un test, raison écrite.
- 2026-12-16 : **état statique caché** : un test d'architecture réfléchit sur les assemblages du cœur et refuse tout champ statique non en lecture seule, hors liste justifiée. La règle d'analyseur de la fiche est remplacée par ce test (le cœur ne se compile pas avec une règle de plus sans mesure préalable du nombre d'écarts).
- 2026-12-16 : **allocations** : les tests qui lisent `GC.GetAllocatedBytesForCurrentThread` vont dans la collection non parallèle `Allocations`. La GC concurrente est coupée dans les projets de tests, comme dans Headless. Aucun lanceur isolé tant que des passes répétées n'ont pas montré d'instabilité (plan 3).
- 2026-12-16 : **échec préexistant** : le test porté reçoit `Skip = "préexistant : …"` avec la raison, et l'inventaire le note. Le palier unitaire reste vert, rien n'est corrigé.
- 2026-12-16 : **amendement des règles** (AGENTS.md, `docs/regles-agents.md`, `docs/plans/README.md`) : texte écrit dans [contrat-regles.md](contrat-regles.md), appliqué au dernier prompt seulement si l'utilisateur a écrit `Validé : oui` en tête de ce fichier. Il peut le faire à tout moment.
- 2026-12-16 : **mesures reportées** : durée du palier unitaire (moins de 10 s hors build) relevée une fois au dernier prompt. Les 10 passes à ordre aléatoire se font à la fin du plan 3, avec l'accord de l'utilisateur ; ici, deux passes à graines différentes.
- 2026-12-16 : **verify.ps1, verify-quick.ps1, rg-only-\*** ne changent pas : ils servent encore la suite gelée. Seul `tools/test.ps1` reçoit les paliers `unit` et `architecture`.

## Suite

Le plan 3 reprend ce qui reste dans l'ancienne suite après ce plan : simulations (courses de référence, invariants, déterminisme), natif et bout en bout, banc, sonde des garde-fous MSBuild, puis supprime `RacingGame.Physics.Headless` et `rg-only-*`.
