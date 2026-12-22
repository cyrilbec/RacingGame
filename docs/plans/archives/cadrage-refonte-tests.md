# Cadrage : refonte des tests

**Statut** : décidé (D : refonte par paliers, avec moins de tests et plus de références)
**Date** : 2026-12-15

## Symptôme

La suite headless est un seul exécutable, `src/RacingGame.Physics.Headless`. Il porte à la fois la suite, le banc, le calibrage et une trentaine d'outils. Il compte 770 contrôles bloquants, 40 bancs, 316 fichiers à plat et environ 53 000 lignes. Son README annonce encore 435 contrôles.

- **Trop long** : chaque contrôle lance son propre processus, y compris les tests unitaires purs. Il n'existe pas de palier rapide. Toute la mécanique de tests ciblés (`RG_ONLY`, `tools/rg-only-map.txt`, `rg-only-from-diff.ps1`, l'interdiction de lancer la suite complète) n'existe que pour compenser cette lenteur.
- **Instable** : des mesures d'allocation sous charge, des chronomètres, des processus enfants et des tubes nommés tournent dans des contrôles bloquants.
- **Mal rangé** : les libellés libres servent d'identifiants. Il y a des scénarios morts et des doublons.
- **Tout mélangé** : les tests de non-régression, les règles d'architecture, l'écart de calibrage, le banc, les outils de contenu et les tests de bout en bout sont dans le même programme.
- **Cause de fond** : chaque prompt de plan prouve son travail par un nouveau scénario, et aucun n'est jamais retiré.

## Réussi si

- **Palier unitaire** : moins de 10 s, build incrémental exclu, dans un seul processus et en parallèle, lancé après chaque modification sans ciblage.
- **Palier références** (courses de référence, invariants, déterminisme) : moins de 2 min.
- **Stabilité** : zéro échec intermittent sur 10 passes de chacun des deux paliers, en ordre aléatoire et sous charge.
- **Couverture** : rejoué sur un échantillon d'au moins 10 commits de correctifs physiques de l'historique, le nouveau palier références échoue avant le correctif et passe après, comme l'ancienne suite. Toute exception est listée et acceptée par l'utilisateur.
- **Architecture** : chaque règle de frontière ou de garde-fou casse à la compilation (analyseur ou cible MSBuild), ou bien elle a un test d'architecture unitaire et la raison est écrite.
- **Calibrage** : l'écart aux cibles produit un rapport non bloquant ; aucun `RunTuned` ne reste dans une suite.
- **Fin** : l'ancienne suite est supprimée. `src/RacingGame.Physics.Headless` n'existe plus, et ses outils vivent dans `tools/`.
- **Simplicité** : la section « Validation » d'`AGENTS.md` tient en quelques lignes (palier unitaire toujours, références avant une fusion, le reste à la demande).
- Essai en jeu : sans objet. Le client de référence, les scripts Godot et les tests Unreal passent comme avant.

## Priorité et hors périmètre

Priorité : couverture réelle conservée, puis stabilité, puis durée, puis rangement. Tout est dans le périmètre : headless, banc, outils, calibrage, scripts Godot, tests Unreal et Python, analyseur.

## Contraintes dures

