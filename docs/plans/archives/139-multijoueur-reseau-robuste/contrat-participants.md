# Contrat — poignée de main, arrivée en course, déconnexion, reconnexion, vraisemblance

Repris de la fiche, « Compléments, point 4 » et « Architecture : la robustesse, l'autorité ». Pas du serveur ; temps en secondes = pas / Hz. Aucune allocation dans le pas.

## 1. Adresses, clé et jeton

- **Adresse de connexion** : `SimulatedNetwork.Connect` reçoit une adresse de connexion (`ParticipantId` de 128 à 135), distincte de l'identifiant de participant. Le transport **écrase** `Header.From` par l'adresse de l'émetteur à chaque `Post`.
- **Secrets** : `interface ISessionSecrets { void Fill(Span<byte> destination); }`. Production : `RandomSessionSecrets` (`RandomNumberGenerator.Fill`), inscrit dans `src/determinisme-adaptateurs.txt` : `RacingGame.Race.Server;RacingGame.Race.Server.RandomSessionSecrets;production : clé de partie et jetons aléatoires`. Bancs et tests : `SeededSessionSecrets(ulong seed)` sur `DeterministicRandom`.
- **Clé de partie** : 16 octets tirés à la composition du serveur en mode réseau (`RaceServer.SessionKey`). **Jeton** : 16 octets tirés à l'acceptation d'un participant.

## 2. Poignée de main (charges utiles)

- `JoinRequest` (client → serveur) : `byte[16] SessionKey`, `byte[16] PreviousToken` (zéros = première arrivée).
- `JoinAccepted` (serveur → client) : `byte Participant`, `byte[16] Token`, `long ServerStep`, `byte Phase` (`RacePhase`), `byte Resumed` (1 = reconnexion).
- `JoinRefused` : `byte Reason` — `BadKey = 1`, `Full = 2`, `BadToken = 3`, `Excluded = 4`.
- Serveur : table des connexions (adresse → participant lié ou aucun). Avant l'acceptation, tout message d'une connexion autre que `JoinRequest` est ignoré (`Unauthenticated++`). Après, un message dont le participant cité (`Car`, `Resolver`, `Subject` selon le type) n'est pas celui de la connexion est ignoré (`Spoofed++`).
- Identifiant attribué : plus petit libre selon la règle du plan 3a (0, puis au-dessus des IA). Plein (32 participants) : `Full`.
- Client (`RemoteRaceClient`, côté session ou Harness) : poste `JoinRequest` à la connexion, attend `JoinAccepted`, puis seulement démarre `ClockSync`, se présente (`CarDescriptionMessage`) et poste ses états. Le banc `NetworkRig` passe par cette poignée de main pour tous ses clients.
- Solo et `InMemoryRaceLink` : aucune poignée de main (joueur 0 implicite), inchangé.

**Conçu, non codé (plan 4)** : clé de message `K = HKDF-SHA256(ikm = Token, salt = SessionKey, info = "rg-msg", 32 octets)` ; signature `HMAC-SHA256(K, en-tête sérialisé ‖ corps)` tronquée à 16 octets, ajoutée aux messages fiables (contacts, événements, charges utiles, tours à vérifier) ; les états ne sont pas signés mais restent liés à la connexion ; code de connexion du launcher = `adresse:port:clé` (clé en base32). Le contrat UDP du plan 4 reprend ce paragraphe.

## 3. Arrivée en cours de course

- `NetworkRig.AddClient(…)` : un client peut se connecter pendant `RunFor` (même séquence que le constructeur, poignée de main comprise).
- À l'acceptation, le serveur envoie au nouvel arrivant, dans l'ordre : les descriptions et le dernier état de chaque voiture présente ; le classement courant (`Standings`) ; la piste entière en `TrackCells` (toutes les cellules, `Layers` complet), en morceaux de `MaxPayloadBytes`, au plus 16 par pas, le dernier marqué (`Step` négatif = dernier morceau : `−Step`).
- Client : `TrackSynced` faux jusqu'au dernier morceau ; d'ici là, sa voiture est tenue à l'arrêt (commande de retenue de `StartGateDriver`, `Brake = 1`) et il ne poste pas d'état.
- Placement : phase `Free` ou `Grid` → la place de grille normale ; phase `Lights`, `Racing` ou plus → la **dernière** place de la grille. Voiture **sans contact** pendant 5 s après son premier état posté : aucune paire avec elle n'est résolue, ni chez elle ni chez les autres (drapeau `Ghosted` dans `CarStateMessage.Appearance` ou dans un événement `RaceEventKind.Ghosted = 14` avec `Value` = pas de fin).
- Directeur : `Join` en cours de course → tours à 0, aucune pénalité de départ anticipé, classé normalement par progression.

