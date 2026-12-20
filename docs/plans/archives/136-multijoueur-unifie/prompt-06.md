# Prompt 06 — Effets de piste des autres voitures

Modèle : Sonnet, thinking high (égalité au bit du dépôt différé, état de piste partagé)

Contrats à lire : [contrat-piste.md](contrat-piste.md), [contrat-protocole.md](contrat-protocole.md), [contrat-monde.md](contrat-monde.md).

- **Objectif** : les dépôts de gomme et les déplacements d'eau des IA ne touchent plus directement l'état de piste. Ils sont journalisés, livrés par `TrackEffectsMessage` tous les `FlushSteps` pas, puis appliqués par la session au pas de livraison, avec l'observateur des cellules touchées. Le replay du prompt 07 s'en servira.
- **Fichiers de départ** :
  - `src/RacingGame.Physics/Track/TrackRubberState.cs` (`DepositFromWheel`, `DepositObserved`, `SaveState`) ;
  - `src/RacingGame.Physics/Track/TrackWaterState.cs` (`JournalOnThisThread`, `ReplayJournal`, `SaveState`) ;
  - `src/RacingGame.Physics/Track/WheelVolumeJournal.cs` ;
  - `src/RacingGame.Session/Race/CarWorld*.cs` (les journaux d'eau repris d'`OpponentWorkers`) ;
  - `src/RacingGame.Race.Server/RaceServer.cs` et `AiWorld.cs` ;
  - `src/RacingGame.Session/PhysicsSession.cs` (le `Drain` dans `AdvanceCore`).
- **Règles** :
  - `DeferTrackEffects` = faux (session solo, tests existants) : identique au bit près à aujourd'hui.
  - Le dépôt différé puis rejoué est identique au bit près au dépôt direct, à ordre égal (test unitaire dans `tests/RacingGame.Physics.Tests`).
  - Aucune allocation dans le pas. `Overflow` = 0 et pool jamais vide.
  - Les tests de `Multijoueur` restent inchangés : la parité à ±0,5 % tient avec le différé.
  - Mettre à jour `docs/ARCHITECTURE.md` (ligne « Adversaires (travailleurs) » : journaux différés dans le monde des IA) et `src/RacingGame.Physics/README.md` si l'état de piste y est décrit.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Journal` ;
  - `-Palier reference -Only Multijoueur` ;
  - `-Only Parallelisme` ;
  - `-Only SoloIdentical` ;
  - `-Only RubberDeposit` ;
  - `-Palier unit -Only Allocations`.
- **Critère de sortie** :
  - le test du contrat (8 IA sous la pluie : effets appliqués, deux exécutions identiques au bit près, sans débordement) passe ;
  - la sortie solo est identique au bit près ;
  - le palier `unit,architecture` passe.
