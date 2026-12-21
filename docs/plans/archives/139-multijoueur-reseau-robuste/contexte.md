# Contexte — multijoueur unifié, plan 3b : piste partagée, pipeline, arrivée, reconnexion et contrôles

Source de la conception : [fiche de cadrage](../../etudes/cadrage-multijoueur-unifie.md), statut « décidé (C) », sections « Variante en pipeline », « Compléments, point 4 » (jeton de session), « Multijoueur en réseau » (architecture, état de piste, robustesse) et « Découpage décidé » (plan 3). Plan 3a : [138](../archives/138-multijoueur-reseau-simule/index.md) (acquis et écarts dans son index : fenêtre des contacts de 0,05 s, fantôme amorti en vol aussi pour les IA, `SimulatedNetwork` à `int rateHz`) ; plans 1 et 2 : [136](../archives/136-multijoueur-unifie/index.md), [137](../archives/137-multijoueur-directeur/index.md).

## Branche empilée

Ce plan part de `feature/multijoueur-reseau-simule` (plan 3a), non fusionné. La revue compare à cette branche. Fusion dans l'ordre : plans 1, 2, 3a, puis ce plan.

## Décisions de découpage (2026-12-20)

- **Seconde moitié du plan 3 de la fiche** (le découpage en 3a et 3b est expliqué dans le contexte du plan 138). Après ce plan, toute la logique du multijoueur existe sans réseau ; le plan 4 branche l'UDP.
- **« Mode réseau »** = `RaceCompositionContext.Network` différent de `None`, ou mode en pipeline demandé. Dans ce mode seulement :
  - le serveur a **sa propre piste** (gomme et eau), avance l'eau lui-même et fait foi ;
  - les effets de piste et le classement voyagent **sérialisés** dans des messages à charge utile, jamais par un pool en mémoire partagée.
  Hors de ce mode (solo par défaut), rien ne change au bit près.
- **Piste partagée** : journaux des voitures relayés (gomme et eau, tous les quarts de seconde, comme aujourd'hui), plus des **cellules de gomme qui font foi** envoyées par le serveur, balayées sur une seconde. Le client écrase ses cellules de gomme par celles du serveur. Approximation assumée : pendant au plus une seconde, un client peut perdre sur une cellule ses propres dépôts les plus récents (le serveur les intègre au balayage suivant). **L'eau n'est pas balayée** (révision après la mesure du prompt 02, `contrat-piste.md` § 5) : chaque client l'avance lui-même avec tous les journaux, ce qui concorde mieux avec le serveur que l'écrasement par des valeurs vieilles de la latence.
- **Défaut préexistant signalé, hors périmètre** : à Sebring sous 50 mm/h, des cellules d'accotement accumulent l'eau sans limite, jusqu'à 75 m en 60 s, en solo aussi. Le scénario les exclut ; leur correction relève d'un plan du modèle d'eau.
- **Bande passante à reprendre au plan 4** : au prompt 02, les journaux relayés pèsent environ 730 ko/s par client (2 humains, 4 IA, pluie et gomme), loin du budget de 1 Mbit/s ; le plan 4 doit les compacter.
- **Pipeline** : exige une latence de 2 lots (le monde des IA calcule le pas N pendant que le joueur calcule N + 1) et des files sans verrou à un producteur et un consommateur. Désactivé par défaut (`session.aiPipeline`) ; le banc compare les deux modes ; la mise en service par défaut n'est pas décidée ici. Critère : identique au bit près au mode synchrone séparé à latence 2.
- **Clé de partie et jeton** : mis en œuvre en mémoire (poignée de main, refus d'une clé fausse, liaison connexion–participant, reconnexion par jeton). La signature HMAC des messages fiables est seulement **conçue** ici (contrat), et codée au plan 4 avec l'UDP.
- **Le transport fait foi sur l'émetteur** : `SimulatedNetwork` écrase `Header.From` par l'adresse de la connexion ; le serveur ignore un message qui prétend venir d'un autre participant.
- **Arrivée en cours de course** : instantané complet (voitures, statut de course, piste en morceaux étalés sur plusieurs pas), voiture du nouvel arrivant tenue à l'arrêt jusqu'à la fin de l'instantané, puis sans contact pendant 5 s.
- **Vérification des tours par re-simulation** : plan 4 (elle demande l'envoi du replay hybride au serveur). Ici, contrôles de vraisemblance seulement.
- **Les stands n'existent pas** dans les données des circuits : le nouvel arrivant part de la dernière place de la grille, en voiture sans contact.

## Critère de sortie du plan

- Solo sans conditions réseau et sans pipeline identique au bit près au plan 3a (`CourseConforme`, `Determinisme`, `HoteReference`).
- Piste : sur le banc à deux clients, pluie et gomme, chaque client voit la trace de gomme de l'autre ; l'écart client–serveur (gomme juste après livraison, eau sur toute la grille) reste sous les seuils du contrat.
- Pipeline identique au bit près au synchrone séparé à latence 2 (8 IA, contacts, gomme) ; banc comparé, sans `AVERT`.
- Une clé fausse est refusée ; un participant usurpé est ignoré ; un jeton inconnu est refusé.
- Un client qui arrive en course reçoit la piste et le classement sans bloquer les autres ; un client qui se déconnecte est retiré après 3 s, et se reconnecte avec son jeton en gardant tours et pénalités.
- Un client tricheur (téléportation, vitesse) est averti puis exclu ; un client honnête n'a aucune alerte sur 3 tours avec contacts.
- **Essai en jeu** : Sebring sous la pluie, gomme activée, 8 IA, `session.netLatencyMs` = 100 : la piste mouillée et la gomme se comportent comme en solo ; puis 31 IA avec `session.aiPipeline` : aucune saccade.

## Pré-mortem propre au plan

| Cause | Contre-mesure |
|---|---|
| Le solo change de bits. | Rien de nouveau composé hors mode réseau ; contrôles de référence sans régénération. |
| La piste diverge entre clients (eau qui s'écoule, dépôts perdus). | Gomme : cellules du serveur qui font foi, balayage d'une seconde, écart mesuré juste après livraison. Eau : tous les journaux, écart mesuré sur toute la grille. |
| Le balayage ou l'instantané provoque un pic dans un pas du serveur. | Balayage de `CellCount / Hz` cellules par pas ; instantané limité à 16 morceaux par pas. |
| Le pipeline diverge du synchrone (lecture d'un état N au lieu de N − 1). | Latence 2, files à un producteur et un consommateur, aucune lecture du monde des IA par la session ; scénario au bit près. |
| Le pipeline fait attendre le joueur au rendez-vous. | Banc comparé ; désactivé par défaut. |
| Un tiers rejoint sans la clé, ou usurpe un joueur. | Poignée de main, adresse d'émetteur écrite par le transport, liaison connexion–participant ; scénario. |
| Un nouvel arrivant percute le peloton à l'apparition. | Voiture tenue jusqu'à la fin de l'instantané, puis 5 s sans contact. |
| Une reconnexion perd la progression ou duplique la voiture. | Même identifiant par le jeton, progression conservée, ancienne connexion déliée ; scénario. |
| Les contrôles de vraisemblance punissent un honnête (choc, barrière). | Seuils en accélération positive seulement, fenêtre d'excuse après un contact ; scénario honnête avec contacts sur 3 tours. |
