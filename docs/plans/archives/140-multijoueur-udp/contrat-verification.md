# Contrat — vérification des tours et failles du plan 3b

## 1. Envoi du replay (client)

- Après l'arrivée du joueur (`RaceEventKind.Finished` le concernant) en mode réseau, la session écrit son replay hybride en mémoire (`ReplayFile` et `HybridReplayCodec.Write`, comme l'enregistrement existant, dans un `MemoryStream` préalloué hors du pas : l'écriture se fait au premier pas après l'arrivée, hors du relevé d'allocation des bancs) puis l'envoie au serveur en morceaux.
- Nouveaux `PayloadKind` : `ReplayChunk = 7` (`int Offset`, `int Total`, puis les octets ; au plus `MaxPayloadBytes`), `ReplayDone = 8` (`byte[32]` SHA-256 du fichier). Au plus 4 morceaux par pas.
- Le serveur assemble par participant (tampon de `Total` octets, au plus 256 Mio, refus au-delà : `RaceEventKind.LapsUnverified = 17`, `Value` = 1), vérifie le SHA-256, puis lance la vérification.
- Clients qui envoient (révision du 2026-12-21, prompt 12) : le banc (`NetworkRig`) et `GameHost` en `Join` et pour le joueur local du mode `Host`. Serveurs qui vérifient : le serveur dédié et le serveur de l'hébergement (`HostedLocalServer`), chacun avec une fabrique qui ouvre un circuit propre à la vérification.

## 2. Re-simulation (serveur)

- `LapVerifier` (`src/RacingGame.Race.Server/LapVerifier.cs`) : un thread de fond `"rg-lap-verify"` par vérification ; re-simule la voiture du joueur comme `ReplayHybrideScenarios.Run` (composition `SessionComposer.Compose(..., Replay: loaded)`, sans serveur ni IA), avec le véhicule et le circuit du contenu du serveur (`RaceServer.UseContent`). Le circuit de la vérification est ouvert pour elle seule (`LapVerificationContent.OpenStage`, appelé une fois par le thread de vérification) : elle ne partage avec les sessions vivantes du processus (serveur, IA, joueur de l'hôte) aucun objet du circuit. Le serveur dédié branche `UseVerification` sur le contenu qu'il charge.
- Pendant la course, le serveur garde pour chaque humain les états reçus (`EmitStep`, `VehicleState`) des pas de passage de ligne et, entre deux, un état sur 6 (10 Hz à 60 Hz d'envoi) : `VerifiedTrace`, préalloué à `laps · 2 h · 10 Hz` au plus.
- **Mode** : `Exact` si `SolverSignature` du replay = celle du serveur (`contrat-fil.md`, § 3), sinon `Tolerance`.
  - `Exact` : à chaque état gardé, l'état re-simulé au même pas a les mêmes bits de position, d'orientation et de vitesse ;
  - `Tolerance` (documenté non exact, seuils à confirmer par la mesure 5 sous Linux) : écart de position ≤ 0,10 m et pas de passage de ligne à ± 10 ms près.
- Un tour est vérifié si tous ses états gardés concordent ; sinon il est annulé (`RaceDirector.VoidLap`, rétroactif sur le classement final). Événements diffusés à la fin : `RaceEventKind.LapVerified = 15` (`Subject` = participant, `Value` = tour) et `LapVoided = 16` (idem). Le classement final repart (`Standings`) après la vérification.
- Replay absent 60 s après l'arrivée, ou refusé (`ReplayCompatibility.Check` = `Refus`) : `LapsUnverified` (`Value` = 0 absent, 2 refusé) ; les tours restent comptés et marqués non vérifiés dans le classement (`StandingsEntry` inchangé : marque dans `RaceDirector.Unverified(participant)`).

## 3. Scénario (`src/RacingGame.Harness/VerificationToursScenarios.cs`, test `tests/RacingGame.Reference.Tests/Multijoueur/VerificationToursTests.cs`)

- `NetworkRig` en mémoire (`RigTransport.Simulated`), conditions de référence, ovale, 2 humains pilotés par `AiDriver`, 2 IA, 3 tours, contacts possibles.
- Client A honnête : 3 tours `LapVerified`, mode `Exact`, 0 `LapVoided`.
- Client B falsifie ses états à partir du tour 2 : position envoyée avancée de 0,3 m le long de la vitesse (sous le seuil de téléportation de `Plausibility`) : tour 1 vérifié, tours 2 et 3 `LapVoided`, 0 violation de vraisemblance.
- Re-simulation : durée relevée (s de calcul par minute de course) ; pendant la vérification (thread à part, priorité sous la normale, à partir du pas qui suit son lancement), au plus 0,1 % des pas du serveur au-delà de sa période et aucun au-delà de 5 périodes (révision du 2026-12-21 : 1 ou 2 pas de 1,1 à 2,1 ms sur 35 000 à 1 000 Hz, aucun hors vérification ; le SHA-256 du replay se calcule au fil des morceaux, jamais d'un bloc dans un pas).

## 4. Failles laissées par le 3b (`docs/ARCHITECTURE.md`, « Multijoueur réseau (plan 139) »)

- **`EmitStep` choisi par le client** : le serveur borne l'`EmitStep` d'un état reçu à `[pas du serveur − 2 · Hz ; pas du serveur + LatencySteps + Hz / 10]` (pas convertis par l'horloge de la connexion) ; hors bornes → état ignoré et une violation `Plausibility`. Un `EmitStep` inférieur ou égal au précédent du même humain → ignoré, sans violation.
- **Excuse de contact sans preuve** : l'excuse de 0,5 s après un contact ne vaut que si le serveur a relayé un `ContactMessage` visant cet humain dans les 0,5 s (journal des contacts relayés par participant) ; sinon pas d'excuse.
- **Impulsions vers les IA non bornées** : un contact émis par un humain vers une IA est borné à `|J| ≤ m_cible · 30 m/s` et `|ΔL| ≤ I_max · 30 rad/s` (masse et inertie de la cible lues dans le monde des IA) ; au-delà → contact ignoré et une violation.
- **`_step` non remis à 0 au `Reset`** : `RaceServer.Reset` remet le pas à 0 ; cas unitaire : `Reset` puis `AdvanceStep(1)` → le premier balayage de piste repart de la cellule 0.
- Cas unitaires dans `tests/RacingGame.Race.Tests/PlausibilityTests.cs` (bornes d'`EmitStep`, excuse avec et sans contact relayé, impulsion bornée) et `RaceServerTests` (`Reset`).
