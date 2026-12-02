# Prompt 05 — Audit et scénarios du parallélisme

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-grappes.md](contrat-grappes.md), [contrat-travailleurs.md](contrat-travailleurs.md), [contrat-scenarios-parallelisme.md](contrat-scenarios-parallelisme.md).

- Préalable : si « Acquis » du prompt 04 porte `Décision : cible atteinte`, ne rien modifier ; rendre `Fait — sans objet`.
- Audit, sans modifier de code : confirmer le tableau « État partagé » du contrat pour `VehicleSimulator.Step` et `AiDriver.GetCommand`.
  - Vérifier en particulier `RacingLine` / `DrivableCorridor` (`src/RacingGame.AI`), les barrières, le terrain et tout champ `static` mutable.
  - Un accès en écriture absent du tableau donne `Bloqué (audit : <liste>)`.
- Squelettes (API du contrat, comportement série) :
  - `IVehicleStepSource.ReadFootprint` : implémentation par défaut dans `VehicleSimulator`, qui rend `default` ;
  - `WheelFootprint` ;
  - `OpponentClusters.Build` : une grappe par adversaire ;
  - `AccessReachMeters` : rend 0 ;
  - `WheelVolumeJournal`, `JournalOnThisThread` et `ReplayJournal` : sans effet ;
  - `ConfigureOpponentWorkers` : mémorise seulement ;
  - `ParallelOpponentSteps` et `SerialOpponentSteps` : la série incrémente `SerialOpponentSteps` ;
  - `ReadsSharedTrackState` : défaut `true`, `false` pour `AiDriver` sans `WetGripField` et pour `ManeuverDriver`.
- Tests d'abord : les cinq scénarios de [contrat-scenarios-parallelisme.md](contrat-scenarios-parallelisme.md).
- Scénarios d'itération : `RG_ONLY=grappes|portée d'accès|adversaires parallèles|adversaires` ; fin de prompt : headless complet. Échecs attendus : 1, 2, 3 (`ParallelOpponentSteps`) ; tous les autres scénarios passent.
- Acquis proposés : résultat de l'audit en une ligne ; libellés exacts ; scénarios attendus en échec.
- Critère de sortie : audit conforme, squelettes compilés, seuls les échecs attendus.
