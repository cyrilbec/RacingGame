# RacingGame.Race.Protocol

Messages de course, `IRaceConnection` et transport en mémoire (`InMemoryRaceLink`). Dépend de `Physics` seulement ; ni horloge, ni thread, ni entrée-sortie, aucune allocation après la construction.

| Type | Rôle |
| --- | --- |
| `ParticipantId` | Identifiant d'un participant : joueur 0, IA 1 à 31, `Server` 255, `Broadcast` 254. |
| `MessageHeader` | Émetteur, destinataire, pas d'émission, pas de livraison (rempli par le transport) et séquence par émetteur. |
| `CarDescriptionMessage`, `CarStateMessage`, `ContactMessage`, `TrackEffectsMessage`, `RaceEventMessage` | Messages blittables (`readonly record struct`). |
| `IRaceConnection`, `IRaceMessageSink`, `ILocalRaceServer` | Émission (`Post`), livraison (`Drain(step, sink)`) et pas du serveur local. |
| `InMemoryRaceLink` | Deux files FIFO préallouées (une par sens), livraison au pas `EmitStep + LatencySteps`, débordement compté dans `Dropped`. Un seul thread. |

Un message émis au pas s est livré au premier `Drain(step)` avec `step >= s + LatencySteps`, dans l'ordre d'émission.
