# Prompt 12 — Envoi du replay par le client réel et vérification en hébergement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-verification.md](contrat-verification.md) (sections 1 et 2).

- **Constat** (prompt 07) : seul le banc (`NetworkRig`, création d'un client) appelle `PhysicsSession.ConfigureReplayUpload` ; `GameHost` ne le fait jamais. En jeu, aucun replay n'arrive : le serveur dédié marque chaque humain `LapsUnverified` (`Value` = 0) 60 s après son arrivée. `HostedLocalServer` (mode `Host`) n'appelle pas `RaceServer.UseVerification`.
- **Objectif** :
  - en mode `Join` et pour le joueur local du mode `Host`, `GameHost` configure l'envoi du replay comme le banc : `ReplayRecorder` et `HybridReplayRecorder` de la session (préremplis par `GameHost.PrefillRecorder` ; en réseau, le nombre de participants de l'enregistreur hybride est celui de la course, pas `_opponentVehicles.Count`), en-tête par `NetworkReplay.Header`, puis `composed.Session.ConfigureReplayUpload(new ReplayUpload(...))` ;
  - en mode `Host`, le serveur vérifie les tours des humains distants : `RaceServer.UseVerification(new LapVerificationContent(fabrique du circuit, stageId, SHA-256 de stage.json, dossier des véhicules, gomme))`, comme `DedicatedServer` ;
  - rien ne change hors réseau (solo identique au bit près, aucun enregistrement nouveau).
- **Fichiers de départ** :
  - `src/RacingGame.Harness/NetworkRig.cs` (création d'un client : bloc `ConfigureReplayUpload`, modèle à reproduire) ;
  - `src/RacingGame.Race.Dedicated/DedicatedServer.cs` (appel de `UseVerification`, `LoadStage`, `ReplayHash.OfFile`) ;
  - `src/RacingGame.Host/GameHost.Compose.cs` (`ConnectNetwork`, `HostNetworkSession`, `NetworkFingerprints`), `src/RacingGame.Host/GameHost.Recording.cs` (`PrefillRecorder`, `_vehicleSha`, `_stageSha`), `src/RacingGame.Host/Multiplayer/NetworkSessions.cs` (`Host`) ;
  - `src/RacingGame.Session/Race/ReplayUpload.cs`, `src/RacingGame.Session/Replay/NetworkReplay.cs` (`Header`), `src/RacingGame.Race.Server/RaceServer.Verification.cs` (`UseVerification`, `VerificationContent`).
- **Tests** (nouveaux, dans `tests/RacingGame.Host.Tests/Multijoueur/`) :
  - composition `Join` et `Host` sans rendu : `Session.ReplayUpload` non nul ; en `Host`, le `RaceServer` de `HostedLocalServer` a un `VerificationContent` non nul ;
  - composition solo : `Session.ReplayUpload` nul et aucun `HybridReplayRecorder` créé sans adversaire.
- **Règles** :
  - le circuit de la vérification est ouvert par la fabrique dans le thread du vérificateur (jamais le `StageSetup` des sessions vivantes) ;
  - ne pas modifier les scénarios `HebergerRejoindre`, `VerificationTours`, `Dedicated` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Multijoueur` ;
  - `-Palier reference -Only HebergerRejoindre` ; `-Palier reference -Only Dedicated` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu dit si un tour joué en `Join` contre le serveur dédié arrive vérifié (scénario headless si faisable en moins de 60 s, sinon `— essai en jeu`).
