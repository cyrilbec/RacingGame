# Contrat — encodage binaire, versions et empreintes

Octets en petit-boutiste (`BinaryPrimitives`), aucune allocation à l'encodage ni au décodage. Code dans `src/RacingGame.Race.Protocol/Wire/`.

## 1. Trame

- `WireCodec.ProtocolVersion` = 1 (`ushort`).
- Une trame = un message : `byte WireKind`, puis l'en-tête, puis le corps, puis, pour un message signé, 16 octets de signature (`contrat-udp.md`, § 4).
- `enum WireKind : byte { CarDescription = 1, CarState = 2, Contact = 3, RaceEvent = 4, Clock = 5, Payload = 6 }`. `TrackEffectsMessage` et `StandingsMessage` (créneaux de pool) : `WireCodec.TryEncode` rend `false` ; le mode réseau ne les poste pas.
- **En-tête** (14 octets) : `byte From`, `byte To`, `long EmitStep`, `uint Sequence`. `DeliverAtStep` n'est pas transmis : le receveur le pose au pas de livraison.
- **Corps** : les champs du message dans l'ordre de déclaration, récursivement dans les structures :
  - `float` : ses 4 octets (`BitConverter.SingleToInt32Bits`) ; `double` : 8 ; `int`, `uint`, `long` à leur taille ; `byte` et énumérations sur `byte` : 1 ; `bool` : 1 octet (0 ou 1, toute autre valeur rejetée) ;
  - `Vector3`, `Vector4`, `Quaternion` : leurs composantes `float` dans l'ordre X, Y, Z, W ;
  - `ParticipantId` : 1 octet ; `string` : `ushort` longueur en octets puis UTF-8 (au plus 256 octets) ; tableau ou liste : `ushort` nombre puis éléments ;
  - `PayloadMessage` : `byte Kind`, `long Step`, `int Length`, puis les `Length` octets de la charge utile (au plus `PayloadMessage.MaxPayloadBytes`).
- Aucune quantification au plan 4 : les `float` voyagent entiers (la vérification des tours compare les états au bit près ; la quantification relève du plan 5).

## 2. API

- `static bool WireCodec.TryEncode(in <Message> m, Span<byte> destination, out int written)` : une surcharge par type de `IRaceMessageSink` (description, état, contact, événement, horloge) ; `TryEncode(in PayloadMessage m, ReadOnlySpan<byte> payload, Span<byte> destination, out int written)`.
- `static WireResult WireCodec.Decode(ReadOnlySpan<byte> frame, long deliverAtStep, IRaceMessageSink sink)` : décode une trame (sans signature : l'extrémité UDP la retire avant) et appelle la méthode du sink avec `DeliverAtStep = deliverAtStep`. `enum WireResult : byte { Ok = 0, Truncated = 1, UnknownKind = 2, BadValue = 3, TooLong = 4 }`. Une charge utile décodée est passée au sink comme vue sur la trame.
- `CarDescriptionMessage` : la description encode ses champs de la même manière ; si elle contient un type non listé au § 1, `Bloqué (information manquante : type …)`.
- `WireCodec.MaxFrameBytes` = 14 + 1 + 18 + `MaxPayloadBytes` + 16 (charge utile la plus grosse).
- Tailles à consigner dans les acquis (octets, hors signature) : état, contact, événement, horloge, description de la Porsche 992 GT3 Cup.

## 3. Poignée de main : version et empreintes

- `JoinRequest` passe de 32 octets à 162 octets plus l'identifiant : clé (16), jeton (16), `ushort ProtocolVersion`, `byte[32] SolverSignature`, `byte[32] StageSha256`, `byte[32] ConditionsSha256`, `byte[32] VehicleSha256`, puis `ushort` longueur + identifiant UTF-8 du véhicule. Le serveur garde l'ancienne taille de 32 octets pour `NetworkRig` sans empreintes (champs absents = non vérifiés) : un message de 32 octets reste accepté seulement si `RaceServer.RequireFingerprints` est faux (défaut faux ; vrai en UDP).
- `SolverSignature` = SHA-256 de `ReplayHeader.CurrentSolverVersion + "|" + PhysicsModelSignature` (UTF-8). `StageSha256` = `ReplayHash.OfFile(stage.json)` du circuit (même calcul que l'en-tête de replay). `ConditionsSha256` = SHA-256 de la météo de départ, de l'eau initiale et du niveau de gomme sérialisés par `ConditionsFingerprint.Compute(StageSetup stage, float rubberLevel)` (nouveau, dans `Race.Protocol` si ses types y sont visibles, sinon dans `Session` : champs dans l'ordre de déclaration, comme au § 1).
- Nouvelles raisons de refus : `JoinRefusal.BadVersion = 5` (version ou signature du solveur), `BadStage = 6`, `BadConditions = 7`, `UnknownVehicle = 8` (véhicule absent du contenu du serveur, ou `VehicleSha256` différent de `ReplayHash.OfFile(vehicle.json)` du serveur). Le serveur reçoit pour cela le dossier des véhicules à la composition (`RaceServer.UseContent(string vehiclesDirectory)`).
- Le refus est affiché par l'hôte du client (notification existante de l'hôte, texte : « Connexion refusée : version différente » / « circuit différent » / « conditions différentes » / « voiture inconnue du serveur » / « clé fausse » / « partie pleine » / « jeton refusé » / « exclu »).

## 4. Cas unitaires (`tests/RacingGame.Race.Tests/WireCodecTests.cs`)

- Aller-retour au bit près de chaque type, valeurs non triviales (les `float` sont copiés bit à bit, NaN et −0 compris) ; `DeliverAtStep` du message décodé = celui passé à `Decode`.
- Trame tronquée d'un octet → `Truncated` ; `WireKind` 99 → `UnknownKind` ; `bool` à 2 → `BadValue` ; charge utile de `MaxPayloadBytes + 1` → `TooLong` ; `TrackEffectsMessage` → `TryEncode` faux.
- 0 octet alloué par 10 000 allers-retours d'états (`GC.GetAllocatedBytesForCurrentThread`).
- Poignée de main (`JoinTests`) : version 2 → `BadVersion` ; empreinte du circuit modifiée d'un bit → `BadStage` ; conditions → `BadConditions` ; véhicule inconnu → `UnknownVehicle` ; requête de 32 octets refusée (`BadVersion`) quand `RequireFingerprints` est vrai.
