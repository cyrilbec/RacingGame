# Contrat — charge utile, classement sérialisé et piste du serveur

Octets en petit-boutiste (`BinaryPrimitives`). Aucune allocation après la composition. « Mode réseau » : voir `contexte.md`.

## 1. Messages à charge utile (`src/RacingGame.Race.Protocol/Payload.cs`)

```
public enum PayloadKind : byte { TrackJournals = 1, TrackCells = 2, Standings = 3, JoinRequest = 4, JoinAccepted = 5, JoinRefused = 6 }
public readonly record struct PayloadMessage(MessageHeader Header, PayloadKind Kind, long Step, int Length) : IRaceMessage;
public const int MaxPayloadBytes = 65_536;
```

- `IRaceConnection` gagne `void Post(in PayloadMessage message, ReadOnlySpan<byte> payload)` ; `IRaceMessageSink` gagne `void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload) { }`.
- Le transport **copie** les octets à l'envoi dans une arène préallouée par sens et destinataire (anneau d'octets de 8 Mio) ; le receveur lit une vue valable pendant l'appel seulement. Arène pleine ou `Length > MaxPayloadBytes` : `Dropped++`. Charge utile = canal fiable dans `SimulatedNetwork`.
- `InMemoryRaceLink`, `ReplayRaceConnection` et les décorateurs (`ClockedConnection`, connexions de test) transmettent ou ignorent sans erreur ; `ClockedConnection` décale `Step` comme `EmitStep`.
- `PayloadWriter` / `PayloadReader` : `ref struct` sur `Span<byte>`, `WriteByte/Int32/Int64/Single/Double`, `ReadX`, `Position`, débordement = exception (erreur de programmation, jamais dans un cas normal).

## 2. Classement sérialisé

