# Prompt 05 — Contacts par la connexion

Modèle : Sonnet, thinking high (conservation de la quantité de mouvement, un seul résolveur par paire)

Contrats à lire : [contrat-contacts.md](contrat-contacts.md), [contrat-protocole.md](contrat-protocole.md), [contrat-monde.md](contrat-monde.md), [contrat-mesures.md](contrat-mesures.md).

- **Objectif** : rétablir les contacts entre le joueur et les IA par le chemin du réseau.
  - **Session** : au pas s, `RemoteCarBody.PredictTo(s)` pour chaque voiture présente, puis `CarContactSolver.Resolve(…, localCount: 1)` avec le joueur en indice 0, puis `TakeImpulse` et un `ContactMessage` par IA touchée.
  - **Serveur** : `OnContact` appelle `IExternalImpulseTarget.ApplyExternalImpulse` sur l'IA cible au pas de livraison, avant `CarWorld.Advance`.
  - **Monde des IA** : `CarWorld.ResolveContacts` résout les paires entre IA seulement.
  - `ContactLedger` tient le registre.
  - **Acquittement** (`contrat-contacts.md`, « Impulsions en vol ») : `AiWorld` publie `AppliedContactSequence` par voiture après son pas effectif, et `RemoteCarSet` le passe à `SetSample`.
- **Fichiers de départ** :
  - `src/RacingGame.Session/CarContactSolver.cs` (`CarContactSolver.Resolve`) ;
  - `src/RacingGame.Session/PhysicsSession.cs` (`AdvanceCore`, `ResolveCarContacts`, `CarContactCount`) ;
  - `src/RacingGame.Session/Race/RemoteCarSet.cs` et `RemoteCarBody.cs` ;
  - `src/RacingGame.Race.Server/RaceServer.cs` et `AiWorld.cs` ;
  - `src/RacingGame.Harness/ContactAsymetriqueScenarios.cs`.
- **Tests à écrire** : `tests/RacingGame.Reference.Tests/Multijoueur/ContactConnexionTests.cs`. Ils reprennent le choc arrière et le choc latéral du prompt 01, passés par la pile complète (session et serveur local), à 1 000 et 2 000 Hz.
  - Le ΔV de chaque voiture et l'impulsion restent à ±10 % des constantes symétriques de `ContactAsymetriqueTests`.
  - La somme des impulsions linéaires de la paire est nulle à 1e-6 N·s.
  - Il y a au plus une application par pas et par côté (registre).
  - Retirer les `Skip` posés au prompt 04.
- **Règles** :
  - L'ancienne surcharge de `CarContactSolver.Resolve` reste identique au bit près.
  - Sans adversaire, la sortie est identique au bit près.
  - Aucune allocation dans le pas.
  - Ne modifier ni les constantes ni les seuils des tests de `Multijoueur`. Un écart est un `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Multijoueur` ;
  - `-Only Adversaires` ;
  - `-Only SoloIdentical` ;
  - `-Palier unit -Only Allocations`.
- **Critère de sortie** :
  - les tests ci-dessus passent ;
  - plus aucun `Skip` du prompt 04 ;
  - le palier `unit,architecture` passe ;
  - les écarts mesurés figurent dans le compte rendu.
