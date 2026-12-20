# Prompt 06 — Rollback étalé sur un thread de travail

Modèle : Sonnet, thinking high (thread sans verrou, égalité au bit près)

Contrats à lire : [contrat-rollback.md](contrat-rollback.md) (sections 3 et 4, scénarios « Égalité » D = 200 et « Allocations » du § 9).

- **Objectif** : le travail étalé (thread « Rollback shadow », `RecordedStep`, `CompletedStep`, bascule quand la copie a rattrapé le présent), l'ajout et la relance des corrections, le repli au présent ; l'égalité au bit près pour D = 200.
- **Fichiers de départ** :
  - les classes du prompt 05 (`PlayerHistory`, copie fantôme, `PhysicsSession.Rollback.cs`) ;
  - `src/RacingGame.Session/Race/CarWorld.Workers.cs` (réveil et attente des workers, à reprendre tel quel) ;
  - `src/RacingGame.Session/PhysicsSession.Opponents.cs` (`Dispose`) pour l'arrêt du thread.
- **Tests** : `RollbackTests` : égalité D = 200 à 1 000 et 2 000 Hz, relance (deux corrections, la seconde plus ancienne que le départ du travail), 0 octet par pas pendant 20 rollbacks étalés sur le thread de simulation, arrêt propre du thread au `Dispose`.
- **Règles** :
  - le thread de simulation ne fait que publier le travail et lire `CompletedStep` (`Volatile`) ; jamais d'attente ;
  - pas de `lock`, `Monitor`, `Mutex` ni `SemaphoreSlim` dans le pas ;
  - ne pas modifier les scénarios ni leurs critères ; un écart = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Rollback` (lancé trois fois : graines aléatoires différentes) ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent trois fois de suite ; le compte rendu donne `k` mesuré pour D = 200 à 1 000 et 2 000 Hz.