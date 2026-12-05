# Chantier « headless déterministe » — index

Orchestrateur : Haiku, thinking low

Objectif : à commit identique, la suite headless rend les mêmes verdicts et empreintes sur toute machine et sous toute charge, en une commande parallèle au moins deux fois plus rapide (objectif trois).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 56-headless-deterministe

## Règles communes

- Tout le travail dans `C:\Projets\RacingGame-headless` (branche `feature/headless-deterministe`), par chemins absolus ; aucun push, aucun merge.
- `contrat-objectifs.md` (garde-fous, décisions préautorisées) l'emporte sur `AGENTS.md` pour ce chantier.
- Aucune mesure de durée pendant qu'un autre processus lourd tourne ; un seul build à la fois : prompts séquentiels (`Program.cs` partagé), aucun n'est parallélisable.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; les prompts 06 (durées), 08 (`verify-quick -HeadlessOnly`) et 09 (preuve) lancent des passes complètes ; le prompt 11 lance tout.

- Consigne utilisateur : ne pas corriger l'écart de cadence FFB (le signaler) ; machine chargée par d'autres travaux : `RG_JOBS=8` au plus, durées et cadences non conclusives tant que la charge dure.

## Contrats figés

- [contrat-objectifs.md](contrat-objectifs.md) : définition, critères de sortie, preuve, garde-fous, décisions préautorisées.
- [contrat-constats.md](contrat-constats.md) : relevés de départ (historique du prompt 01).
- [contrat-lanceur.md](contrat-lanceur.md) : registre, commandes, variables `RG_*`, sorties, empreintes, lignes `~`.
- [contrat-temps-virtuel.md](contrat-temps-virtuel.md) : points d'injection, `VirtualClock`, `SteppingClock`, recettes, pièges.
- [contrat-audit.md](contrat-audit.md) : action par fichier pour les prompts 02 à 06, contrôles les plus longs.
- [contrat-garde.md](contrat-garde.md) : contrôle « architecture : déterminisme ».
- [contrat-outils.md](contrat-outils.md) : `verify.ps1`, `verify-quick.ps1`, `rg-only-from-diff.ps1`, `compare-headless.ps1`, `headless-proof.ps1`.
- [contrat-regles.md](contrat-regles.md) : textes des règles et des documents.

## Acquis

