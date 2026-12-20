# Chantier « multijoueur unifié, plan 3a : réseau simulé, horloge, prédiction et rollback » — index

Orchestrateur : Haiku, thinking low

Objectif : le comportement réseau construit et vérifié sans réseau. Le transport en mémoire simule la latence, la gigue et les pertes. Un banc fait tourner un serveur et deux clients. On y ajoute la synchronisation d'horloge, la prédiction des voitures distantes par leurs commandes, le rollback de la voiture du joueur avec lissage de la pose et du couple, et les contacts entre deux humains. Le solo sans conditions réseau reste identique au bit près ([cadrage](../../etudes/cadrage-multijoueur-unifie.md), [contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 138-multijoueur-reseau-simule

## Règles communes

- Branche `feature/multijoueur-reseau-simule`, empilée sur `feature/multijoueur-directeur` (plan 2, non fusionné) : la revue compare à cette branche.
- Avec `NetworkConditions.None` (défaut), le solo est identique au bit près : `CourseConforme`, `Determinisme` et `HoteReference` passent sans régénération (seule exception : le format 8 du replay au prompt 07, justifiée).
- Aucune allocation ni verrou dans le pas ; le thread de simulation n'attend jamais le thread du rollback ; aléa semé (`DeterministicRandom`), aucune horloge murale (RG2009).
- Les tests et scénarios des contrats sont intouchables : un écart est un `Bloqué (échec : …)`.
- Validation : à chaque prompt, ses tests avec `-Only` puis `-Palier unit,architecture`. Paliers entiers `reference`, `e2e` et bancs à la finalisation.

## Contrats figés

- [contrat-transport.md](contrat-transport.md) : conditions réseau, transport simulé, serveur autonome, banc à deux clients, horloge.
- [contrat-prediction.md](contrat-prediction.md) : commandes publiées, prédicteur, correction lissée, options du réseau simulé en jeu.
- [contrat-rollback.md](contrat-rollback.md) : historique, corrections, copie fantôme, immédiat et étalé, au présent, lissage, replay format 8, banc.
- [contrat-contacts.md](contrat-contacts.md) : résolveur entre humains, provisoires, accusé, conservation.

## Acquis
- Prompt 01 : `SimulatedNetwork` prend `int rateHz` (et non `SimulationRate`, dans `Session`) ; les suivants passent `rate.FrequencyHz`.
- Prompt 01 : un tas par sens émetteur vers destinataire ; seul état global, la séquence d'émission (ordre à égalité d'échéance).
- Prompt 01 : `Drain` fusionne les sens entrants par `(deliver, séquence)` ; en `Bypass`, détection d'états périmés désactivée.
- Prompt 03 : `ClockSync` au § 5 révisé ; pings à Hz/10, moyenne des 4 plus petits rtt, synchronisation après 20 Pong ; `ClockedConnection` décale les pas, branché dans `NetworkRig`.
- Prompt 03 : erreur d'horloge max mesurée 5 pas (seuil 8) à ±200 ppm sur 30 min.
- Prompt 02 : en mode distant, la session se présente à chaque Reset ; le serveur ne relaie un humain que s'il s'est présenté (solo sans message en plus).
- Prompt 02 : `NetworkRig` prend un StageId (`oval` synthétique ou circuit) ; terrain plat lève NotSupported jusqu'au prompt 08 ; `StepOffset = 0`, à brancher au prompt 03.
- Prompt 04 : prédiction max à Sebring (150 s, `Reference`) : M0 0,424 m, M1 0,247 m, M2 0,276 m ; M1 retenu, 0 saut ; sans réseau, bits inchangés (commit ed738a70).
- Prompt 04 : options `session.netLatencyMs` et `session.netLossPercent` jusqu'à `SessionStart` puis `RaceCompositionContext.Network` ; correction lissée `Δp ← affichée_avant − prédite_après` (contrat corrigé).
- Prompt 05 : `PlayerRollback` range les corrections par profondeur (immédiat si D ≤ 4 à 1 000 Hz ou 3 au-delà, sinon étalement de 10 pas au présent) ; historique réécrit sur la ligne corrigée.
- Prompt 05 : `_tireAirC` et `_tireRoadC` hors de l'état du solveur : copie fantôme reçoit la météo des pneus toutes les 64 ticks ; D de 5 à 350 va au présent en attendant le prompt 06.
- Prompt 06 : thread « Rollback shadow » sans verrou (génération, Dekker) ; le thread fait le pas s dès que `s ≤ RecordedStep` ; travail nouveau seulement si le thread a accusé le repos, sinon présent.
- Prompt 06 : k mesuré à D = 200 : 8 pas à 1 000 Hz, 15 à 2 000 Hz ; 0 octet alloué sur le thread de simulation ; entrées RG2009 `RollbackWorker`, `RollbackPacer`.
- Prompt 07 : `PresentationSmoother` (pose e^{-dt/0,1}, couple en rampe 10·12 N·m/s, `T_off` assigné à la bascule) ; replay format 8 avec section Corrections.
- Prompt 07 : banc `RollbackBench` à 8 IA, 30 s : k moyen 16,7 (1 000 Hz) et 65,3 (2 000 Hz), 0 octet alloué ; AVERT p99 du retard 1,3 à 1,6 ms à 1 000 Hz (0,7 ms sans correction), à reconfirmer au repos au prompt 10.
- Prompt 08 : fantôme d'un humain en vol tourne depuis l'impulsion, lacet amorti à 0,1 s, vitesse latérale à 0,45 s ; fenêtre provisoire/définitif 0,05 s (contrat : 0,1 s) ; impulsion en vol expire à c + 1 + 8 pas.
- Prompt 08 : contacts à 1 000 Hz, Reference : choc arrière ΔV A +12,4 %, ΔV B −17,3 %, impulsion A −13,6 % ; latéral +6,8 %, +3,7 %, −6,7 % ; marge mince sur ΔV B arrière, sensible au modèle du fantôme ; un rollback AtPresent (21) sur le latéral non résolu.
- Prompt 09 : `Bypass = true` de `SimulatedNetwork` oublie ordre des fiables, cadence des états et pas livrés ; `PingIntervalSteps` au moins 1.
- Prompt 09 : à traiter plus tard : `ToArray()` par bascule avec enregistreur attaché, boucles de 32 entrées par pas en solo, `InFlightCapacity` à 512 par corps distant.

## Prompts

- [Prompt 01 — Transport simulé : latence, gigue, pertes](prompt-01.md) — Fait
- [Prompt 02 — Serveur autonome et banc à deux clients](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Horloge : synchronisation et correction de cadence](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Prédiction des voitures distantes et réseau simulé en jeu](prompt-04.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 05 — Historique du joueur et rollback immédiat](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Rollback étalé sur un thread de travail](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Lissage de la pose et du couple, replay format 8, banc](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 08 — Contacts entre deux humains](prompt-08.md) — Fait — dépend de 03, 07
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09 — essai en jeu à faire

## Critère de sortie

Repris de [contexte.md](contexte.md), « Critère de sortie du plan » : solo sans conditions réseau identique au bit près ; prédiction sous 0,5 m à Sebring en conditions de référence ; horloge à 8 pas au plus sous ±200 ppm ; rollback identique au bit près à l'impulsion à l'heure ; contacts entre humains à ±20 % ; banc sans `AVERT` pendant les rollbacks ; essai en jeu des IA en réseau simulé à 100 ms et 2 %.