## 4. Déconnexion et reconnexion

- Serveur : `LastHeardStep` par participant humain (tout message accepté). Sans message pendant `3 · Hz` pas : `RaceEventKind.Left` en `Broadcast` (`Subject` = participant, `Value` = 0 pour délai, 1 pour exclusion), le directeur le marque retiré (`StandingsEntry` : drapeau retiré, ignoré par les drapeaux jaune et bleu), la connexion est déliée, le participant garde sa progression.
- Clients : à `Left`, la voiture distante sort des contacts et de l'affichage (`RemoteCarSet`, déjà prévu).
- Reconnexion : `JoinRequest` avec `PreviousToken` d'un participant retiré **ou encore lié** (l'ancienne connexion est alors déliée) → même identifiant, `Resumed = 1`, progression (tours, pénalités, avertissements) conservée ; instantané comme une arrivée ; placement à la dernière pose connue du serveur, vitesse nulle, 5 s sans contact.
- Jeton inconnu : `BadToken`. Participant exclu (§ 5) : `Excluded`.
- `RigClient.Disconnect()` (le client ne fait plus de pas, ses messages en vol sont perdus) et `RigClient.Reconnect()` (nouvelle adresse, même jeton).

## 5. Contrôles de vraisemblance (serveur, par état reçu d'un humain)

`Δt = (EmitStep − EmitStep_précédent) / Hz` ; contrôle ignoré si `Δt ≤ 0`, `Δt > 0,5 s`, pendant 1 s après une (re)connexion, ou pendant 0,5 s après un contact où ce participant est cible ou résolveur (fenêtre d'excuse).
- **Vitesse** : `|v| > 120 m/s` → violation.
- **Gain de vitesse** : `(|v| − |v_préc|) / Δt > 30 m/s²` → violation (la décélération n'est pas contrôlée : chocs et barrières).
- **Téléportation** : `|p − (p_préc + v_préc·Δt)| > 2 m + 30·Δt²` → violation.
- **Portes** : un tour ne compte que si le participant a été observé dans chacun des trois tiers de la longueur du tour depuis le passage précédent (`RaceTracker`), et si aucune violation de téléportation n'a eu lieu pendant ce tour.
- **Sanctions** : 3 violations en 10 s → `RaceEventKind.Warning` (`Value` = 100 + nombre) et, en course, +5 000 ms de pénalité ; 10 violations dans la session → exclusion (`Left`, `Value = 1`), jeton refusé ensuite (`Excluded`).
- Compteurs : `Plausibility.Violations(participant)`, par type.

## 6. Scénarios (`src/RacingGame.Harness/ParticipantsScenarios.cs`, tests `tests/RacingGame.Reference.Tests/Multijoueur/ParticipantsTests.cs`, et cas unitaires dans `tests/RacingGame.Race.Tests`)

- **Poignée de main** (unitaire) : clé fausse → `BadKey` ; 33ᵉ participant → `Full` ; message d'état avant acceptation ignoré ; état d'un client A qui prétend être B ignoré (`Spoofed` = 1) ; jeton inconnu → `BadToken`.
- **Arrivée** : ovale, course de 3 tours, 2 IA, client A ; client B arrive à 20 s. `TrackSynced` en moins de 2 s ; B dernier de la grille, aucun contact appliqué avec B pendant 5 s ; B dans le classement ; au plus 16 morceaux par pas du serveur ; A fait tous ses pas sans trou.
- **Reconnexion** : même course ; B se déconnecte à 30 s ; `Left` reçu par A entre 33 s et 33,5 s, voiture retirée chez A ; B se reconnecte à 40 s avec son jeton : même identifiant, tours et pénalités conservés, de nouveau visible chez A ; un troisième client avec un jeton inconnu est refusé.
- **Vraisemblance** : ovale, 3 tours, client honnête A (`AiDriver`, au moins un contact avec une IA) et client B dont la connexion de test modifie les états postés (téléportation de 50 m vers l'avant toutes les 3 s à partir de 20 s). A : 0 violation. B : avertissement avant 35 s, exclusion avant 80 s ; aucun tour contenant une téléportation n'est compté.
