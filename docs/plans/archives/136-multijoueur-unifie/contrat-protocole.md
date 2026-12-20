# Contrat — projets, protocole et transport en mémoire

Lu par les prompts 02, 04, 05 et 06. Un prompt peut ajouter un membre, mais pas en renommer.

## Projets (prompt 02)

| Projet | `Category` | `References` | Rôle |
|---|---|---|---|
| `RacingGame.Race.Protocol` | `cœur` | `RacingGame.Physics` | Messages, `IRaceConnection`, transport en mémoire. Ni horloge, ni thread, ni entrée-sortie. |
| `RacingGame.Race.Server` | `serveur` (nouvelle) | `RacingGame.AI;RacingGame.Physics;RacingGame.Race.Protocol;RacingGame.Session` | Racine de composition du serveur de course : directeur, monde des IA. |

- `RacingGame.Session` ajoute `RacingGame.Race.Protocol` à ses références.
- `RacingGame.Host` et `RacingGame.Harness` ajoutent les deux projets.
- Le projet de tests `tests/RacingGame.Race.Tests` (palier `unit`, `tests/unit.slnf`, `tests/ProjectGraph.props`) référence les deux projets et `RacingGame.Tests.Support`.
- Les deux projets sont `IsAotCompatible` et suivent le modèle `.csproj` de `RacingGame.AI`. Un `README.md` par projet.
- `docs/ARCHITECTURE.md`, tableau « Modules » : deux lignes, plus la règle « `serveur` : racine de composition, seul projet avec `Host` à référencer à la fois `Session` et `AI` ».
- Paquets : aucun au plan 1.

## Identifiants et temps

- `ParticipantId(byte Value)` (readonly record struct) :
  - le joueur local vaut 0, et les IA de 1 à 31 (indice d'adversaire + 1, dans l'ordre de `PublishedStep.Opponents`) ;
  - `Server` = 255, `Broadcast` = 254 et `MaxParticipants` = 32.
- Un pas est un `long` : le numéro du pas de physique de la session (`PhysicsSession._tick` après le pas). Un message « émis au pas s » décrit la fin du pas s.
- `RaceLinkOptions(int LatencyBatches = 1, int SubStepsPerBatch = 1)` ; `LatencySteps` = `LatencyBatches` × `SubStepsPerBatch`, avec `LatencyBatches` ≥ 1.
- Le transport remplit `DeliverAtStep` = `EmitStep` + `LatencySteps`.
- Le destinataire appelle `Drain(s, sink)` au début de son pas s. Sont livrés tous les messages dont `DeliverAtStep` ≤ s, dans l'ordre d'émission (une file FIFO par sens). Avec une latence fixe, cet ordre est aussi celui des `DeliverAtStep`.

## Messages (readonly struct, blittables, sans référence)

- `MessageHeader(ParticipantId From, ParticipantId To, long EmitStep, long DeliverAtStep, uint Sequence)`.
  - `Sequence` est croissant par émetteur.
  - Le transport remplit `DeliverAtStep` et `Sequence`.
- `CarDescriptionMessage(MessageHeader Header, ParticipantId Car, CarDescription Description)` : envoyé à l'arrivée de la voiture.
- `CarStateMessage(MessageHeader Header, ParticipantId Car, VehicleState State, CarControls Controls, CarAppearance Appearance, uint AppliedContactSequence)` (acquittement : `contrat-contacts.md`, « Impulsions en vol » ; au plan 1, il n'y a qu'un résolveur, le joueur, et le plan 3 généralisera à chaque résolveur) :
  - `CarControls(float Throttle01, float Brake01, float Clutch01, float SteerRoadWheelRad)` : les dernières commandes, réservées à la prédiction du plan 3 ;
  - `CarAppearance` : tous les champs d'`OpponentState` hors pose et vitesse linéaire (roues, eau, hors-piste, chaussée mouillée, feux, dommages), avec les mêmes types.
  - La conversion `RaceStateCodec.ToMessage(in OpponentState, …)` et `ToOpponentState(in CarStateMessage)` (Session) doit vérifier `OpponentState.SameAs` après un aller-retour.
- `ContactMessage(MessageHeader Header, ParticipantId Resolver, ParticipantId Target, long ContactStep, uint ContactSequence, Vector3 LinearImpulseNs, Vector3 AngularImpulseNms, Vector3 PositionShiftMeters)`.
  - Les impulsions sont celles qu'il faut appliquer à `Target`.
  - Le moment est calculé autour de `VehicleState.PositionMeters` de la cible.
- `TrackEffectsMessage(MessageHeader Header, long FlushStep, int Slot)` : emplacement de `TrackEffectsPool` (`contrat-piste.md`).
- `RaceEventMessage(MessageHeader Header, RaceEventKind Kind, ParticipantId Subject, int Value)`, avec `RaceEventKind` ∈ {`Joined` = 1, `Left` = 2, `Started` = 3}.

## Interfaces

- `IRaceMessageSink` : `OnCarDescription`, `OnCarState`, `OnContact`, `OnTrackEffects` et `OnRaceEvent`, chacune `(in TMessage message)`.
- `IRaceConnection` :
  - `ParticipantId Local { get; }` et `int LatencySteps { get; }` ;
  - `void Post(in T message)`, une surcharge par message ;
  - `int Drain(long step, IRaceMessageSink sink)`, qui rend le nombre de messages livrés ;
  - `long Dropped { get; }`.
- `ILocalRaceServer` : `void AdvanceStep(long step)`. La session l'appelle dans le thread de simulation, après le pas s du joueur et l'envoi de ses messages. Le serveur vide alors sa file, avance son monde d'un pas et émet.

## Transport `InMemoryRaceLink` (Protocol)

- `InMemoryRaceLink(RaceLinkOptions options, int capacityPerDirection = 4096)`, avec `IRaceConnection Server { get; }` et `IRaceConnection Client(ParticipantId id)` (un seul client au plan 1).
- Files circulaires d'enveloppes préallouées, une par sens. Pas de verrou : un seul thread, celui de la simulation.
- Une file pleine incrémente `Dropped` et ignore le message, sans jamais allouer. Les tests exigent `Dropped` = 0.
- **Tests** (`tests/RacingGame.Race.Tests`) :
  - un message émis au pas s est livré au `Drain(s + LatencySteps)` et pas avant ;
  - l'ordre FIFO est respecté ;
  - aucune allocation sur 10 000 allers-retours (collection `Allocations`) ;
  - le débordement est compté.
