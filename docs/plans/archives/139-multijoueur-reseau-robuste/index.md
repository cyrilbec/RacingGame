# Chantier « multijoueur unifié, plan 3b : piste partagée, pipeline, arrivée, reconnexion et contrôles » — index

Orchestrateur : Haiku, thinking low

Objectif : la fin de la logique du multijoueur sans réseau. En mode réseau, le serveur a sa propre piste et fait foi, et les effets de piste et le classement voyagent sérialisés. On ajoute aussi le mode en pipeline du monde des IA, la poignée de main avec clé de partie et jeton, l'arrivée en cours de course, la déconnexion et la reconnexion, et les contrôles de vraisemblance. Le solo reste identique au bit près ([cadrage](../../etudes/cadrage-multijoueur-unifie.md), [contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 139-multijoueur-reseau-robuste

## Règles communes

- Branche `feature/multijoueur-reseau-robuste`, empilée sur `feature/multijoueur-reseau-simule` (plan 3a, non fusionné) : la revue compare à cette branche.
- Hors mode réseau (conditions `None`, sans pipeline), le solo est identique au bit près : `CourseConforme`, `Determinisme` et `HoteReference` passent sans régénération.
- Aucune allocation ni verrou dans le pas ; files à un producteur et un consommateur ; aléa semé hors `RandomSessionSecrets` (RG2009).
- Les tests et scénarios des contrats sont intouchables : un écart est un `Bloqué (échec : …)`.
- Validation : à chaque prompt, ses tests avec `-Only` puis `-Palier unit,architecture`. Paliers entiers `reference`, `e2e` et bancs à la finalisation.

## Contrats figés

- [contrat-piste.md](contrat-piste.md) : charges utiles, classement sérialisé, piste du serveur, journaux des clients, cellules qui font foi.
- [contrat-pipeline.md](contrat-pipeline.md) : option, files sans verrou, ordonnancement, scénario d'égalité, banc.
- [contrat-participants.md](contrat-participants.md) : adresses, clé et jeton, poignée de main (HMAC conçu), arrivée, déconnexion, reconnexion, vraisemblance.

## Acquis

