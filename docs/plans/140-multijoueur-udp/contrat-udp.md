# Contrat — transport UDP, threads, signature et banc en boucle locale

## 1. Projet

- `src/RacingGame.Race.Udp` (bibliothèque), nouvelle catégorie **`transport`** : références `RacingGame.Race.Protocol` seulement, paquet `LiteNetLib` (dernière version stable 1.x de NuGet, version figée dans le csproj). Mises à jour liées : `src/ProjectGraph.props`, l'ensemble exact des catégories de `tests/RacingGame.Architecture.Tests/Projets/ArchitectureScenarios.cs`, la liste des catégories de `docs/ARCHITECTURE.md`. `RacingGame.Host` et `RacingGame.Harness` le référencent (prompt 02 pour Harness, prompt 04 pour Host).
- Compilation AOT de l'hôte vérifiée au prompt 04 (`./tools/test.ps1 -Palier e2e`) : un avertissement de découpage ou d'AOT venu de LiteNetLib = `Bloqué (information manquante : avertissements …)`, sans le masquer.
- `src/determinisme-adaptateurs.txt` : `RacingGame.Race.Udp;RacingGame.Race.Udp.UdpPump;sockets et horloge murale : transport réseau`.

## 2. Extrémités

- `UdpRaceHost : IRaceConnection, IDisposable` : `UdpRaceHost(IPAddress bind, int port, int maxPeers = 8, NetworkConditions? conditions = null)`. Écoute ; accepte une demande de connexion LiteNetLib si la chaîne de connexion vaut `"rg-race/" + WireCodec.ProtocolVersion` et s'il reste une place ; attribue l'adresse `JoinPayloads.FirstAddress + i` (128 à 135, la première libre) ; `Port` rend le port effectif (port 0 = éphémère, pour les tests).
- `UdpRaceClient : IRaceConnection, IDisposable` : `UdpRaceClient(string address, int port, NetworkConditions? conditions = null)` ; `State` (`Connecting`, `Connected`, `Disconnected`) ; `Local` = `ParticipantId.Local` jusqu'à l'acceptation (comme `SimulatedNetwork.Connect`), le `RemoteRaceClient` existant fait la poignée de main par-dessus.
- **Routage** : identique à `SimulatedNetwork` (lire `SimulatedNetwork.Post`) : l'extrémité serveur écrit `Header.From` = adresse du pair pour tout message reçu ; `To = Broadcast` → tous les pairs ; `To` = adresse 128–135 → ce pair ; tout autre `To` → `Dropped++` (`RaceServer.Route` traduit déjà le participant en adresse). Déconnexion LiteNetLib d'un pair : adresse libérée, aucun message inventé (le serveur déclare `Left` après 3 s comme au 3b).
- **Canaux** : `CarState` sur le canal 1 en `DeliveryMethod.Unreliable` ; `Clock` (Ping et Pong) sur le canal 2 en `Unreliable`, signé comme les autres trames postérieures à l'acceptation (révision du 2026-12-21 : horloge sur le canal 2 non fiable, blocage derrière l'instantané mesuré au prompt 08 ; un Ping ou un Pong perdu est toléré par `ClockSync`) ; tout le reste sur le canal 0 en `ReliableOrdered`. Côté receveur, un état plus ancien (`EmitStep`) que le dernier livré pour la même voiture est ignoré.
- **Livraison** : `Drain(step, sink)` décode les trames arrivées depuis le dernier appel, dans l'ordre d'arrivée, avec `DeliverAtStep = step`. `LatencySteps` = 0. `Dropped` = trames non envoyées faute de place dans l'anneau sortant.

## 3. Threads

- Le pas (`Post`, `Drain`) ne fait aucun appel à LiteNetLib : il encode dans un **anneau d'octets sortant** et décode depuis un **anneau entrant**, tous deux à un producteur et un consommateur, préalloués (4 Mio chacun), enregistrement = `int longueur` + `byte destination` (adresse ou 255 diffusion) + trame ; indices publiés par `Volatile.Write` et lus par `Volatile.Read`. Anneau entrant plein : la trame est perdue et comptée (`Overflow`).
- `UdpPump` : un thread de fond par extrémité (`"rg-udp-host"`, `"rg-udp-client"`), boucle : `NetManager.PollEvents()` (événements sur ce thread, `UnsyncedEvents = false`), vidage de l'anneau sortant vers `NetPeer.Send(ReadOnlySpan<byte>, canal, méthode)`, puis attente de 0,5 ms (`Thread.Sleep(0)` si une trame est arrivée, sinon `Thread.Sleep(1)`). `Dispose` arrête le thread et le `NetManager` (attente de 1 s au plus).
- Aucune allocation dans le pas après la première seconde ; les allocations de LiteNetLib restent sur le thread de pompe.

