# Chantier « boucle pilote » — index

Orchestrateur : Haiku, thinking low

Objectif : le volant et les pédales atteignent le solveur sans passer par l'image Godot ; version réelle du solveur dans les rejeux ; défaut de simulation visible ; tours du joueur enregistrés ; zéro allocation mesurée sur les threads réels.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 27-boucle-pilote

## Règles communes

- **Empreintes du solveur inchangées dans tout le plan** : aucun prompt ne régénère `fingerprints/solver.json`, hormis l'ajout de `solverRevision` au prompt 05.
- **Hors périmètre** : `HostControls`, `Host.Platform` (plan 23) ; options de partie (plan 25) ; liste des rejeux dans le menu ; réseau.
- **Threads** : aucun verrou nouveau ; un écrivain par tampon ; 0 allocation par cycle sur les threads de simulation, du worker DirectInput et du retour de force.
- **Contrôles isolés** : tout scénario `RunIsolated` ajouté est compté dans `$expectedIsolated` de `tools/verify.ps1`.
- **Validation** : règle d'`AGENTS.md` sans exception.

## Contrats figés

- [contrat-axes.md](contrat-axes.md) : mesure, `FastAxes`, `FastAxisMap`, lecture par `ConfiguredDriver`, publication par le worker.
- [contrat-revision.md](contrat-revision.md) : `SolverRevision`, `solver.json`, refus de rejeu.
- [contrat-defaut.md](contrat-defaut.md) : `SimulationFaultException`, `HealthView`, événement, bandeau, `catch` du menu.
- [contrat-enregistrement.md](contrat-enregistrement.md) : enregistreur par blocs, réserve, écriture par l'hôte.
- [contrat-allocations.md](contrat-allocations.md) : métriques d'allocation et p99, `DeviceSampleBank`, mode GC.

## Acquis

- Prompt 01 : scénario `boucle pilote : retard des axes par l'image` (`PilotLoopScenarios.AxisDelayThroughImage`, `RunIsolated`) ; référence image p50 8,61 / p99 16,61 / max 16,62 ms.
- Prompt 01 : `RacingGame.Session` ouvre ses types internes à `RacingGame.Physics.Headless` ; `$expectedIsolated` = 5.
- Prompt 02 : types `FastAxes`, `FastAxisMask`, `FastAxisChannel` (Session.Driving) et `FastAxisBinding`, `FastAxisMap.Compile` (Controls).
- Prompt 02 : scénario « axes rapides : équivalence avec la résolution de l'image, canal sans allocation » (Run, hors `$expectedIsolated`).
- Prompt 03 : `ConfiguredDriver.AttachFastAxes(FastAxisChannel?)`, `ConfiguredDriver.FastAxisMaxAgeSeconds` (0,02) ; repli sur le capturé si canal numérique, génération différente ou âge > 20 ms.
- Prompt 03 : scénarios `boucle pilote : retard des axes rapides` (`PilotLoopScenarios.AxisDelayThroughFastChannel`, `$expectedIsolated` = 6 ; p99 0,26 ms) et `axes rapides : priorités` (`PilotLoopScenarios.FastAxisPriorities`).
- Prompt 04 : `DirectInputWheelService.SetFastAxes(FastAxisMap?, FastAxisChannel?)` ; le worker publie `FastAxes` à chaque `Poll` lisible, 0 verrou.
- Prompt 04 : `ControlsService` possède un `FastAxisChannel`, le passe à `ConfiguredDriver.AttachFastAxes` (Attach/Detach) et recompile `FastAxisMap.Compile` dans `Invalidate`.

## Prompts

- [Prompt 01 — Mesure du retard des axes](prompt-01.md) — Fait
- [Prompt 02 — Canaux d'axe compilés](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Lecture des axes rapides par le pilote](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Publication par le worker DirectInput](prompt-04.md) — À faire — dépend de 03 — essai en jeu
- [Prompt 05 — Révision du solveur](prompt-05.md) — À faire — dépend de 04
- [Prompt 06 — Garde de finitude et défaut publié](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Défaut visible et échecs du menu](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Enregistrement des tours du joueur](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Mesure des allocations et du pire cas](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Zéro allocation sur les threads réels](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Revue du diff](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 11 — essai en jeu
