# Prompt 08 — Contacts entre deux humains

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-contacts.md](contrat-contacts.md), [contrat-rollback.md](contrat-rollback.md) (section 3).

- **Objectif** : résolveur au plus petit identifiant, provisoires côté cible, remplacement par le définitif via le rollback, accusé `ContactApplied` relayé par le serveur, comptage ; scénario `ContactReseauScenarios` sur le banc à deux clients.
- **Fichiers de départ** :
  - `src/RacingGame.Session/PhysicsSession.Contacts.cs` (`ResolveRemoteContacts`), `src/RacingGame.Session/Race/RemoteCarBody.cs` (`TakeImpulse`, anneau en vol, `SetSample`), `ContactLedger.cs` ;
  - `src/RacingGame.Race.Server/RaceServer.cs` (`OnContact`, `OnRaceEvent`), `src/RacingGame.Race.Protocol/Messages.cs` (`RaceEventKind`, `ContactMessage`) ;
  - `src/RacingGame.Harness/ContactAsymetriqueScenarios.cs` (`ContactCase`, `Spawn`, `Compare`), `NetworkRig.cs`.
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/ContactReseauTests.cs` (les deux cas, critères du contrat) ; cas unitaires de remplacement des provisoires (fenêtre W, signe) dans `tests/RacingGame.Session.Tests`.
- **Règles** :
  - paires humain–IA inchangées : `ContactConnexionTests` et `ContactAsymetriqueTests` passent sans modification ;
  - aucune allocation dans le pas ;
  - ne pas modifier les critères (±20 %, 1e-6 N·s) ; un écart = `Bloqué (échec : …)` avec les chiffres.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only ContactReseau` ;
  - `-Palier reference -Only ContactConnexion` et `-Only ContactAsymetrique` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne les écarts de ΔV et d'impulsion des deux cas et le nombre de rollbacks par type.