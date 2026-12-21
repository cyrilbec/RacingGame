# Prompt 11 — Rollbacks étalés répétés pendant un contact prolongé

Modèle : Sonnet, thinking high (débogage numérique)

Contrats à lire : [contrat-udp.md](contrat-udp.md) (section 6).

- **Symptôme** (mesuré au prompt 03) : `UdpBoucleTests.ContactsDansLaPorte(LateralInCorner)` échoue ; le même cas en réseau simulé passe (`ContactReseauTests`).

  | Lecture | Référence symétrique | Réseau simulé | UDP sur 127.0.0.1 (10 exécutions) |
  |---|---|---|---|
  | ΔV A (m/s) | 0,924 | 0,987 | 0,58 et moins |
  | ΔV B (m/s) | 1,456 | 1,510 | de 1,36 à 3,6 (2,75 dans un cas) |
  | impulsion A (N·s) | 5 580 | 5 204 | de 3 237 à 5 702 |
  | rollbacks de B | — | `Spread` 2, `AtPresent` 21, `Switches` 2 | `Spread` 13, `AtPresent` 0, `Switches` 13 |
  | provisoires recorded/replaced/unconfirmed | — | 205/1/15 | 258/13/2 |

- **Déjà établi, ne pas refaire** :
  - cadencer le réseau simulé sur l'horloge murale (`RealTimePacer`) ne change rien, au bit près : le temps réel seul n'est pas la cause ;
  - la cause est donc l'arrivée des corrections : en UDP, elles arrivent par paquets irréguliers, et le travail de la copie fantôme a le temps de se garer (`RollbackWorker.IsParked`) entre deux paquets ; chaque paquet lance alors son propre travail étalé (`PlayerRollback.BeginStep`, branche `needsJob`, `_list.Clear()` à chaque nouveau lot). En réseau simulé, les corrections suivantes tombent pendant que le travail n'est pas encore garé et partent au présent (`AddSpread`) ;
  - le chemin des rollbacks étalés répétés pendant un contact long donne donc un ΔV de B jusqu'à deux fois trop grand. Le jeu sur deux PC suivra ce chemin.
- **Pistes à vérifier, dans cet ordre** :
  1. un nouveau travail qui part avant le pas de la bascule précédente : état de départ (`PlayerHistory.StateOf`) et contact en attente (`PendingOf`) réécrits par `ShadowRun.Step` ou laissés de l'ancienne ligne, corrections du lot précédent perdues ou appliquées deux fois (`CorrectionList` est vidée à chaque lot, ses drapeaux `_baked` aussi) ;
  2. les impulsions provisoires de B (`ProvisionalContacts`) : retirées une fois par leur correction de signe opposé, ou à nouveau présentes dans un `PendingOf` rejoué ;
  3. l'ordre d'arrivée des contacts (canal 0, fiable) et des états (canal 1) en UDP, s'il change l'appariement provisoire/définitif.
- **Reproduction d'abord, sans réseau** : un test de `tests/RacingGame.Session.Tests/Multijoueur/` (fichier `RollbacksEtalesRepetesTests.cs`) qui pilote `PlayerRollback` (ou la session distante, comme les tests voisins) avec les mêmes corrections livrées en un seul lot et en plusieurs lots séparés par le repos du travail. L'état final de B doit être le même à 1e-5 près, en position et en vitesse. Le test échoue avant la correction et passe après.
- **Fichiers de départ** : `src/RacingGame.Session/Rollback/PlayerRollback.cs` (`BeginStep`, `Join`, `Abandon`, `FinishSwitch`), `ShadowRun.cs` (`Begin`, `Step`), `CorrectionList.cs` (`Apply`, `Clear`), `PlayerHistory.cs`, `ProvisionalContacts.cs`, `RollbackWorker.cs` (`IsParked`, `HasCaughtUp`).
- **Règles** :
  - ne pas modifier `ContactReseauScenarios`, `ContactAsymetriqueScenarios`, `UdpBoucleTests`, `ContactReseauTests`, `ContactAsymetriqueTests`, `ContactConnexionTests` ni leurs seuils. Un seuil inatteignable après la correction = `Bloqué (échec : …)` avec les chiffres ;
  - le solo reste identique au bit près (`CourseConforme`, `Determinisme`, `HoteReference` sans régénération) ;
  - aucun verrou ni allocation ajoutés dans le pas ;
  - si la correction demande un choix de conception (par exemple, regrouper les lots d'un même contact en un seul travail, ou toujours finir au présent), la faire seulement si elle tient tous les tests ci-dessous ; sinon `Bloqué (information manquante : …)` avec les options mesurées.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only RollbacksEtalesRepetes` ;
  - `-Palier reference -Only ContactsDansLaPorte`, trois fois de suite, les deux cas réussis à chaque fois (l'UDP n'est pas déterministe : les compteurs de rollback de chaque exécution vont dans le compte rendu) ;
  - `-Palier reference -Only Multijoueur` ;
  - `-Palier unit -Only RealtimeAdversaire` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent. Le compte rendu donne la cause trouvée, ΔV A, ΔV B et l'impulsion A des trois exécutions UDP, et les compteurs de rollback.
