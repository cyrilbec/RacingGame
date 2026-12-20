# Contexte — multijoueur unifié, plan 3a : réseau simulé, horloge, prédiction et rollback

Source de la conception : [fiche de cadrage](../etudes/cadrage-multijoueur-unifie.md), statut « décidé (C) », sections « Rollback de la voiture du joueur », « Compléments de la revue d'architecture » (points 1 et 3), « Multijoueur en réseau » et « Découpage décidé » (plan 3). Mesures 4 et 5 : même fiche, section « Mesures préalables ». Plans précédents : [136](../archives/136-multijoueur-unifie/index.md) (connexion et IA locale) et [137](../archives/137-multijoueur-directeur/index.md) (directeur de course, branche `feature/multijoueur-directeur`).

## Branche empilée

Ce plan part de `feature/multijoueur-directeur` (plan 2), qui n'est pas fusionné dans `main`. L'utilisateur a demandé d'enchaîner les plans sans attendre ses essais en jeu. La revue compare à `feature/multijoueur-directeur`. Fusion dans l'ordre : plan 1, plan 2, puis ce plan.

## Décisions de découpage (2026-12-20)

- **Le plan 3 de la fiche est coupé en deux.** Il tient en plus de 10 prompts. Ce plan (3a) couvre les défauts du transport, le banc à deux clients, l'horloge, la prédiction, le rollback et les contacts entre humains. Le plan 3b couvrira la piste partagée par instantanés (copie de la piste propre au monde des IA), le mode en pipeline, l'arrivée en cours de course, la déconnexion et la reconnexion, le jeton de participant et les contrôles de vraisemblance. Le 3b s'écrit quand le 3a est fini. Écart à signaler à l'utilisateur.
- **Sans conditions réseau, rien ne change.** `NetworkConditions.None` est le défaut : le transport reste `InMemoryRaceLink`, la prédiction n'est pas branchée, le rollback ne se déclenche jamais (latence d'un pas). Les courses de référence, `Determinisme` et `hote-reference.txt` ne se régénèrent pas, sauf au prompt 07 pour le format 8 du replay, avec justification.
- **Latence « 100 ms ± 20 ms » = délai aller simple par sens.** C'est plus sévère que 100 ms d'aller-retour. Un contact entre deux humains traverse deux sens (client A → serveur → client B) : environ 200 ms. La profondeur maximale de rollback en tient compte (`Dmax` = 0,35 s).
- **Banc headless à deux clients dans le même processus.** Un serveur autonome (`RaceServer` avancé par le banc, sans session) et deux `PhysicsSession` clientes, reliés par le transport simulé, sur une horloge vraie en microsecondes que le banc fait avancer. Sans eau ni gomme : les effets de piste entre processus distincts relèvent du plan 3b (le pool d'effets est aujourd'hui partagé en mémoire).
- **La synchronisation d'horloge se vérifie sur le banc, sans physique.** Le branchement de la correction de cadence dans `RealtimePhysicsLoop.TimeScale` d'un vrai client distant arrive avec l'UDP (plan 4) ; ce plan livre l'estimateur, le régulateur et le décalage de pas.
- **Prédiction par les commandes.** Le message d'état porte déjà `CarControls` ; les IA le remplissent désormais (gaz, frein, embrayage, braquage des roues avant). Le prompt 04 compare trois modèles et retient le meilleur par une règle écrite, sans décision de l'utilisateur, sauf si aucun ne tient 0,5 m.
- **Rollback en un seul chemin.** Rollback immédiat et rollback étalé utilisent la même copie fantôme du solveur du joueur (`AdvancesTrackState` faux, effets de piste vers un journal jeté). L'immédiat la fait tourner dans le thread de simulation, l'étalé sur un thread de travail. La re-simulation lit l'état de piste courant et n'écrit pas dans la piste : c'est l'approximation documentée de la fiche (« figée pendant la fenêtre »).
- **Le chrono ne se rejoue pas.** Un passage de ligne ou de secteur pendant la fenêtre de rollback garde le pas de la course d'origine (écart au plus D pas). Écart documenté.
- **Essai en jeu possible dès ce plan.** Deux options du launcher (`session.netLatencyMs`, `session.netLossPercent`) font passer les IA locales par le transport simulé : on voit la prédiction et on pousse des IA « distantes ». Le rollback entre deux humains ne s'essaie qu'en réseau (plan 4).

