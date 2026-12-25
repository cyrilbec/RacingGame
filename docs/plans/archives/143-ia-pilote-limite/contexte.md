# Chantier « pilote à la limite dans le jeu » — contexte

Conception du plan : faits établis, décisions, réserves. Aucun prompt ne lit ce fichier. Pas de fiche de cadrage : l'utilisateur a délégué les choix, consignés ici. Mesures de départ : [ia-rythme-reel.md](../../../mesures/ia-rythme-reel.md), § 8.

## Faits établis (2026-12-22, lus dans le code et les journaux)

- **Le pilote n'est qu'au banc.** `AiDriver.Limit` n'est posé que par `LimitLabTool` et des tests. `AiRoster` fabrique toujours le pilote historique.
- **16 couples, pas 20.** `content/stages/` a 4 circuits avec `stage.json` (Daytona, Long Beach, Road Atlanta, Sebring) et 4 voitures. `imola_2024` n'a pas de `stage.json`. Aucune spéciale en ligne n'est livrée : son repli ne se prouve que sur une piste synthétique ouverte.
- **Conditions du jeu.** Sans couvertures (`WeatherSettings.TireBlanketC` vaut 0 par défaut), les pneus partent à la température de l'air. Le banc part avec des pneus à mi-fenêtre. `coldGripFloor` vaut 0,95 sur la GT3 R et 0,90 sur l'IndyCar.
- **Gomme des IA.** `GameHost` monte toujours la gomme par défaut sur les adversaires, donc des slicks sous la pluie. Le carburant et la masse du pilote suivent les options du joueur : la configuration est continue, pas une liste.
- **Empreinte actuelle trop large et trop étroite.** `OptimalTrajectoryFile.ComputeSourceHash` lit tout `vehicle.json` et tout `stage.json` : changer un tableau de bord périme la ligne. Elle ne voit ni le relief, ni les changements de la sonde d'enveloppe, de l'optimiseur de ligne et du pilote.
- **Un cache sans révision a faussé une mesure.** Au banc, une enveloppe mesurée avant un changement de `LimitEnvelopeProbe` a donné 121,988 s au lieu de 122,505 s pour la Cup à Sebring, sans avertissement. La référence de la Cup en course est 122,505 s au meilleur et 122,881 s de moyenne. `feature/ia-indycar-rythme` ajoute la révision de la sonde au nom du cache du banc.
- **Le profil coûte cher à refaire.** `LimitControl` calcule 5 profils à la construction (`WeakBrakes`), avec 12 bissections par station de 2 m. Le refaire dans le pas, à chaque tour ou toutes les 5 s sous la pluie, risque un pic de cadence.
- **Plan 142.** Il branche `Tactics` après le calcul de l'erreur latérale du pilote historique. Or `AiDriver.GetCommand` sort avant, par `LimitCommand`. Il lit aussi `_capability.Deceleration`, alors que le banc donne au pilote à la limite une capacité factice.
- **Durées.**
  - Enveloppe : 9 s au plus sur 16 fils, d'après les dates du cache (`indyr.log` fini à 10:18:22, enveloppe de la GT3 R écrite à 10:18:31). Ligne optimisée : 6 s à Road Atlanta, 11 s à Sebring.
  - Affinage : `cupr2` fait 25 générations de 4 tours en 640 s, soit 6,4 s par tour et par fil, ou 0,052 s de calcul par seconde simulée. L'AMG à Road Atlanta monte à 0,076, avec une autre tâche en parallèle une partie du temps.
- **Palier `unit`.** Le dernier journal (`artifacts/ia-rythme-reel/unit2.log`) donne 471 s au total, dont 378 s pour `Physics.Tests`. L'état de charge de la machine n'est pas connu.

## Temps machine de la génération

- Un couple, pour un tour moyen de 96 s (5 s de calcul) : choix du couloir 50 s, affinage large 600 s (40 générations de 3 tours), balayage des parts 75 s (20 réglages de 11 tours), affinage fin 400 s (20 générations de 4 tours), validations 110 s. Soit environ 20 min.
- 16 couples : environ 5 h 30, et jusqu'à 8 h avec les GT3 plus lentes à calculer et une seconde graine sur les échecs. Machine occupée pendant tout ce temps.

## Décisions de l'utilisateur (déléguées)

