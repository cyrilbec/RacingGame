# Contrat — projets bout en bout et banc, paliers, suppression de l'ancienne suite

Lu par les prompts 07, 08 et 11.

## Projets (SDK `Microsoft.NET.Sdk`, conventions de `tests/RacingGame.Physics.Tests` : `xunit.v3`, `OutputType` Exe, `Socle.cs`, `xunit.runner.json`, entrée dans `tests/ProjectGraph.props` avec `Category="tests"` et `Aot="false"`, `RacingGame.sln`)

| Projet | Références | Rôle |
|---|---|---|
| `tests/RacingGame.Reference.Tests` | `Harness`, `Session`, `Physics`, `Tests.Support` | courses, invariants, déterminisme, ports de simulation ; solution `tests/reference.slnf` (créée au prompt 02) |
| `tests/RacingGame.EndToEnd.Tests` | `Harness`, `Host`, `Host.Native`, `Host.Contract`, `Session`, `Physics`, `Tests.Support` (autres si un site l'exige) | natif, client de référence, lien, hôte rejoué, sonde des garde-fous, pilotes Godot et Unreal ; `tests/e2e.slnf` |
| `tests/RacingGame.Bench` | `Harness`, `Session`, `Physics`, `ForceFeedback`, `Controls`, `Host`, `Tests.Support` (autres si un site l'exige) | temps réel, coût du pas, cadences ; `tests/bench.slnf` |

Chaque projet a un `Socle.cs` à un test `Le_projet_teste_son_assemblage`, comme au plan 126.

## Bout en bout

- Sites `porte:EndToEnd` et `sonde` portés selon [contrat-portage.md](contrat-portage.md). La sonde copie `src/` et relance `dotnet build` : elle garde sa méthode (`GardeFousScenarios.Verify` et ses fichiers, déplacés dans le projet), exécutée dans une collection non parallèle `Processus`.
- `PilotesClientsTests` : `Godot_scripts` lance `pwsh -File tools/test.ps1 -Palier godot`, `Unreal_automation` lance `-Palier unreal` ; chacun appelle `Assert.Skip("pilote ignoré : RG_E2E_CLIENTS non posée")` sauf si `RG_E2E_CLIENTS=1`, et `Assert.Skip` si `RACINGGAME_GODOT` (ou le moteur Unreal) est absent. `tools/test.ps1 -Palier tout` ne pose pas `RG_E2E_CLIENTS` : les moteurs ne tournent qu'une fois, par leurs paliers.
- `tools/test.ps1` : palier `e2e` = `dotnet test tests/e2e.slnf -c Release` (`-Only` = `--filter "FullyQualifiedName~…"`), ajouté à `tout`.

## Banc

- Sites `porte:Bench` portés (`Bench/*.cs` et sites de genre `banc`) : un `[Fact]` par contrôle de banc. `xunit.runner.json` : `parallelizeTestCollections` faux et `parallelizeAssembly` faux. Les lignes `~` (valeur propre à la machine) et `AVERT` restent écrites telles quelles sur la sortie du test (`ITestOutputHelper` ou console) ; seuls les seuils bloquants de l'ancien banc font échouer.
- `tools/test.ps1` : palier `bench` = `dotnet test tests/bench.slnf -c Release`, remplace l'ancien palier ; `bench-si-diff` garde son test de diff (`Test-BenchDiff`) avec le motif `^tests/RacingGame\.Bench/` à la place de `src/RacingGame.Physics.Headless/Bench/`.

## Suppression de l'ancienne suite (prompt 11)

Ne s'exécute que si `RG_LIST=1` (suite et banc) ne liste plus que les libellés retirés ou portés (aucun libellé `a-porter` ou `reste` dans `inventaire-restes.tsv`). Puis :

1. Supprimer `src/RacingGame.Physics.Headless/` ; données encore citées (`testdata/`, `targets/`, `replays/`, `variants/`, `fingerprints/`) déplacées dans `src/RacingGame.Harness/` ou `Data/` du projet qui les lit.
2. `RacingGame.sln`, `src/ProjectGraph.props`, `src/GardeFous.targets` (exemptions et sonde), `src/determinisme-adaptateurs.txt`, `InternalsVisibleTo Include="RacingGame.Physics.Headless"` de Physics, Session, Frontend, Host, Host.Native, Harness, `SimpleRulesAnalyzer` (RG2001) et son test `SimpleRulesAnalyzerTests`, `tests/RacingGame.Host.Tests/Frontiere/FonctionnalitesRegistreScenarios.cs`, `src/RacingGame.Harness/CalibrationTargets.cs`, `PowertrainPhysicsScenarios.cs`, `FrontiereClientContenuTest.cs`, `SolverFingerprintScenarios.cs`, `src/RacingGame.DevTools/CalibrationReportTool.cs` : retirer ou remplacer toute citation du nom du projet.
3. Supprimer `tools/rg-only-from-diff.ps1`, `tools/rg-only-map.txt`, `tools/headless-proof.ps1`, `tools/compare-headless.ps1` ; retirer de `tools/test.ps1` le palier `headless` et `RG_ONLY` ; adapter `verify.ps1` et `verify-quick.ps1` (enveloppes : `docs`, `python`, `unit`, `architecture`, `reference`, `e2e`, banc si le diff le touche, puis Godot ou Unreal).
4. Créer `tools/test-passes.ps1 -Palier <liste> -Passes <n> [-Charge]` : n passes de `test.ps1` à graines `RG_TEST_SEED` tirées au hasard (affichées), une passe sous charge (un processus de calcul par processeur logique, priorité inférieure à la normale) si `-Charge`, tableau final des tests en échec par passe et de la durée de chaque passe ; code 1 au premier échec.
5. Appelants de la dll Headless à mettre à jour (par `grep -rn "Physics.Headless" tools .claude content docs README.md`) : `tools/content/assetto_corsa/{import-ac-track.ps1,validate-ac-track.ps1,register_stage.py,audit_stage.py}`, `tools/content/physics-model-variant.ps1`, `tools/native/run-bench.ps1`, les skills `launch-plan`, `write-plan`, `auto-plan`, `import-circuit` (citations de `RG_ONLY` et de `rg-only-*`), et les README listés par le `grep`. Chaque appelant utilise la dll de DevTools ou `./tools/test.ps1 -Palier <palier> -Only <fragment>` (nom complet du test : colonne `test` de l'inventaire) ; chacun est lancé une fois si son entrée existe, sinon vérifié par lecture et signalé.
6. Contrôles : build Release de `RacingGame.sln` ; `grep -rn "Physics.Headless\|RG_ONLY\|rg-only" . --include=*.cs --include=*.ps1 --include=*.py --include=*.targets --include=*.props --include=*.md` hors `docs/plans/archives`, `docs/plans/etudes` et `docs/plans/127-*` : aucune occurrence ; `./tools/test.ps1 -Palier unit,architecture -Only Socle`.
