# Prompt 06 — Déconnexion et reconnexion

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-participants.md](contrat-participants.md) (section 4, scénario « Reconnexion » du § 6).

- **Objectif** : délai de 3 s, `Left`, participant retiré dans le directeur et chez les clients ; `RigClient.Disconnect` et `Reconnect` ; reconnexion par jeton avec progression conservée et ancienne connexion déliée ; refus d'un jeton inconnu.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/RaceServer.cs` (table des connexions, prompt 04), `RaceDirector.cs`, `RaceTracker.cs`, `src/RacingGame.Race.Protocol/Standings.cs` (`StandingsEntry`) ;
  - `src/RacingGame.Race.Server/RaceDirector.cs` (drapeaux jaune et bleu : ignorer un retiré) ;
  - `src/RacingGame.Session/Race/RemoteCarSet.cs` (`OnRaceEvent`, `Left`) ;
  - `src/RacingGame.Harness/NetworkRig.cs`.
- **Tests** : scénario « Reconnexion » dans `ParticipantsTests` ; cas unitaires : jeton d'un participant encore lié → ancienne connexion déliée ; participant retiré ignoré par les drapeaux.
- **Règles** :
  - aucune allocation dans le pas ;
  - ne pas modifier le scénario ni ses critères ; un écart = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Participants` ;
  - `-Palier unit -Only Join` et `-Only RaceFlag` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.