- Prompt 01 : lanceur `SuiteRunner` (un processus par contrôle, `RG_JOBS`/`RG_ORDER`/`RG_RESULTS`/`RG_CULTURE`, empreintes, `--bench`, `--run-check`), registre `CheckRegistry` (`Run`/`RunTuned`/`Bench`), `HeadlessEnvironment` (`Apply`, `Guard`, `Until`) ; suite complète 204,4 s (référence séquentielle 950,4 s ; répartition de `verify.ps1` 187,7 s sans le chrono d'Imola), 421 bloquants + 11 au banc, 7 échecs préexistants inchangés.
- Prompt 01 : horloges `VirtualClock`, `SteppingClock` ; injection `RealtimeLoopOptions.Clock`, `RealtimePhysicsLoop.IsParked`, `PhysicsSession.Clock`, `ConfiguredDriver.Clock`, `OptimalLapOptions.Clock`, `IDeadlineWaiter` ; `RealtimeLoopScenarios` et `OptimalLapScenarios` en temps virtuel, empreintes identiques en ordre mélangé et en `fr-FR`.
- Prompt 01 : `RG_SHARD` n'existe plus : `tools/verify.ps1` (donc `verify-quick.ps1`) est inutilisable jusqu'au prompt 08, placé en tête pour cette raison ; passes de référence au repos n° 2 et sous charge non faites (remplacées par la preuve).
- Prompt 08 : `verify.ps1` lance `headless suite` puis `headless banc` (`-Bench` ou diff concerné, sinon AVERT) ; `compare-headless.ps1` et `headless-proof.ps1` (`-Quick`, `-Passes`, `-OutputDirectory`) ; `CheckFilter.NoMatchMessage` sans `shardCount` ; `verify-quick -HeadlessOnly` : suite 153 s, banc 69 s, total 233 s ; `check_docs.py` : 6 erreurs préexistantes.
- Prompt 08 : preuve rapide (`artifacts/headless-proof/20261205-061100/`) : repos 151 et 148 s, charge 303 s, mélange 179 s ; mêmes 27 libellés en écart d'empreinte (solveur, calibrage réel, adversaires, émissions coût, pare-brise, cinématique, natif, hôte et frontière, enregistrement, aéro active, température pneu, vibrations habitacle) ; `pare-brise simulé : budget` échoue sous charge (prompts 05 et 09).
- Prompt 02 : boucle, FFB et pilote en temps virtuel ; les trois « temps réel : zéro allocation » sont bloquants, stables à 0 ; `RealtimeAllocationScenarios.WaitWorkerTicks` attend N traitements du travailleur FFB ; boucle qui peut tomber : `clock.RunUntil(date, waiters: 0)` puis `Until(PublishedBatches ou HasFailed)`.
- Prompt 02 : pour le prompt 05, passer en `~` les lignes µs/pas de `SteeringRackScenarios.cs` (vers l. 190, absente de l'audit) et `SuspensionIntegrationScenarios.cs` (vers l. 436) : seuls écarts d'empreinte du filtre.
- Prompt 03 : `SteppedHost` (`VirtualClock.cs` : `LoopOptions`, `Start(host)` à libérer avant l'hôte, `Image`, `Advance`) ; `PauseScenarios.Rig` pas à pas (`Frames`, `Frame(ref view, dt)`) ; télémétrie 20 Hz et nom des tours enregistrés lus sur l'horloge de la boucle ; 65 contrôles à empreintes stables, durée cumulée 227 s vers 152 s.
- Prompt 03 : pour le prompt 04, passer `ControlsHostScenarios` (`TelemetrieFfb`, `Presentation`, encore `host.Tick` + `Sleep`) à `rig.Frame` ; `host : gamehost` en échec préexistant (`LinkEndpoint.cs`), à signaler aux prompts 09 et 11.
- Prompt 04 : `NativeHost.Injection` (options d'hôte et horloge, exports compris) et `NativePace` ; `SteppedHost.Attach` ; `ControlsServiceOptions.Clock`, `HostUserData.Open(..., clock)`, `ForceFeedbackRuntime(testClock:)` ; l'attente liée n'avance pas le décompte de reprise ; 35 contrôles à empreintes stables, 11,5 à 12,7 s au repos.
- Prompt 04 : `architecture : dépendances` échoue avant et après (taille : `VehicleSimulator.Tires.cs` 522 lignes, `VehiclePackageDefinition.cs` 501) ; `ControlsService.cs` est à 497 lignes sur 500 ; les délais décisifs de 2 s sont devenus le délai de garde de 60 s, mêmes conditions.
- Prompt 05 : bancs dans `Bench/` (`CostBench`, `RealtimeBench`, `FfbRateBench`, `PilotAxisDelayBench`) ; 425 bloquants, 10 au banc (57 s) ; nouveaux libellés `pare-brise simulé : budget : durée`, `eau sur la piste : zéro allocation de Step et du passage des roues`, `plats de pneu : zéro allocation par pas à 4 000 Hz (Porsche 992)` ; `émissions : coût à 4 000 Hz` passé au banc ; sorties machine sur lignes `~`.
- Prompt 05 : échecs préexistants `host : gamehost` et `json : configuration…` (stage:daytona, reproduit sous `git stash`) ; `Fréquence FFB temps réel` (banc) intermittent avant comme après (332 envois/s pour 360 ± 3 %, 982 pour 1 000 ± 1 %), à traiter à la source ou signaler aux prompts 09 et 11.
- Prompt 06 : contrôles longs scindés, 425 → 431 bloquants (tableau « Correspondance » de `contexte.md`) ; sous charge extérieure : 162 s à 16 processus avant, 223 s à `RG_JOBS=8` après (cumul 1 783 s) ; 7 échecs préexistants (architecture, habitacle sombre ×2, gamehost, json, options ×2).
- Prompt 06 : chemin critique : IA mouillée (101 s à 8 processus) puis chrono optimal d'Imola (67 s) ; `RG_JOBS` à mesurer au repos (prompt 09 ou 11), passes limitées à `RG_JOBS=8` tant que la machine est chargée ; `DOTNET_TieredCompilation=0` écarté (chiffres dans `SuiteRunner`).
- Prompt 07 : garde `ArchitectureScenarios.VerifyDeterminism` (IL, liste `DeterminismAdapters`, types `…Bench` et `…Benchmark` exempts) ; un contrôle bloquant affiche une durée sur ligne `~` via `InfoTimingBench` et attend via `HeadlessEnvironment.Until` ou `Wait` ; 26 violations corrigées, aucune en production.
- Prompt 07 : pour le prompt 10, documenter ces aides et la règle `Guid.NewGuid` + `System.IO.Path` ; `architecture : dépendances` (taille de deux fichiers) reste en échec préexistant.
- Prompt 12 : un seuil du banc lève `BenchThresholdException` = `AVERT`, code 0 (récapitulatif `AVERT  <libellé> : <message>` puis nombre) ; toute autre exception reste `FAIL` ; nouveau contrôle bloquant « temps réel : zéro allocation de la boucle sur la minuterie réelle » (432 bloquants attendus, total non relancé).
- Prompt 12 : banc sous charge : code 0, 7 PASS, 3 AVERT (FFB 340 et 348 envois/s pour 360 ± 3 % ; retard des axes rapides max 6,74 ms pour 5 ms), à confirmer au repos, non corrigés.
- Prompt 09 : preuve réduite sur 862a755 (demande utilisateur) : 435 contrôles, 428 PASS, 7 échecs préexistants, 0 écart sur `repos1` à `repos5`, charge, 2 cœurs et mélange `tr-TR` ; `DOTNET_gcConcurrent=1` pour `--bench` seulement ; `headless-proof.ps1 -Jobs -Burners -BelowNormal`.
- Prompt 09 : non relancés après correction : `jobs1`, `inverse`, `isa`, `fr-FR` complet, mélange en culture invariante ; sous `isa` seulement : 54 écarts `Lerp` (FMA, dont 3 empreintes solveur en FAIL) et 1 somme `Vector<float>` ; correction en production (`MathF.FusedMultiplyAdd`) proposée, non appliquée (décision utilisateur).
- Prompt 10 : AGENTS.md, regles-agents, README headless, tools/README, rg-only-map et skill launch-plan décrivent le lanceur sans lots ; indépendance aux jeux d'instructions non affirmée (isa ouvert).
- Prompt 11 : finalisation allégée (preuve non rejouée) ; main fusionné dans la branche, relecture corrigée (29de23a) ; suite 437 contrôles en 241 s, 7 échecs, banc 10 en 55 s sans AVERT.
- Prompt 11 : échecs tous reproduits sur main : 7 headless, `godot paquet` (fuel-menu, free-camera, center-mirror) et `godot replay` ; non corrigés ; `verify-quick` complet non rejoué après les corrections de relecture.

## Prompts

- [Prompt 01 — Référence, audit, conception, lanceur et premiers contrôles en temps virtuel](prompt-01.md) — Fait
- [Prompt 08 — Scripts : validation, comparaison, preuve](prompt-08.md) — Fait — dépend de 01
- [Prompt 02 — Temps virtuel : boucle, FFB, pilote](prompt-02.md) — Fait — dépend de 08
- [Prompt 03 — Temps virtuel : hôte et frontière](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Temps virtuel : hôte natif, liaison, contrôles](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Bancs et sorties propres à la machine](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Efficacité : chemin critique et réglages du lanceur](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Garde « architecture : déterminisme »](prompt-07.md) — Fait — dépend de 05
- [Prompt 12 — Banc : verdict en avertissement](prompt-12.md) — Fait — dépend de 06
- [Prompt 09 — Preuve de déterminisme et corrections](prompt-09.md) — Fait — dépend de 07, 12
- [Prompt 10 — Règles et documentation](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Finalisation : suite, preuve, validation complète](prompt-11.md) — Fait — dépend de 10
