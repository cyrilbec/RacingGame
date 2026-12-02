# Chantier « perf-pas-session » — index

Orchestrateur : Haiku, thinking low

Objectif : 31 adversaires à 2 000 Hz sous 50 % du budget du thread de simulation (`CHARGE 2000 Hz`), avec un résultat identique au bit près à l'ordre série et 0 octet par pas.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 35-perf-pas-session

## Règles communes

- Déterminisme absolu : `fingerprints/solver.json` et `SolverRevision` inchangés. Une différence au bit se corrige, jamais par régénération.
- Durées informatives, sans seuil ; médiane de trois lancements isolés `RG_ONLY` (`contrat-mesure.md`).
- Prompts 05 à 07 conditionnels : sans objet si « Acquis » du prompt 04 porte `Décision : cible atteinte`.
- Validation : règle de `AGENTS.md`, sans exception.

## Contrats figés

- [contrat-mesure.md](contrat-mesure.md) : scénarios `charge à 31` et `charge sur circuit`, sortie et relevé.
- [contrat-pas-leger.md](contrat-pas-leger.md) : `IVehicleStepSource`, `VehicleStepResult`, usage par la session.
- [contrat-grappes.md](contrat-grappes.md) : état partagé, portée d'accès, règle de grappe, journal `_wheel`, cas numériques.
- [contrat-scenarios-parallelisme.md](contrat-scenarios-parallelisme.md) : les cinq scénarios écrits au prompt 05.
- [contrat-travailleurs.md](contrat-travailleurs.md) : API, ordonnancement, défaillances, amendement de `ARCHITECTURE.md`.

## Acquis

- Prompt 01 : référence CHARGE 1000 Hz 42,6 % et CHARGE 2000 Hz 72,7 % du budget (médianes de 3 lancements isolés : 426,0 et 727,0 µs par lot, 0 octet alloué).
- Prompt 08 : revue par lecture ; VehicleSimulator.cs ramené sous 500 lignes ; empreinte périmée corrigée ; signalés : seuil ParallelOpponentSteps possiblement affecté, Session.Dispose non appelé si arrêt sale.
- Prompt 07 : travailleurs dédiés, revendication par CAS, défaut clamp(ProcessorCount/2-2, 0, 6) ; scénario `charge à 31` passe en parallèle (écart au contrat de mesure) ; chiffres et nombre de travailleurs non mesurés, validation non lancée.
- Prompt 06 : `AccessReachMeters`, `OpponentClusters.Build`, `ReadFootprint` et journal `_wheel` écrits ; grappes en ordre de travailleurs ; valeurs non mesurées ; validation non lancée (demande de l'utilisateur).
- Prompt 05 : audit conforme ; squelettes et cinq scénarios du parallélisme livrés (échecs attendus, non vérifiés, à cause des squelettes ; validation non lancée à la demande de l'utilisateur).
- Prompt 03 : `PhysicsSession` passe par `IVehicleStepSource` (repli `Step`) ; code livré sans scénario lancé (demande de l'utilisateur).
- Prompt 04 : après pas léger, CHARGE 1000 Hz 40,4 % (réf. 42,6 %), CHARGE 2000 Hz 62,1 % (réf. 72,7 %). Décision : parallélisme nécessaire.
- Prompt 02 : `IVehicleStepSource` et `VehicleStepResult` livrés ; scénario « pas léger » identique au bit à `Step`. Validation complète non relancée à la demande de l'utilisateur (échec cadence FFB non résolu).

## Prompts

- [Prompt 01 — Mesure de référence à 31 adversaires](prompt-01.md) — Fait
- [Prompt 02 — Pas léger du solveur](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Session au pas léger](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Mesure après le pas léger](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Audit et scénarios du parallélisme](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Empreinte, portée, grappes et journal](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Travailleurs des adversaires](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Revue](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Finalisation](prompt-09.md) — À faire — dépend de 08
