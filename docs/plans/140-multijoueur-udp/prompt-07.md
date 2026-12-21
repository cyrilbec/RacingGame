# Prompt 07 — Vérification des tours par re-simulation

Modèle : Sonnet, thinking high (égalité au bit)

Contrats à lire : [contrat-verification.md](contrat-verification.md) (sections 1 à 3), [contrat-fil.md](contrat-fil.md) (section 3, `SolverSignature`).

- **Objectif** : envoi du replay hybride par le client après l'arrivée (`ReplayChunk`, `ReplayDone`) ; assemblage côté serveur ; `VerifiedTrace` ; `LapVerifier` (thread de fond, modes `Exact` et `Tolerance`) ; événements `LapVerified`, `LapVoided`, `LapsUnverified` ; annulation rétroactive et classement final renvoyé ; scénario « Vérification des tours ».
- **Fichiers de départ** :
  - `src/RacingGame.Session/Replay/HybridReplayCodec.cs`, `ReplayFile.cs`, `ReplayCompatibility.cs` ; l'enregistrement du replay par la session (à retrouver par grep de `HybridReplayCodec.Write`) ;
  - `src/RacingGame.Harness/ReplayHybrideScenarios.cs` (`Run` : re-simulation de la voiture du joueur) ;
  - `src/RacingGame.Race.Server/RaceServer.cs` (`OnCarState`, `OnPayload`), `RaceDirector.cs` (`VoidLap`, `Verify`, classement final), `Plausibility.cs` ;
  - `src/RacingGame.Race.Protocol/Payload.cs` (`PayloadKind`), `Messages.cs` (`RaceEventKind`) ;
  - `src/RacingGame.Harness/NetworkRig.cs`, `ParticipantsScenarios.cs` (modèle d'un client qui falsifie ses états : scénario « Vraisemblance » du 3b).
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/VerificationToursTests.cs` (§ 3) ; cas unitaires d'assemblage (morceaux reçus dans l'ordre du canal fiable : assemblage complet ; SHA-256 faux → `LapsUnverified` 2 ; taille au-delà de 256 Mio → `LapsUnverified` 1) dans `tests/RacingGame.Race.Tests/ReplayUploadTests.cs`.
- **Règles** :
  - aucune allocation dans le pas du serveur ni du client hors de l'écriture du replay (premier pas après l'arrivée, exclu du relevé) ;
  - solo et replays existants inchangés : `-Only ReplayHybride` et `-Only Replay` repassent ;
  - ne pas modifier les seuils du contrat ; un tour honnête non vérifié en mode `Exact` = `Bloqué (échec : …)` avec le premier pas en écart et les deux états.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only VerificationTours` ;
  - `-Palier unit -Only ReplayUpload` ;
  - `-Palier reference -Only ReplayHybride` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne la durée de re-simulation par minute de course et le mode obtenu.