## 4. Signature des messages fiables

- Reprise du [contrat du 139](../archives/139-multijoueur-reseau-robuste/contrat-participants.md), § 2 : `K = HKDF-SHA256(ikm = Token, salt = SessionKey, info = "rg-msg", 32 octets)` (`HKDF.DeriveKey`), signature `HMAC-SHA256(K, trame sans signature)` tronquée à 16 octets (`HMACSHA256.HashData(ReadOnlySpan, ReadOnlySpan, Span)`), ajoutée en fin de trame.
- Signés : toutes les trames des canaux 0 et 2 envoyées après l'acceptation (contacts, événements, horloge, charges utiles, descriptions) ; non signés : les états (canal 1) et la poignée de main elle-même (`JoinRequest`, `JoinAccepted`, `JoinRefused`).
- Le serveur vérifie avec la clé du pair émetteur (`CryptographicOperations.FixedTimeEquals`) ; échec → trame ignorée, `BadSignature++`. Le serveur signe chaque trame fiable avec la clé du pair destinataire (une diffusion est signée par pair). Le client signe et vérifie avec sa propre clé.
- L'extrémité apprend `Token` et `SessionKey` par `UseKeys(ParticipantId participant, ReadOnlySpan<byte> token, ReadOnlySpan<byte> sessionKey)` : appelé par `RaceServer` à l'acceptation (côté serveur, par pair) et par `RemoteRaceClient` à la réception de `JoinAccepted` (côté client). Sans clés (avant l'acceptation, ou `NetworkRig` en mémoire), rien n'est signé.
- Cas numériques (`tests/RacingGame.Race.Tests/UdpSignatureTests.cs`) : `Token` = octets 0 à 15, `SessionKey` = 16 × 0xFF → `K` = `c89ffb1e5c8fbda047eb19e4ac9c9198d3f6015e8c60203f41d41388fc3916c8` ; trame `01 02 03 04 05` → signature `86e658cbdf64c4738d9236127b9be305`. Trame modifiée d'un bit → refusée ; clé d'un autre pair → refusée.

## 5. Conditions injectées (bancs seulement)

- `NetworkConditions` non nulles : à l'émission, dans le pas, chaque trame attend dans une file datée **en pas** : départ au pas `s + round((latence + gigue tirée) · Hz / 1000)` (`DeterministicRandom` semé par `NetworkConditions.Seed` et l'adresse) ; une trame d'état est perdue avec la probabilité `LossRate` ; une trame fiable n'est jamais perdue et ne part jamais avant la précédente. `NetworkConditions.StateRateHz` décime les états comme `SimulatedNetwork`. L'extrémité reçoit la fréquence par `UseRate(int hz)` avant le premier `Post`.
- Sans conditions, la trame part au prochain tour de pompe.

## 6. Banc en boucle locale (`src/RacingGame.Harness/NetworkRig.cs`, `NetworkRigSetup.Transport`)

- `enum RigTransport { Simulated = 0, Udp = 1 }` ; `Udp` : `UdpRaceHost(IPAddress.Loopback, 0, …)` et un `UdpRaceClient("127.0.0.1", port, …)` par humain, mêmes conditions ; le banc fait avancer tout le monde dans son thread comme aujourd'hui et appelle `Drain` à chaque pas ; avant le premier pas, il attend la connexion de chaque client (5 s au plus).
- Les scénarios existants gagnent un cas UDP sans changer leurs seuils (`tests/RacingGame.Reference.Tests/Multijoueur/UdpBoucleTests.cs`) :
  - `DeuxClientsScenarios` (Sebring, conditions de référence) : écart de prédiction ≤ 0,5 m ;
  - `ContactReseauScenarios` : tout ce que A envoie est appliqué une fois par B (somme des impulsions nulle à 1e-6 N·s, au plus un définitif par pas, rien de perdu) ; ΔV et impulsion relevés sans seuil (révision du 2026-12-21, voir contexte.md, « Contact sous gigue ») ;
  - `PisteReseauScenarios` : critères (a), (b) et (b') du 3b ;
  - `ParticipantsScenarios` : arrivée et reconnexion ;
  - aucun `Dropped` ni `Overflow`, `BadSignature` = 0, 0 octet alloué dans les pas après 5 s.
- **Débit** (relevé, sans seuil) : octets envoyés par type (`WireKind`, et `PayloadKind` pour les charges utiles) par client et par seconde, et total du serveur, pour (1) 2 humains et 4 IA sous la pluie (Sebring, 60 s) ; (2) 2 humains et 30 IA sur le sec (Sebring, 30 s). Consigné dans le compte rendu et les acquis.
