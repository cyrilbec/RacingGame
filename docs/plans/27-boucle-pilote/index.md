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

- Prompt 01 : `PilotLoopScenarios.AxisDelayThroughImage` (`RunIsolated`) ; `$expectedIsolated` = 5.
- Prompt 02 : `FastAxes`, `FastAxisChannel`, `FastAxisMap.Compile` ; scénario « axes rapides : équivalence » (hors `$expectedIsolated`).
- Prompt 03 : `ConfiguredDriver.AttachFastAxes`, `FastAxisMaxAgeSeconds` (0,02) ; `PilotLoopScenarios.AxisDelayThroughFastChannel` (`$expectedIsolated` = 6).
- Prompt 04 : `DirectInputWheelService.SetFastAxes(FastAxisMap?, FastAxisChannel?)` ; `ControlsService` recompile dans `Invalidate`.
- Prompt 05 : `SolverRevision.Current` = 1 ; `solver.json` schéma 2 ; révision différente refusée au rejeu.
- Prompt 06 : `SimulationFaultException`, `HasFailed` ; `HostEventKind.SimulationFault` ; `FrameView.Health` (`CurrentVersion` 3).
- Prompt 07 : `MinimalHud.ShowFault` (bandeau de défaut, texte affiché une fois) ; catch du menu élargis.
- Prompt 08 : `ReplayRecorder` par blocs + réserve (`Replenish`, `TryTakeCompleted`, `Return`) ; `GameHost` écrit `replays/*.rgrp`.
- Prompt 09 : `RealtimeLoopMetrics.AllocatedBytes`, `P99LatenessMs` ; 3 scénarios `temps réel :` (`$expectedIsolated` = 9) ; simulation 19 Ko/lot (prompt 10).
- Prompt 10 : `DeviceSampleBank` (3 jeux) ; instantanés gomme/eau en anneau de 3 ; GC `SustainedLowLatency` ; 0 octet par fenêtre.

## Prompts

- [Prompt 01 — Mesure du retard des axes](prompt-01.md) — Fait
- [Prompt 02 — Canaux d'axe compilés](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Lecture des axes rapides par le pilote](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Publication par le worker DirectInput](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Révision du solveur](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Garde de finitude et défaut publié](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Défaut visible et échecs du menu](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Enregistrement des tours du joueur](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Mesure des allocations et du pire cas](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Zéro allocation sur les threads réels](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Revue du diff](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 11 — essai en jeu
