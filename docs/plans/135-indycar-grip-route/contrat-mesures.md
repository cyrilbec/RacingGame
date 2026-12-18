# Acquisition et référence commune

## Matrice minimale

| Cas | Commande reproductible | Mesure principale |
|---|---|---|
| G1 | Reprendre le cercle de 24 m, 4 s à 11,5 m/s, rampe de 0,6 m/s², ouverture en 1 s | Couple, dérive et récupération |
| G2 | Balayer la dérive de 0 à 12° puis retour, 3 et 12°/s, 2 et 3 kN par roue, à 25 m/s, glissement longitudinal 0 puis −0,05 | Forces, moment et glisse |
| R1 | À 15 puis 30 m/s, bosse arrondie de 5 puis 10 mm sur 0,4 m à gauche, à droite, puis deux roues | Pic signé, impulsion, délai et retour au repos |
| R2 | Même rampe que G1, bosse sur la roue extérieure à 90 % de l’effort latéral maximal du témoin plat, puis piste texturée | Détection du grip sur relief |
| V1 | Freinage dégressif, entrée en appui, remise des gaz, passage sur vibreur et correction du train arrière | Stabilité et inversions de couple |

Utiliser les alternés chauds, 20 L au départ, sec, 540°, aides et déploiement consignés. Dupliquer G1 à froid et avec primaires comme contrôles. Comparer à configuration égale puis à charge égale, sans mélanger les deux analyses. Noter la masse effective. Séparer les scénarios synthétiques propres au moteur des passages comparables entre jeux.

## Données

Conserver localement sous artifacts/indycar-grip-route/<version>/<essai>/ un manifeste JSON (révision, graine, circuit, réglages, conditions, horloges, provenance, unités et canaux absents) et un export par flux. Écriture différée hors pas physique. Les mesures instrumentées sont distinctes du banc de coût.

Une ligne par événement horodaté. Champs communs temps en s, distance en m, vitesse en m/s, volant en rad, accélérations en m/s², pédales normalisées. Par roue, charge positive en compression, forces en N, dérive en rad, glissement signé, moment en N·m, chasse en m, pression en Pa, température en °C, hauteur et débattement en m. Distinguer colonne brute, contributions, commande avant plafond, sortie normalisée, mesure au capteur et indicateur d’écrêtage. Une absence reste vide.

Vérifier le signe en virages miroir. Aligner par repère de piste ou événement commun indépendant du couple. Conserver le retard original. Reconstruire les commandes maintenues entre changements avec leurs horodatages. Pour la colonne rF2 à 50 Hz, filtrer les deux jeux avant rééchantillonnage et limiter la comparaison à 20 Hz. Pour la sortie à 400 Hz, rester sous 200 Hz, selon la bande réellement exploitable. Aucun détail déduit d’une interpolation.

## Indicateurs et choix

Sur la montée G1, repérer le premier franchissement de 98 % du pic de force latérale avant en valeur absolue. Calculer le rapport du couple absolu à cet instant au maximum antérieur inclus, et le délai depuis ce maximum. Exemple, 9 N·m après 10 donnent 0,90. Indicateur distinct des L8/L9 historiques. Si maximum nul ou événement absent, marquer indisponible. Sur le retour, mesurer le temps de récupération à dérive comparable. En R1, soustraire la trace plate à entrée et position identiques, intégrer le résidu signé en N·m·s, relever aussi sa valeur efficace et le maximum absolu.

Pour chaque changement, fixer avant ouverture du jeu réservé la grandeur prioritaire, la source indépendante, son incertitude et la dispersion de répétition. Retenir une correction si elle réduit l’écart au-delà de cette dispersion sur le jeu réservé, sans dégrader les contrôles au-delà de leur incertitude. Sinon garder le témoin. Une bande estimée rF2 ne prouve pas la conformité réelle.