## Critère de sortie du plan (repris de la fiche, « Réussi si », réseau sur transport en mémoire)

- Conditions de référence : 100 ms ± 20 ms par sens, 2 % de pertes, états à 60 Hz.
- Position des voitures distantes hors contact : écart affiché/réel sous 0,5 m à Sebring (GT3, tour d'IA), prédiction et lissage compris.
- Contacts entre deux humains : variation de vitesse et impulsion à ±20 % du contact symétrique, rollback compris ; somme des impulsions sur la paire nulle à 1e-6 N·s ; aucune impulsion appliquée deux fois.
- Horloge : dérive de ±200 ppm sur 30 min, erreur de pas d'au plus 8 pas après 10 s (seuil revu le 2026-12-20, voir le contrat du transport), correction de cadence dans ±0,5 %, aucun pas sauté.
- Rollback : résultat identique au bit près à l'impulsion appliquée à l'heure (piste sèche, sans gomme), en immédiat comme en étalé ; banc à 1 000 et 2 000 Hz sans `AVERT` pendant des rollbacks répétés ; variation de couple due à la correction sous 10 % du couple de référence par tranche de 10 ms.
- Solo sans conditions réseau identique au bit près au plan 2.
- **Essai en jeu** : Sebring, Porsche 992 GT3 Cup, 8 IA, `session.netLatencyMs` = 100 et `session.netLossPercent` = 2 : les IA roulent sans saut ni saccade visibles, on les pousse par l'arrière et sur le côté sans rebond ni téléportation.

## Pré-mortem propre au plan

| Cause | Contre-mesure |
|---|---|
| Le solo change de bits (nouveau transport, prédiction, historique du joueur). | Rien de nouveau n'est composé avec `NetworkConditions.None` ; `CourseConforme`, `Determinisme`, `HoteReference` sans régénération jusqu'au prompt 07. |
| Le transport simulé n'est pas reproductible. | Aléa `DeterministicRandom` semé, horloge injectée ; test « même graine, même trace de livraison ». |
| Les messages fiables arrivent dans le désordre ou se perdent. | Canal fiable ordonné par destination, perte modélisée par une retransmission ; tests dédiés. |
| La prédiction dépasse 0,5 m en sortie de virage ou après deux pertes. | Trois modèles comparés sur un tour complet de Sebring ; règle de choix écrite ; `Bloqué` avec les chiffres si aucun ne tient. |
| La re-simulation diverge du résultat à l'heure. | Scénario d'égalité au bit près, piste sèche sans gomme, D = 3 (immédiat) et D = 200 (étalé). |
| Le thread du rollback fait attendre la simulation ou alloue. | Le thread de simulation ne fait que publier un travail et lire un compteur (`Volatile`) ; `Allocations` ; banc sans `AVERT`. |
| Le volant donne un à-coup à la bascule. | Rampe du couple de correction bornée à 10 % du couple de référence par 10 ms ; mesurée dans le banc. |
| La voiture saute à l'écran à la bascule. | Décalage de pose visuel décroissant (τ = 0,1 s), jamais appliqué à la physique ni au replay. |
| Un contact entre humains est appliqué deux fois (provisoire et définitif). | Le définitif remplace le provisoire par rollback ; compteur par paire et par pas ; somme des impulsions à 1e-6 N·s. |
| Le replay hybride ne re-simule plus au bit près après un rollback. | Format 8 : section des corrections (état du solveur après bascule) ; scénario de re-simulation avec rollbacks. |
| La correction de cadence fait des sauts de pas. | Aucun saut après la synchronisation initiale ; le régulateur ne change que la cadence, borné à ±0,5 %. |
