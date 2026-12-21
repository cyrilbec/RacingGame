# Prompt 07 — Lissage de la pose et du couple, replay format 8, banc

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rollback.md](contrat-rollback.md) (sections 6, 7 et 9 : scénario « Replay » et banc).

- **Objectif** : décalage de pose visuel et rampe du couple à la bascule ; section Corrections du replay hybride (format 8, lecture des formats 3 à 8) ; banc `RollbackBench`.
- **Fichiers de départ** :
  - `src/RacingGame.Session/PhysicsSession.cs` (`_steering`, `SteeringTorqueSample`, publication de `PublishedStep`), `SteeringTorqueAccumulator` ;
  - `src/RacingGame.Session/Replay/ReplayFile.cs` (`CurrentFormatVersion`), `HybridReplayCodec.cs`, `HybridReplayRecorder.cs`, `PhysicsSession.HybridRecording.cs`, `PhysicsSession.HybridReplay.cs` ;
  - `src/RacingGame.Harness/PhysiqueModeleScenarios.Chargement.cs` (`ToVersion3`, versions refusées), `ReplayScenarios.cs` (versions invalides) ;
  - `tests/RacingGame.Bench/Mesures/RealtimeBench.cs`, `RollbackCoutBench.cs`, `tests/RacingGame.Bench/Ports/RealtimeAdversaireTests.cs`.
- **Tests** : `RollbackTests` (replay avec rollbacks identique au bit près ; décalage de pose : un saut de 0,5 m vaut `0,5·e^{−1}` m 100 ms plus tard ; rampe : `|ΔT_pub − ΔT_phys| ≤ 1,2 N·m` sur toute fenêtre de 10 ms) ; banc `RollbackBench`.
- **Règles** :
  - le décalage ne touche ni la physique, ni la télémétrie, ni le replay ;
  - formats 3 à 7 relus sans changement (`ReplayScenarios`) ;
  - régénération autorisée seulement si un fichier de référence embarque le format du replay : `./tools/references.ps1 -Record <id> -Justification "replay hybride format 8"` ; sinon aucune ;
  - banc : session `Console`, machine au repos ; tout `AVERT` signalé, confirmé au repos ;
  - ne pas modifier les scénarios ni leurs critères ; un écart = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Rollback` et `-Only Replay` ;
  - `-Palier unit -Only Replay` ;
  - `-Palier bench -Only RollbackBench` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne la cadence du banc à 1 000 et 2 000 Hz, `k` moyen et maximal, et tout `AVERT`.