1. Format : le fichier de ligne apprise est étendu (version 2, version 1 lisible). Périmé ou illisible : repli, jamais une erreur.
2. Enveloppe livrée par voiture et configuration ; absente, mesurée et mise en cache.
3. Repli en trois crans : affiné, ligne optimisée à parts prudentes communes, pilote historique. Livraison seulement après 10 tours valides, sans mur ni sortie.
4. Niveau 100 = le relais affiné ; les niveaux inférieurs dégradent les parts d'enveloppe. Écart à la pole affiché (Cup à Sebring 121,667 s ; IndyCar à Long Beach 66,192 s).
5. Pluie : enveloppe réduite par l'adhérence mesurée ; en cas d'échec, pilote historique sous la pluie.
6. Spéciales en ligne : pilote historique inchangé.
7. Hors de la ligne : départ, décalage, tête-à-queue, mur. Point d'entrée pour un décalage et une vitesse imposés ; l'évitement reste au plan 142.
8. Les tests longs du dossier `Limite` passent au palier `reference`.
9. Zéro allocation dans le pas, déterminisme, banc à 31 IA sans `AVERT`, pilote historique identique au bit.
10. Tous les couples du contenu, avec un tableau final.
11. Les données livrées et les caches portent la révision du code qui les produit : sonde d'enveloppe, optimiseur de ligne, pilote. Une révision différente périme le fichier et déclenche le repli.

## Décisions de découpage

- **Deux parts d'adhérence.** ρ est la part que le pilote choisit (niveau, style, retour sur la ligne) ; μ est celle que la piste et les pneus donnent (eau, pneus froids). Toutes deux réduisent le profil. Seule μ change la commande du volant et des pédales, par similitude du pneu.
- **Profils précalculés.** `LimitCourse` calcule une fois 7 × 5 profils par couple, partagés par toutes les IA de ce couple. Un changement de ρ ou de μ dans le pas n'est qu'une interpolation.
- **Empreintes propres au bloc `limit`** : nœuds `physicsModel` et `physics` de `vehicle.json`, géométrie du couloir, enveloppe, trois révisions de code. Un tableau de bord modifié ne périme plus 20 min de calcul.
- **Révisions gardées par un test.** Une constante qu'on oublie d'augmenter ramène le défaut constaté au banc. Un test du palier `architecture` compare l'empreinte des sources concernées à celle qui est enregistrée.
- **Validation dans les conditions du jeu** : départ arrêté, pneus froids. Le relais à pneus chauds ne sert qu'à la comparaison avec la pole.
- **Génération juste avant la revue** (prompt 08), après fusion de `feature/ia-indycar-rythme`. D'ici là, deux couples importés des réglages existants suffisent aux tests.
- Le plan s'écrit sur une branche non fusionnée, par exception demandée à la règle du skill.

## Réserves sur les décisions (à trancher par l'utilisateur, non bloquantes)

- **Décision 4, `LapTimeSensitivity`.** Le poids des virages change d'un circuit à l'autre, donc une seule sensibilité ne convient pas à tous les couples. Le plan lit ρ sur la courbe de temps du profil de chaque couple et vérifie l'écart en simulation. `LapTimeSensitivity` reste à 0,722 pour le pilote historique, sinon sa sortie changerait.
- **Décision 8, palier `unit` sous 10 s.** Déplacer les 26 s de `Limite` ne suffit pas : le palier durait déjà 471 s dans le dernier journal. Le reste est hors de ce plan.
- **Décision 2, par carburant.** Le carburant est continu : une enveloppe livrée vaut pour une plage de masse, vérifiée par une mesure au prompt 02.
- **Décision 5.** Les IA roulent en slicks sous la pluie. Leur donner des pneus pluie est hors de ce plan.
- **Fusion.** `feature/ia-indycar-rythme` touche le même pilote que les prompts 03 et 05. La fusionner avant le prompt 03 si elle est prête évite un conflit difficile ; la dépendance ferme reste au prompt 08.

## Plan 142 : compatibilité et reprise

- Conventions identiques : décalage positif à gauche, `OffLineMeters` mesuré depuis la ligne non décalée, plafond `+∞` sans contrainte. Le critère de perte du plan 142 (écart moins décalage) reste valable.
- À adapter à la fusion : `AiDriver` appelle `LimitControl.Impose` avec le décalage lissé et le plafond, avant `LimitCommand`.
- Les bords du couloir du pilote à la limite contiennent déjà la demi-largeur de la voiture, comme ceux de la règle `Curbs`. Le planificateur la retire une seconde fois : la place vue est plus petite que la vraie, avec les deux pilotes.

## Pré-mortem

| Cause d'une déception | Contre-mesure |
|---|---|
| L'IA part en tête-à-queue au premier tour, pneus froids. | μ des pneus froids ; validation en conditions du jeu ; scénario H1. |
| Une IA sortie reste bloquée ou tourne en rond. | États de reprise, reculs de plus en plus longs, scénarios H2 à H5. |
| Une mise à jour de voiture périme tout, l'IA redevient lente sans bruit. | Empreinte limitée à la physique ; avertissement avec la commande à lancer ; test de fraîcheur. |
| Le code change et les données restent celles d'avant. | Trois révisions dans les fichiers et les caches ; test de garde des sources ; scénario L7b. |
| Un couple ne se valide pas. | Crans de repli validés par l'outil ; tableau final avec la raison. |
| Pic de cadence au changement de tour ou sous la pluie. | Profils précalculés ; banc à 31 IA. |
| Les niveaux ne sont pas ordonnés. | Courbe propre au couple ; scénario L2. |