- En mode réseau, `RaceDirector` poste `PayloadMessage(Standings)` (`StandingsTable` entière : en-tête puis `Count` entrées, champs dans l'ordre de déclaration) au lieu de `StandingsMessage` avec un créneau de pool.
- `RaceStatusTracker.OnPayload(Standings)` lit la table dans sa propre copie ; la suite (statut, HUD) est inchangée.
- Test : table de 32 entrées sérialisée puis relue, égale champ par champ ; taille fixe = `StandingsTable.SerializedBytes` (constante calculée et vérifiée par le test).

## 3. Piste du serveur (mode réseau)

- Le serveur compose sa propre piste à partir du circuit, comme `SessionComposer` : `new TrackRubberState(stage.Course.Road, initial, stage.RubberSettings)` et `stage.CreateWater()`. `AiWorld.World.ConfigureTrack(eau, gomme)` reçoit **cette** piste.
- Ordre d'un pas du serveur : `Drain` (journaux reçus des clients appliqués à la piste du serveur) → `water.Step(temps, dt)` si l'eau existe → monde des IA → directeur → états → effets → balayage des cellules (§ 5).
- Effets des IA : au vidage (`FlushSteps`), le lot est appliqué à la piste du serveur (même ordre que `TrackEffectsApplier.Apply` : eau puis gomme, voitures 0 à 30), puis **sérialisé** en `PayloadMessage(TrackJournals)` vers `Broadcast`, puis le créneau est rendu.

## 4. Journaux des clients

- En mode réseau, la session pose `TrackWaterState.JournalOnThisThread` et `TrackRubberState.JournalOnThisThread` sur ses propres journaux pendant le `Step` du joueur, puis rejoue aussitôt ces journaux sur sa piste locale (`ReplayJournal`, eau puis gomme) et les ajoute au lot sortant. L'eau continue d'avancer localement (`AdvancesTrackState` inchangé). Une re-simulation de rollback n'ajoute rien au lot.
- Tous les `FlushSteps` pas, le lot part en `PayloadMessage(TrackJournals)` vers le serveur, qui l'applique à sa piste puis le reposte en `Broadcast`. Un client ignore les journaux dont la voiture est la sienne.
- **Format `TrackJournals`** : `long FlushStep`, `byte CarCount`, puis par voiture `byte Car`, `int WaterVolumes` + volumes (`double`), `int WaterPasses` + passes (5 `float`), `int RubberEntries` + entrées (champs de `RubberDepositJournal.Entry` dans l'ordre de déclaration). Au-delà de `MaxPayloadBytes`, plusieurs messages de suite, même `FlushStep`.
- Côté client, `TrackJournals` reçus sont rejoués sur la piste locale par le même code que `TrackEffectsApplier` (lecture depuis la vue, sans allocation), et notifient `ITrackEffectsObserver`.

## 5. Cellules qui font foi

- Le serveur balaye `ceil(CellCount / Hz)` cellules **de gomme** par pas (balayage complet en une seconde), en tourniquet. Une cellule est envoyée si l'une de ses valeurs diffère de la dernière valeur envoyée de plus de `ε = 1e-4` (sur `Rubber`, `Marbles`, `Debris`). Une cellule touchée par un effet depuis moins de 0,5 s n'est pas envoyée (`ServerTrack.QuietSeconds`) ; chez le client, une cellule écrite par ses propres roues depuis moins de 0,6 s n'est pas écrasée (`SessionTrackSync`).
- **L'eau n'est pas balayée** (révision après mesure du prompt 02) : chaque client avance son eau lui-même et reçoit tous les journaux ; l'écrasement par une valeur du serveur vieille de la latence, alors que l'eau voisine continue de s'écouler, augmentait l'écart (99,9ᵉ centile 0,05 mm avec, 0,01 mm sans) et coûtait 287 ko/s par client. La couche eau de `TrackCells` reste dans le format : l'instantané de l'arrivée en cours de course (`contrat-participants.md`, § 3) l'envoie une fois.
- **Format `TrackCells`** : `long Step`, `byte Layers` (bit 0 gomme, bit 1 eau), `int Count`, puis par cellule `int Index`, et selon `Layers` 3 `float` gomme puis 1 `float` eau. Message envoyé dès qu'il est plein (`MaxPayloadBytes`) et en fin de pas s'il n'est pas vide ; au plus 16 messages par pas (le reste attend le pas suivant).
- Client : à la livraison, `WriteCells` sur la piste locale ; `ITrackEffectsObserver` notifié.

## 6. Scénario (`src/RacingGame.Harness/PisteReseauScenarios.cs`, test `tests/RacingGame.Reference.Tests/Multijoueur/PisteReseauTests.cs`)

- `NetworkRig` gagne `Wet` (pluie au niveau des scénarios météo existants) et `Rubber` (gomme activée) dans `NetworkRigSetup`.
- Sebring, `2024_porsche_992_gt3_r`, 2 humains, 4 IA, 1 000 Hz, `Reference`, pluie et gomme, 60 s vraies.
- Mesures : (a) sur le client A, somme de `Rubber` des cellules où seule la voiture de B est passée (relevé par le serveur) > 0 ; (b) gomme : 0,1 s après chaque livraison de `TrackCells`, sur les cellules envoyées situées à plus de 10 m de toute voiture (pas de dépôt frais) : écart max entre la cellule du client et celle du serveur au même instant vrai ; (b') eau : à la fin des 60 s, sur toute la grille d'eau, cellules à plus de 10 m de toute voiture et sans cellule plus profonde que `TrackDrainageMap.MaxCapacityMeters` (5 cm) à 2 cellules ou moins (voir ci-dessous) : 99,9ᵉ centile de l'écart client–serveur et nombre de cellules au-delà de 0,2 mm ; (c) octets de charge utile reçus par client et par seconde (relevé, sans seuil : la bande passante se règle au plan 4). Les mesures se calculent après le dernier pas, hors du relevé d'allocation.
- Critères : (a) vrai pour A et pour B ; (b) gomme ≤ `2·ε` ; (b') eau : 99,9ᵉ centile ≤ 0,05 mm et au plus 0,01 % des cellules comparées au-delà de 0,2 mm (mesuré à la révision : 0,010 et 0,012 mm, 12 et 25 cellules sur 1 013 952) ; aucun `Dropped` ; 0 octet alloué par pas après 5 s, serveur et clients.
- **Défaut préexistant exclu** (présent sur `main`, hors périmètre, signalé à l'utilisateur) : sous 50 mm/h à Sebring, des cellules d'accotement accumulent l'eau sans limite (35,8 m dès l'état initial `FromWeather`, 74,9 m à 60 s ; 12 517 cellules au-delà de 5 cm), en solo aussi. Elles et leurs voisines sont exclues de (b'), sans les corriger ici.
- Solo : `CourseConforme`, `Determinisme`, `HoteReference` sans régénération.