- Aucun comportement du jeu ne change. Les références sont produites par le code actuel, avant toute suppression.
- Le déterminisme reste prouvé (au bit près, à commit, SDK et machine identiques), mais par des tests dédiés et non plus par l'isolement de chaque contrôle.
- Les tests Unreal restent dans le module (framework Automation).
- **Règles du projet à amender dans le plan**, chaque amendement étant validé par l'utilisateur au prompt qui le porte :
  - `AGENTS.md` et `docs/regles-agents.md` (« Validation », « Scénarios et seuils » : classes Run, RunTuned et empreinte, un processus par contrôle, suite complète interdite) ;
  - `docs/plans/README.md` (preuve d'un prompt) ;
  - `tools/verify.ps1`, `verify-quick.ps1`, `rg-only-*`, `headless-proof.ps1`, `compare-headless.ps1` ;
  - `src/ProjectGraph.props`, `GardeFous.targets`, `InternalsVisibleTo`, `src/determinisme-adaptateurs.txt`.

## Structure cible

| Emplacement | Rôle | Quand |
|---|---|---|
| `tests/RacingGame.<Assemblage>.Tests` (un projet par assemblage de production : Physics, Session, Host, Controls, ForceFeedback, Audio, AI, Frontend) | unitaires xUnit v3, en processus, en parallèle | après chaque modification |
| `tests/RacingGame.Analyzers.Tests` | règles RG de l'analyseur (Microsoft.CodeAnalysis.Testing) | après chaque modification |
| `tests/RacingGame.Reference.Tests` | courses de référence, invariants physiques analytiques, déterminisme (deux passes, deux cultures, deux ordres, au bit près) | avant une fusion |
| `tests/RacingGame.EndToEnd.Tests` | hôte natif, client de référence, lien, et pilotage des scripts Godot et des tests Unreal | avant une fusion, à la demande |
| `tests/RacingGame.Bench` | temps réel, coût du pas, cadences FFB | à la demande, machine au repos |
| `src/RacingGame.DevTools` (et la bibliothèque `src/RacingGame.Harness` partagée avec les tests) | modes outils actuels (gomme, drainage, repères, `--write-session`, `--ai-lap`, rejeu, FFB) et rapport de calibrage | à la main, par les scripts |
| `tools/test.ps1 -Palier unit\|reference\|e2e\|bench\|tout` | entrée unique, Python (`pytest`) compris | — |

Les mesures d'allocation sont des tests xUnit d'une collection non parallèle, avec échauffement préalable. Elles ne passent dans un petit lanceur isolé que si elles restent instables après mesure.

## État existant (repris par /write-plan)

- **Lanceur actuel** : `SuiteRunner` (un processus par contrôle, `RG_JOBS`, `RG_ORDER`, empreinte de sortie, `headless-durations.tsv` à côté du binaire), `CheckRegistry` et `Check` (`CheckKind` Blocking, Tuned, Bench), `CheckFilter`, `TunedCheck` (marqueur `fingerprints/chantier-calibrage.marker`), `HeadlessEnvironment` (culture, `Until`, `UniqueName`). La GC concurrente est coupée dans le csproj.
- **Registre** :
  - `Program.cs` construit `SuiteContext` (`LoadSpecs`, `LoadStage`, `Sebring` en `Lazy`, véhicules `2024_porsche_992_gt3_r` et `mercedes_amg_gt3`), puis appelle les 21 `Registres/*Checks.Register` et `CircuitChecks.Register` pour chaque circuit ;
  - registres délégués : `PhysiqueModeleScenarios.Register`, `ParcCouverture`, `ParcIndyCar`, `ComponentCharacterizationScenarios.Variants` ;
  - aides : `LapDriver`, `FlatTrack` (dans `Program.cs`), `PhysiqueAnalytique`, `ParcAnalytique` ;
  - données : `testdata/`, `targets/`, `fingerprints/` (`solver-m1.json`, `composants-m1.json`), `replays/`, `variants/`.
- **Classement approximatif** (701 sites d'appel, davantage à l'exécution) :

  | Catégorie | Contrôles | Registres qui pèsent le plus |
  |---|---|---|
  | Unitaire | 244 | `TireStateChecks`, `OptionsAndLinkChecks`, `TerrainWildlifeChecks`, `PowertrainChecks` |
  | Simulation | 315 | — |
  | Natif | 41 | `MateriauxNativeChecks`, `NativeHostScenarios` |
  | Architecture | 80 | `FrontiereClientChecks`, `FrontierePresentationChecks` |
  | Banc | 21 sites (40 contrôles) | — |

- **Analyseur existant** : `RacingGame.Analyzers` (`ContractLogicAnalyzer`, `DeterminismAnalyzer`, `NativeParityAnalyzer`, `PhysicsDirectionAnalyzer`, `SimpleRulesAnalyzer`, `SourceTextAnalyzer`), sans aucun test.
- **Sources d'instabilité** :
  - `GC.GetAllocatedBytesForCurrentThread` dans une vingtaine de classes, dont `AdversairesScenarios`, `DamageScenarios`, `HoteBudgetScenarios` et `KerbTeethScenarios` ;
  - chronomètre : `PilotLoopScenarios`, `FfbRateScenarios`, `PauseScenarios`, `SimulationFaultScenarios`, `FfbProcessingScenarios` ;
  - processus enfants : `GardeFousScenarios`, `ReferenceClientScenarios`, `HoteReferenceScenarios` ;
  - tubes nommés : `LinkScenarios`, `NativeHostScenarios` ;
  - dossier temporaire hors `UniqueName` : `AcousticFieldScenarios`.

  Correctifs de charge passés : `71be1538`, `aed61531`, `b40b4d26`, `fa053df6`, `f7d9f546`, `0d7157ec`.
- **Modes outils et appelants** :
  - session et rejeu : `--write-session` (`SessionWriter`), `--ai-lap`/`--record` (`ReplayScenarios.RecordAiLap`), `--replay-info` ;
  - circuits : `--build-rubber-map` (`RubberBaselineTool`), `--build-drainage-map` (`DrainageMapTool`), `--road-frames` (`RoadFramesTool`), `--bank-report` ;
  - calibrage : `--calibrate`, `--calibrate-real`, `--limit`, `--offtrack-calibration`, `--damage-report` ;
  - IA : `--ai-diagnose`, `--export-mltp`, `--lap` ;
  - FFB : `--ffb-replay`, `--ffb-trace`, `--ffb-benchmark` ;
  - divers : `--chassis`, `--check-vehicle`, `--update-fingerprints`, `--update-characterization`.

  Appelants : `tools/verify.ps1`, `tools/content/assetto_corsa/import-ac-track.ps1`, `validate-ac-track.ps1`, `register_stage.py`, `audit_stage.py`, `tools/content/build-trackside.ps1`, `bake-road-uv.ps1`, `calibrate_offtrack.py`, `tools/godot/hitch-lap.ps1`, `verify_vehicle.gd`, `tools/native/run-bench.ps1`, `tools/headless-proof.ps1`, `tools/rg-only-from-diff.ps1`, les skills `import-circuit` et `auto-plan`. La plupart codent le chemin `bin/Release/net10.0/RacingGame.Physics.Headless.dll` en dur.
- **Dépendances au nom du projet** : `RacingGame.sln`, `src/ProjectGraph.props`, `src/GardeFous.targets`, `InternalsVisibleTo` (Physics, Session, Frontend, Host, Host.Native), `src/determinisme-adaptateurs.txt`, `tools/rg-only-map.txt`, une vingtaine de docs.
- **Autres tests** :
  - 23 scripts `tools/godot/verify_*.gd`, dont 20 lancés par `verify.ps1` ;
  - 40 tests Automation Unreal dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/Tests`, lancés par `tools/unreal/test.ps1` ;
  - 37 fichiers Python `test_*.py`, dont un seul lancé ;
  - `check_plans.py` n'est pas lancé par `verify.ps1`.

## Nettoyage (candidats relevés, liste finale validée par l'utilisateur)

- **Scénarios morts** : `SteeringRackScenarios`, `SuspensionHubScenarios`, `TireCarcassScenarios` et `VehicleKinematicsScenarios` (avec `LegacySettings`) ne sont enregistrés nulle part, alors que `docs/ARCHITECTURE.md`, `docs/tire-model.md` et deux README les citent.
- **Types jamais cités** : `LapPeaks`, `AxlePair`, `SkidpadRun`, `ParcOptIn`, `DeepStateComparer`, et `CsClientReader`/`CppClientReader` (cités dans les docs seulement).
- **Doublons** : `FfbPhysicsChecks.Register` est appelé deux fois ; des contrôles sont répétés par voiture ou par cadence.
- **Études et calibrage** : `RG_TRACKSIDE_STUDY`, `RunTuned`, `--calibrate`, `CAL_BALANCE`, `CAL_TRAIL`, `--damage-report`, `--offtrack-calibration`, `--chassis`. Ils partent vers `tools/RacingGame.DevTools` ou sont supprimés.
- **Restes de migration** : contrôles d'Imola « à réécrire sur Sebring », équivalences avec « l'ancien calcul » ou « les anciennes clés ».
- **Simulations couvertes par les références** : retirées domaine par domaine, après la preuve de couverture.
- **Tests jamais lancés** (Python, `verify_trackside_geometry.gd`) : branchés sur `tools/test.ps1` ou supprimés.

## Options

| Option | Gain sur « réussi si » | Coût | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Ranger le projet actuel en sous-dossiers, palier rapide dans le lanceur maison, outils sortis | durée et rangement partiels ; la suite ne maigrit pas ; règles et mécanique de ciblage inchangées | 1 plan, environ 6 prompts | faible | non, mais insuffisante |
| B. Hybride : xUnit pour l'unitaire et l'architecture, lanceur maison conservé pour 315 simulations | palier rapide ; la suite garde sa taille et son coût ; la cause de fond demeure | 2 plans, environ 14 prompts | moyen | non |
| **D. Refonte par paliers** : unitaire en xUnit, architecture dans l'analyseur, simulations remplacées par des courses de référence et des invariants, déterminisme par tests dédiés, calibrage et outils sortis, ancienne suite gelée puis supprimée | tous les critères | 3 plans d'au plus 10 prompts | moyen à élevé : couverture discrète perdue, références mal réglées | **retenue** |

## Option retenue et pourquoi

D est la seule option qui traite la cause : la suite grossit parce que chaque comportement reçoit son scénario. Une vingtaine de courses de référence avec comparaison tolérancée couvre la masse des scénarios de comportement. Les invariants analytiques gardent la physique de fond. L'analyseur attrape l'architecture avant même les tests. Sortir le calibrage enlève les verdicts qui n'en sont pas.

Ce que D laisse de côté :
- l'isolement par processus de chaque contrôle, remplacé par l'interdiction de l'état statique mutable et un test de déterminisme en ordre mélangé ;
- la mécanique de tests ciblés, devenue inutile.

**Découpage en trois plans** :
1. **Nettoyage, outils, gel, entrée unique** (plan 125) : liste de retraits validée puis appliquée ; extraction de `src/RacingGame.Harness` et `src/RacingGame.DevTools` ; rapport de calibrage ; mise à jour des appelants ; scripts Godot dans `tests/godot/` ; `tools/test.ps1` ; gel de l'ancienne suite.
   Plan 1 terminé (plan 125) : archivé dans `docs/plans/archives/125-refonte-tests-nettoyage/`.
2. **Unitaire et architecture** : projets `tests/RacingGame.<Assemblage>.Tests` ; portage des 244 unitaires ; conversion des règles « frontière » et garde-fous en règles d'analyseur testées ; amendement d'`AGENTS.md` (« Validation ») ; suppression des registres migrés.
   Plan 2 terminé (plan 126), archivé dans `docs/plans/archives/126-refonte-tests-unitaires/`.
3. **Références et fin** : outil d'enregistrement et de comparaison des courses de référence ; invariants ; déterminisme ; preuve de couverture par rejeu des correctifs ; projets bout en bout et banc ; suppression de l'ancienne suite et de `rg-only-*`.
   Plan 3 terminé (plan 127), archivé dans `docs/plans/archives/127-refonte-tests-references/`.

## Mesures préalables

Le 2026-12-15, l'utilisateur a refusé les passes complètes de mesure. Le plan 1 travaille donc à partir de la lecture du code. Les durées par contrôle et la liste des contrôles instables restent inconnues ; le plan 1 ne choisit aucun retrait sur un critère de durée. Les instabilités se traitent par construction dans les plans 2 et 3. Les critères « 10 passes » et « moins de 2 min » se vérifient à la fin de ces plans, avec l'accord de l'utilisateur à ce moment-là. La liste des commits de correctifs physiques est établie au plan 3.

## Pré-mortem : causes et contre-mesures

- **Couverture perdue en supprimant des simulations** : aucune suppression sans preuve de couverture. Les commits de correctifs sont rejoués : la référence doit échouer avant le correctif et passer après. Une exception devient un invariant ou un test ciblé.
- **Références trop sensibles**, régénérées à chaque modification sans lecture de l'écart : tolérance par grandeur (position, vitesse, lacet, charge de roue) et rapport d'écart lisible (grandeur, instant, valeur, seuil). Régénération par une commande explicite, avec une justification exigée dans le message de commit.
- **Références trop laxistes** : contrôle de sensibilité. Une perturbation de 1 % d'un paramètre clé (rigidité de pneu, masse, appui) doit faire échouer au moins une référence.
- **Migration à moitié faite**, avec deux suites qui durent : gel contrôlé au build ; chaque prompt de migration supprime l'ancien domaine qu'il couvre ; le plan 3 n'est clos que si l'ancien projet a disparu.
- **Allocations instables en xUnit** : collection non parallèle et échauffement. En cas d'échec sur 10 passes, petit lanceur isolé réservé à ces tests.
- **État statique caché** qui rend l'ordre significatif : règle d'analyseur contre l'état statique mutable dans le cœur ; palier unitaire passé en ordre aléatoire avec une graine affichée.
- **Analyseur lent ou bruyant** : chaque règle a ses tests (cas qui passe, cas qui casse) ; le temps de build incrémental est mesuré avant et après.
- **Outils cassés par le déplacement** : chaque appelant est mis à jour au même prompt, et chaque mode outil est lancé une fois.
- **La suite regrossit** : règle dans `docs/plans/README.md`. Un prompt prouve d'abord par les tests existants ou par une référence ; un nouveau test n'est admis que pour un comportement non couvert ; chaque plan se clôt par un élagage.
- **Palier unitaire au-delà de 10 s à cause du build** : des projets de tests qui ne référencent que leur assemblage ; durée du build incrémental mesurée à part.

## Questions ouvertes

- xUnit v3 (recommandé : parallélisme par défaut, capture de la console, Test Explorer) ou MSTest : à trancher avant le plan 2.
- Règles de build pour `tests/` (`Directory.Build.*` qui importent ceux de `src/`, catégorie de tests dans `src/ProjectGraph.props`) : à trancher avant le plan 2.

Tranchées le 2026-12-15 :
- **Pas de mesure complète** (voir « Mesures préalables »).
- **Rapport de calibrage en tableau texte**, avec un `.tsv`.
- **Outils dans `src/RacingGame.DevTools`**, à côté de `RacingGame.HeaderGenerator` et `RacingGame.Analyzers` (catégorie outils), pour hériter des règles de build sans rien changer. Le code partagé entre les outils et les tests va dans une bibliothèque `src/RacingGame.Harness`.
- **Scripts Godot de vérification déplacés dans `tests/godot/`**.
