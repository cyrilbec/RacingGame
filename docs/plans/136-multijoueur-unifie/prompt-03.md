# Prompt 03 — Monde des voitures extrait de la session

Modèle : Sonnet, thinking high (égalité au bit, ordre des opérations flottantes)

Contrats à lire : [contrat-monde.md](contrat-monde.md).

- **Objectif** : refactorisation pure. Extraire `CarWorld` de `PhysicsSession` selon la section « prompt 03 » du contrat.
  - Le comportement reste identique au bit près, sans adversaire comme avec : même ordre d'opérations, mêmes types flottants et même agencement de `SaveState`.
  - `PhysicsSession` garde son API publique et délègue.
- **Fichiers de départ** :
  - `src/RacingGame.Session/PhysicsSession.cs` (`AddOpponent`, `AdvanceCore`, `Reset`, `SaveState`, `LoadState`, `RefreshScheduledOpponents`) ;
  - `src/RacingGame.Session/OpponentWorkers.cs` (tout le fichier, partie de `PhysicsSession`) ;
  - `src/RacingGame.Session/OpponentScheduler.cs` ;
  - `src/RacingGame.Session/OpponentState.cs`.
- **Règles** :
  - Ne déplacer que du code. Aucune formule modifiée, et aucun nouveau verrou. Les règles de threads de `docs/ARCHITECTURE.md` (« Adversaires (travailleurs) ») restent vraies : mettre à jour seulement le nom du fichier cité.
  - Au plus 500 lignes par fichier (RG0008).
  - Les scénarios existants et leurs seuils sont intouchables. Un test qui casse signale une erreur d'extraction, et non un test à modifier. Échec non résolu : `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Adversaire` ;
  - `-Palier reference -Only Adversaires` ;
  - `-Palier reference -Only Parallelisme` ;
  - `-Palier reference -Only Multijoueur` (parité du prompt 01) ;
  - `-Palier reference -Only Determinisme` ;
  - `-Palier unit -Only Allocations`.
- **Critère de sortie** :
  - tous ces tests passent sans modification ;
  - `PhysicsSession.cs` est nettement sous 500 lignes ;
  - le palier `unit,architecture` passe.
