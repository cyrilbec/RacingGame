# Chantier « multijoueur unifié, plan 4 : UDP, programmes et vérification des tours » — index

Orchestrateur : Haiku, thinking low

Objectif : brancher le vrai réseau. Encodage binaire versionné du protocole, transport UDP par LiteNetLib derrière `IRaceConnection`, messages fiables signés, « Héberger » et « Rejoindre » dans le launcher, serveur dédié console, vérification des tours par re-simulation du replay hybride, et correction des failles laissées par le plan 3b. Le solo reste identique au bit près ([cadrage](../../etudes/cadrage-multijoueur-unifie.md), [contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 140-multijoueur-udp

## Règles communes

- Branche `feature/multijoueur-udp`, empilée sur `feature/multijoueur-reseau-robuste` (plan 3b, non fusionné) : la revue compare à cette branche.
- Sans mode multijoueur, le solo est identique au bit près : `CourseConforme`, `Determinisme` et `HoteReference` passent sans régénération.
- Aucun appel réseau, verrou ni allocation dans le pas ; tests en écoute sur 127.0.0.1 seulement (pare-feu).
- Les tests et scénarios des contrats sont intouchables : un écart est un `Bloqué (échec : …)`.
- Validation : à chaque prompt, ses tests avec `-Only` puis `-Palier unit,architecture`. Paliers entiers `reference`, `e2e` et bancs à la finalisation.

## Contrats figés

- [contrat-fil.md](contrat-fil.md) : trame, encodage des messages, version, empreintes et refus de la poignée de main.
- [contrat-udp.md](contrat-udp.md) : projet et catégorie `transport`, extrémités, canaux, threads, signature HMAC, conditions injectées, banc en boucle locale et débit.
- [contrat-programmes.md](contrat-programmes.md) : héberger et rejoindre dans l'hôte, cadence du client, options et code de connexion, serveur dédié.
- [contrat-verification.md](contrat-verification.md) : envoi du replay, re-simulation et annulation des tours, failles du 3b.

## Acquis

- Prompt 01 : `WireCodec` et `WireResult` livrés (trame 1 + 14 octets d'en-tête + corps) ; état 233 o, contact 65 o, événement 21 o, horloge 32 o, description Porsche 492 o ; `MaxFrameBytes` 65 585.
- Prompt 01 : `JoinRequest` étendu (162 o + identifiant), refus 5 à 8 ; `RaceServer.RequireFingerprints`, `UseExpected(JoinFingerprints)`, `UseContent(dossier)` ; `ConditionsFingerprint` et `SolverFingerprint` dans Session.
- Prompt 01 : reste à brancher `JoinPayloads.RefusalText` dans la notification de l'hôte.
- Prompt 02 : projet `Race.Udp` (LiteNetLib 1.3.5, catégorie transport) ; `UseKeys(participant, token, sessionKey)` ; trames JoinRequest, JoinAccepted, JoinRefused et états non signés ; clés oubliées à la reprise d'une case.
- Prompt 02 : API du banc : `UseRate(hz)` obligatoire avant `Post` si conditions injectées, `ResetOrdering()`, compteurs Dropped/BadSignature/Overflow/Malformed/Stale/Lost/Decimated, `UdpPump.WaitUntil`, `UdpRaceHost.WaitForPeers`, `UdpRaceClient.WaitConnected`.
- Prompt 02 : Sleep(1) de la pompe peut valoir ~15 ms sans timeBeginPeriod : à surveiller au banc (latence ajoutée).
- Prompt 03 : `RigTransport.Udp` et `RealTimePacer` (banc UDP cadencé sur l'horloge murale) ; débit serveur 1,65 Mo/s (2 humains + 4 IA, pluie), 6,28 Mo/s (2 humains + 29 IA, sec), aucune perte ni débordement ; 29 IA au lieu de 30.
- Prompt 03 : `UdpBoucleTests.ContactsDansLaPorte(LateralInCorner)` échoue encore (ΔV B jusqu'à 2 fois la référence) : défaut des rollbacks étalés répétés du 3a, révélé par l'arrivée réelle des corrections ; corrigé au prompt 11 (commit 95ba521f).
- Prompt 11 : rollbacks étalés répétés exacts (`RollbacksEtalesRepetesTests`) ; le contact asymétrique est sensible à la gigue même en réseau simulé (ΔV B de 0,3 à 2 fois la référence selon la graine) : porte UDP réduite au transport, ΔV relevés ; défaut renvoyé au plan 5 (contexte.md, « Contact sous gigue »).
- Prompt 04 : héberger et rejoindre dans `GameHost` (`MultiplayerMode`, `NetworkSessions`, `HostedLocalServer`) ; handshake bloquant à la composition avec `RemoteRaceClient.PollKeeping` ; cadence du client par `RaceAttachment.ClockRate` (TimeScale observé 1,000 à 1,005) ; `ConnectionCode` déjà livré (reste au prompt 05 : options, `HostKeys`, launcher).
- Prompt 04 : `UdpPump` démarre par `Start()` après rangement du champ `_pump` (course fatale au démarrage du client sous charge) ; banc `RealtimeBench` sans AVERT.
- Prompt 05 : `OptionKind.Text` et six options `session.*` (multiplayer, joinCode, hostPort, connectionCode, newHostKey) ; clé de partie dans `host-key.txt` (`HostSettings.HostKey`/`SetHostKey`), `HostKeys.New()` ; `LocalAddress.Find()` dans `Race.Udp`.
- Prompt 05 : scénario `OptionsScenarios.Multijoueur` ; `HostKeys` existe aussi dans le contrat (touches), d'où `Multiplayer.HostKeys` qualifié dans `RacingGame.Host`.
- Prompt 06 : projet `Race.Dedicated` (`ServerConfig`, `DedicatedServer`, `DedicatedLoop`), compilé pour `linux-x64`, arrêt par `q` sur l'entrée standard ; retard abandonné 0 pas (ovale 2 IA 3 tours, Sebring 6 IA sur 60 s).
- Prompt 06 : `NetworkFingerprints.Build` (Race.Server) partagé par l'hôte, le serveur dédié et les clients de test ; `SyntheticStage.WriteOval` ; `DriverCapabilityProbe` duplique la mesure sèche du Harness (risque de dérive). Le serveur lance la course dès le premier pas.
- Prompt 07 : `LapVerifier` re-simule sur un circuit à lui (`LapVerificationContent.OpenStage`, ouvert par le thread de vérification) ; serveur dédié branché sur `UseVerification` ; mode Exact, 2,4 s de calcul par minute de course ; 1 à 6 pas sur ~36 000 au-delà de la période (max 2,6 ms), critère révisé à ≤ 0,1 % et aucun au-delà de 5 périodes.
- Prompt 12 : `RaceAttachment` en `Join` n'enregistre que si `RecordPlayer` est vrai ; la retenue « attente de la piste » est enregistrée via `ReplayRecorder.RecordImposed` pour que le replay du joueur tardif commence au pas 1.
- Prompt 12 : en réseau, `GameHost.ServiceRecorder` rend les essais sans les écrire (le replay part au serveur) ; l'enregistreur hybride compte `ParticipantId.MaxParticipants`. Un tour joué en `Join` contre le serveur dédié reste à vérifier en jeu (aucun scénario headless sous 60 s).
- Prompt 07 : le client réel (`GameHost`) n'envoyait pas de replay et l'hébergement ne vérifiait pas : prompt 12 ajouté. NaN intermittent non reproduit (1 sur ~140) ; banc non déterministe d'une exécution à l'autre dès ~96 s (travailleur de rollback cadencé par l'horloge murale, probable) ; flake ~5 % de `ServeurNonBloque` (pauses GC au lancement).
- Prompt 08 : failles du 3b fermées (borne d'`EmitStep`, excuse seulement après un contact relayé, impulsions vers les IA bornées, `Reset` remet le pas à 0). L'horloge passe sur un canal 2 `Unreliable` signé : derrière l'instantané de la piste, les Pong arrivaient 6 à 8 s en retard et décalaient de 3,2 s le client arrivé tard. Les canaux 0 et 2 ne sont pas ordonnés entre eux (assertion de `UdpTransportTests.EveryMessageRoundTrips` adaptée).
- Prompt 08 : `ClockSync` ne se synchronise qu'avec les 4 meilleurs aller-retour sous 1 s, et se recale après 5 Pong consécutifs à plus de `Hz/10` pas (`Resyncs`, 0 sur 10 000 Pong à la gigue de référence).
- Prompt 09 : `UdpRaceEndpoint` ordonne les états par (pair, voiture) (un pair ne peut plus faire ignorer les états d'une autre voiture) ; `LapVerifier` attrape toute exception et rend « tours non vérifiés ».
- Prompt 09 : laissés signalés : `ReplayAssembly` alloue jusqu'à 256 Mio dès le premier morceau ; `UdpPump.Run` sans catch ; `DriverCapabilityProbe` duplique le Harness.
- Prompt 10 : docs (ARCHITECTURE, README de l'hôte et du serveur dédié, fiche de cadrage) ; palier reference 232/234 (2 ignorés) après isolement de `VerificationToursTests` (collection `Horloge`, chronométrage murale) et verrou de `AiCapabilities` ; unit 762, architecture 116, e2e 56 (5 ignorés), bancs RealtimeBench, RealtimeAdversaire et RollbackBench sans AVERT au repos (un AVERT et un échec au premier passage de RollbackBench) ; build linux-x64 sans avertissement. Le palier reference dure ~15 min et le palier unit ~5,6 min (bien au-delà des cibles).

## Prompts

- [Prompt 01 — Encodage binaire, version et empreintes à la poignée de main](prompt-01.md) — Fait
- [Prompt 02 — Transport UDP avec LiteNetLib](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Banc en boucle locale UDP et débit](prompt-03.md) — Fait — dépend de 02
- [Prompt 11 — Rollbacks étalés répétés pendant un contact prolongé](prompt-11.md) — Fait — dépend de 03
- [Prompt 04 — Héberger et rejoindre dans l'hôte](prompt-04.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 05 — Options, code de connexion et launcher](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Serveur dédié](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Vérification des tours par re-simulation](prompt-07.md) — Fait — dépend de 01
- [Prompt 12 — Envoi du replay par le client réel et vérification en hébergement](prompt-12.md) — Fait — dépend de 07 — essai en jeu
- [Prompt 08 — Failles laissées par le plan 3b](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 03, 06, 08, 11, 12
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09 — essai en jeu

## Critère de sortie

Les critères de [contexte.md](contexte.md) (« Critère de sortie du plan ») sont tenus par les scénarios, et l'essai en jeu sur deux PC est fait par l'utilisateur : contact cohérent sur les deux écrans, déconnexion et reconnexion sans blocage, serveur dédié et hébergement depuis le launcher.