- Prompt 01 : `IRaceConnection.Post(in PayloadMessage, ReadOnlySpan<byte>)` et `IRaceMessageSink.OnPayload` existent. `PayloadArena` rend les emplacements dans n'importe quel ordre, `PayloadMessage.MaxPayloadBytes` = 65 536, arène par défaut 8 Mio allouée à la première charge utile.
- Prompt 01 : `RaceDirector.SerializeStandings` est posé par `ComposeDirector` (réseau) et par `NetworkRig`. `StandingsTable.SerializedBytes` = 854 (22 octets d'en-tête + 32 × 26). `NetworkRigSetup.RaceLaps` et `DeuxClientsScenarios.EnCourse` servent de banc de classement.
- Prompt 02 : `ServerTrack.Sweep` ne balaye que la gomme (eau avancée par chaque client, couche eau de `TrackCells` gardée pour l'instantané du prompt 05) ; (b') mesuré sur toute la grille après le dernier pas (`Result.WaterP999Meters/WaterOver02/WaterChecked`), diagnostic retiré.
- Prompt 02 : bande passante par client 745 ko/s dont 98 % de journaux (730 ko/s) : à régler au plan 4.
- Prompt 03 : `session.aiPipeline` (ignorée sans adversaire) compose le mode réseau sans conditions : `InMemoryRaceLink` SPSC (`threadSafe`), latence d'au moins 2 lots, `PipelinedLocalServer` (thread « AI pipeline »). Référence synchrone : `SeparateLocalServer` (`RaceCompositionContext.SeparateServer`). Les deux ont `World` nul : pas de sillage, vent, barrières de pneus ni faune côté IA ; `ILocalCarServer.WaitIdle()` appelé avant `Reset` et `Republish`.
- Prompt 03 : avec conditions non nulles, `AiPipeline` reste sans effet (`SimulatedNetwork` non rendu SPSC) ; le contrat §1 « sinon SimulatedNetwork avec la même propriété » reste à faire. Coût par lot 31 IA : 1 000 Hz, 638-742 µs synchrone contre 496-553 µs pipeline ; 99e centile du pipeline au-delà de la période (AVERT, aussi en synchrone).
- Prompt 04 : le transport écrit `Header.From` (adresse 128 à 135, `JoinPayloads.Address`) pour les seuls clients ; le serveur relaie avec `From` = participant. `Connect(adresse, horloge, randomStream)` : `randomStream` (participant attendu) garde les flux de perte et gigue identiques à ceux d'avant, sinon `ContactReseau` change. `RaceServer.UseSessionSecrets(ISessionSecrets)` exige la poignée de main (sans elle : solo, liaison mémoire et `LocalRaceComposer` inchangés) ; `ServeHandshakes()` et `RemoteRaceClient.Begin()/Poll()` la terminent avant `Reset`.
- Prompt 04 : `RemoteRaceClient` (Race.Protocol) expose `Local` = participant attendu (la session le lit à la construction) et refuse une acceptation d'un autre ; il retient les messages de la session jusqu'à l'acceptation. Reprise par jeton déjà liée (`Resumed`, rebind de l'adresse) ; `Excluded` et `Left` restent aux prompts 06 et 07.
- Prompt 05 : `NetworkRig.AddClient` fait la poignée de main par le réseau simulé ; `PhysicsSession.AwaitTrackSnapshot()`/`TrackSynced` tiennent la voiture à l'arrêt jusqu'au dernier morceau. Le serveur diffuse `RaceEventKind.Ghosted` et ignore les contacts avec une voiture dans sa fenêtre sans contact. `ServerTrack.SendSnapshot` envoie gomme puis eau, budget partagé de 16 messages par pas avec le balayage ; le directeur prend `Join(late: true)`.
- Prompt 05 : écarts : scénario « Arrivée » et `ParticipantsTests` écrits d'après le contrat §6 (absents avant) ; Sebring sous la pluie ajoute ~60 s au palier reference ; l'instantané n'est envoyé que si le serveur a avancé (`_step > 0`). `HoteReference` non vérifié par le sous-agent (0 test exécuté).
- Prompt 06 : `RaceServer` déclare un humain parti après 3 s sans message accepté ; diffuse `Left` (Value 0 délai, 1 exclusion), appelle `Director.Remove`, délie l'adresse et garde progression et jeton. Un jeton rejoué appelle `Resume` (`Director.Restore`, `Ghosted` de 5 s, instantané de piste). `RaceTracker` retiré ignoré par drapeaux, règles et décompte de fin (drapeau dans `RaceTracker`/`RaceDirector.IsRemoved`, pas dans `StandingsEntry` : `SerializedBytes` figé à 854).
- Prompt 06 : `ClockSync.Reset` et `ClockedConnection.Restart` nécessaires au `Reset` de session. Banc : `SimulatedNetwork.Disconnect`, `NetworkRig.AddClient(previousToken)`, `RigClient.Disconnect()/Reconnect()`. Contrôles : `ParticipantsTests` 8/8, `JoinTests` 13/13, `RaceFlagTests` 8/8, unit,architecture verts ; `CourseConforme`, `Determinisme`, `HoteReference` non lancés.
- Prompt 07 : `Plausibility` (Race.Server) : une violation par état d'humain ; avertissement au 3e en 10 s (+5 000 ms en course), exclusion au 10e (`Depart(id,1)`, jeton `Excluded`). Excuses 1 s après `Restart` et 0,5 s après un contact. `RaceDirector.Verify`/`VoidLap` annulent un tour sans les trois tiers ou avec téléportation, pour les seuls participants vérifiés.
- Prompt 07 : scénario « Vraisemblance » : A 0 violation, B exclu à 47 s, 0 tour compté, jeton refusé. `-Only Plausibility` 13/13, `Participants` 10/10, `CourseTroisTours` 5/5 ; `CourseConforme`, `Determinisme`, `HoteReference` non lancés. Un échec unit « contrôles : profils … ReadOnly » (Host.Tests, hors périmètre) passe seul : à vérifier en finalisation.
- Prompt 08 : revue : `TrackJournalReader.Inspect` filtre les journaux d'un client (voiture = participant lié, bornes, valeurs finies) ; `RaceServer.MalformedPayloads` et `Spoofed` comptent les rejets. Failles laissées au plan 4 : `EmitStep` choisi par le client contourne la vraisemblance ; excuse de contact sans preuve ; impulsions vers IA non bornées ; `TrackCells` garde une couche par message (écart § 5) ; `_step` non remis à 0 au `Reset`.
- Prompt 01 : en course, le banc a un one-shot de 128 octets sur le client 2 à 9,04 s, préexistant et non lié aux charges utiles. À surveiller si un prompt suivant impose 0 octet en course.

## Prompts

- [Prompt 01 — Messages à charge utile et classement sérialisé](prompt-01.md) — Fait
- [Prompt 02 — Piste du serveur, journaux des clients et cellules qui font foi](prompt-02.md) — Fait
- [Prompt 03 — Mode en pipeline du monde des IA](prompt-03.md) — Fait
- [Prompt 04 — Poignée de main, clé de partie et jeton](prompt-04.md) — Fait
- [Prompt 05 — Arrivée en cours de course](prompt-05.md) — Fait
- [Prompt 06 — Déconnexion et reconnexion](prompt-06.md) — Fait
- [Prompt 07 — Contrôles de vraisemblance](prompt-07.md) — Fait
- [Prompt 08 — Revue](prompt-08.md) — Fait
- [Prompt 09 — Finalisation](prompt-09.md) — À faire — dépend de 08 — essai en jeu

## Critère de sortie

Repris de [contexte.md](contexte.md), « Critère de sortie du plan » : solo identique au bit près ; piste partagée sous les seuils ; pipeline identique au bit près au synchrone séparé ; clé fausse refusée, usurpation ignorée ; arrivée, déconnexion et reconnexion sans blocage ; tricheur exclu, honnête sans alerte ; essai en jeu sous la pluie et avec le pipeline.
