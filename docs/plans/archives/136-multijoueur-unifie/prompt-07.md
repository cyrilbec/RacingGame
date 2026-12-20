# Prompt 07 — Replay hybride : format et enregistrement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-replay.md](contrat-replay.md), [contrat-piste.md](contrat-piste.md).

- **Objectif** : passer au format 7 (sections Participants, États, Contacts du joueur, Effets de piste). L'enregistrement est préalloué et branché sur les accroches de la session. L'hôte écrit le fichier comme aujourd'hui, et les versions 3 à 6 restent lisibles. Pas de rejeu dans ce prompt : il vient au prompt 08.
- **Fichiers de départ** :
  - `src/RacingGame.Session/Replay/ReplayFile.cs` (`BuildPayload`, `Parse`, `WriteCommands`, `ReadCommands`, `CurrentFormatVersion`) ;
  - `src/RacingGame.Session/Replay/ReplayRecorder.cs` ;
  - `src/RacingGame.Session/Replay/ReplayCompatibility.cs` (`ReplayCompatibility.Check`) ;
  - `src/RacingGame.Physics/VehicleSimulator.ExternalContact.cs` (l'attente de contact, à exposer par `ReadPendingContact` et `WritePendingContact`) ;
  - `src/RacingGame.Host/GameHost.Recording.cs` (`PrefillRecorder`, `ServiceRecorder`, `StartWrite`, `WriteReplayFiles`) ;
  - `docs/replay.md`.
- **Tests** :
  - aller-retour du format v7 (`tests/RacingGame.Session.Tests`) : écriture puis lecture identique, quantification dans les pas annoncés, en-tête v6 relu ;
  - `ReplayHybrideTailleBench` (`tests/RacingGame.Bench`) avec les seuils du contrat ;
  - les tests de rejeu existants (`ReplayScenarios_RoundTrip`, `ReplayScenarios_DeterministicLap_Porsche`) restent inchangés.
- **Règles** :
  - Sans enregistreur, aucun changement de bits : `SoloIdentical` et l'empreinte du solveur.
  - Aucune allocation dans le pas, enregistreur actif compris (`AllocationsHoteTests`).
  - Mettre à jour `docs/replay.md` (format 7, sections, quantification, compatibilité).
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Replay` ;
  - `-Palier reference -Only Replay` ;
  - `-Palier unit -Only Allocations` ;
  - `-Palier bench -Only ReplayHybrideTaille`, une fois, sur une machine au repos.
- **Critère de sortie** :
  - les tests passent ;
  - la taille extrapolée à 1 h est sous les seuils (chiffres dans le compte rendu) ;
  - le palier `unit,architecture` passe.
