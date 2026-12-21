# Prompt 05 — Arrivée en cours de course

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-participants.md](contrat-participants.md) (section 3, scénario « Arrivée » du § 6), [contrat-piste.md](contrat-piste.md) (section 5, format `TrackCells`).

- **Objectif** : `NetworkRig.AddClient` ; instantané du serveur (voitures, classement, piste en morceaux) ; `TrackSynced` et retenue du client ; placement en dernière place de grille ; 5 s sans contact ; arrivée tardive dans le directeur.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/RaceServer.cs`, `RaceDirector.cs` (`Join`), `RaceTracker.cs`, `StartGateDriver.cs` ;
  - `src/RacingGame.Session/Race/RemoteCarSet.cs`, `src/RacingGame.Session/PhysicsSession.Contacts.cs` (`ResolveRemoteContacts`) ;
  - `src/RacingGame.Harness/NetworkRig.cs`, `RemoteRaceClient` (prompt 04).
- **Tests** : scénario « Arrivée » dans `tests/RacingGame.Reference.Tests/Multijoueur/ParticipantsTests.cs`.
- **Règles** :
  - au plus 16 morceaux par pas du serveur ; aucune allocation dans le pas ;
  - ne pas modifier le scénario ni ses critères ; un écart = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Participants` ;
  - `-Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne la durée de la synchronisation de la piste et le nombre de morceaux.