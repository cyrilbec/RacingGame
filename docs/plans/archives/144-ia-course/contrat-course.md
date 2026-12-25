# Contrat — pilote de course (`RacecraftPlanner`)

Repère : la route, décalage **positif à gauche** ; vitesses en m/s le long de la route ; écarts `GapAhead` centre à centre. Types figés dans `src/RacingGame.AI/RacecraftPlanner.cs`, `TacticalPlanner.cs` et `src/RacingGame.Session/Race/RaceView.cs` : on peut ajouter un membre, jamais en renommer un. Les constantes ci-dessous sont des valeurs de départ, à regrouper dans `RacecraftSettings`.

## 1. Règles générales

- Une décision toutes les 0,05 s, après `TacticalPlanner` : `RacecraftPlanner.Decide` appelle `Tactics.Decide` et garde toujours sa protection contre le contact. Le plafond rendu n'est jamais supérieur au plafond de suivi (pour la voiture à passer, celui de l'approche, § 2, `Follow`) si les deux voitures sont encore en recouvrement latéral.
- Aucune allocation, aucun hasard non tiré de la graine, aucune lecture hors `RaceView` et arguments. `Reset` rend l'état initial.
- Le décalage rendu reste dans les bords du couloir (marges de `TacticalSettings`), jamais dans une voiture à côté : la place rendue d'avance, avant un resserrement, ne l'y ramène pas tant que les bords immédiats laissent la place déjà prise. La borne `MaxShiftMeters` peut aller à 5 m en attaque.
- Le plancher : sans voiture à moins de l'horizon et sans drapeau, le plan est `Neutral`.
- Un état change au plus tôt 0,4 s après le précédent, sauf vers `Alongside`, `Caution` ou `Follow` (sécurité).

## 2. Modes, du plus prioritaire au moins prioritaire

1. **`Rejoin`** : `self.Recovering`, ou `OffLineMeters` > 4 à moins de 60 % de la vitesse de la ligne. La voiture reste de son côté et sous 15 m/s tant qu'une voiture derrière arrive en moins de 3 s (écart / différence de vitesse) sur la trajectoire de retour ; sinon elle revient en douceur.
2. **`Caution`** (drapeau jaune) : vitesse plafonnée à 80 % de celle de la ligne, pas d'attaque, écart de suivi doublé. Une voiture presque arrêtée reste contournable, mais pas celle qui fait la queue à moins de 25 m derrière une autre : on attend son tour (30 s au plus). Une passe déjà engagée, trop près pour s'arrêter, est terminée.
3. **`Alongside`** : recouvrement en longueur (`TacticalPlanner`, § 2.3). Chacun laisse à l'autre une largeur de voiture plus la marge jusqu'au bord. Face à une voiture sur sa propre trajectoire (dérive moyenne au-delà de `StrayMps`), la place est aussi due là où la ligne mène dans la seconde qui suit, tant que les longueurs se recouvrent, moins ce que la voiture peut encore se déplacer d'ici là (1,5 m/s²) : la ligne qui traverse la route ne rabat pas la voiture sur l'autre. Pas sur le couloir de départ, qui ne suit pas la ligne. À l'entrée d'un virage, celui dont l'avant est au moins à la hauteur du milieu de l'autre garde le droit à sa place ; sinon il lève (plafond : vitesse de l'autre − 1 m/s) et se range. La vitesse est plafonnée à celle que permet la ligne décalée : √(a_lat / κ'), avec κ' = κ / (1 − κ·décalage), κ positive à gauche, a_lat déduite de `lineSpeeds` et de κ.
4. **`Yield`** (drapeau bleu) : en ligne droite seulement (|κ| < 1/400), se décaler du côté opposé au prochain virage (ou à celui que la voiture plus rapide a déjà pris) et lever à 97 % jusqu'au passage ; en virage, garder la ligne. Jamais de défense.
5. **`Attack`** : cible = voiture devant à moins de 1,2 s, sans jaune. Conditions : gain estimé au prochain freinage suffisant, soit écart pare-chocs < (v − v_cible)·t_freinage + 6 m (+ 4 m selon l'agressivité), ou la vitesse de la ligne dépasse celle de la cible d'au moins 1,5 % sur 3 s (cible plus lente). `t_freinage` : temps jusqu'au prochain nœud où `lineSpeeds` baisse au taux du freinage. Côté : intérieur du prochain virage si la place y est ; sinon extérieur si l'avantage de vitesse dépasse 3 m/s ; sinon rester dans l'aspiration (`Follow`, décalage nul en ligne droite). Décalage : depuis la ligne, autant que le dégagement le demande, jamais vers la cible (une ligne qui passe déjà au large est gardée). La place du côté choisi est vérifiée, au lancement comme tant que l'attaque dure, sur ce que la manœuvre parcourt : jusqu'à 0,5 s au-delà du point où la voiture atteint l'arrière de sa cible, la corde du prochain virage au plus ; sans point de rencontre avant la corde, sur la durée d'une passe (3 s, jusqu'au freinage) ; jamais moins que ce qu'elle voit pour son décalage (0,6 s + 10 m). Point de rencontre : les deux voitures sur les vitesses de la ligne, à 3 m/s² d'accélération, la cible à la part qu'elle en tient. L'attaque est abandonnée si elle n'a pas de recouvrement 15 m avant le point de freinage : retour à `Follow`, délai de 3 s avant une nouvelle attaque (6 s à agressivité 0).
6. **`Defend`** : voiture derrière à moins de 0,6 s et plus rapide, avant un freinage. **Un seul** changement de ligne par ligne droite, vers l'intérieur, de 40 % de l'espace au plus, interdit si une voiture est déjà en recouvrement ou à moins de 8 m avec une vitesse supérieure de 3 m/s ; retour vers la ligne en laissant une largeur. Probabilité de défendre croissante avec l'agressivité (seuil : agressivité ≥ 0,3). Le décalage pris sera rendu dans le virage : il ne dégage pas de la voiture de devant, que la voiture suit comme si elle était sur sa ligne.
7. **`Follow`** : plan tactique tel quel ; une voiture beaucoup plus lente est contournée si la place existe jusqu'au bout du dépassement (200 m au plus), sinon suivie. Derrière une voiture arrêtée, l'écart gardé est de 10 m : au pas, il en faut autant pour se décaler d'une largeur. La première de la file passe, les autres attendent (30 s au plus) qu'elle soit partie ; une voiture qui suit dans la même trajectoire, ou arrêtée elle aussi, n'occupe aucun côté. Approche d'une voiture à passer (en course, plus lente que la ligne d'au moins 1,5 % sur 3 s, hors obstacle), en `Follow` comme en `Attack` et en `Defend` : la voiture s'en rapproche pour pouvoir freiner plus tard qu'elle, avec un écart gardé de 3 m + 0,1 s, plus 0,2 s de la vitesse au-delà de 30 m/s (au total le temps de répondre, 0,3 s, à un freinage à fond sans préavis) et l'âge de l'état vu, et un freinage de rapprochement à 90 % de sa décélération, à la place du suivi du plan tactique.

Dans tous les modes, le plafond de suivi compte aussi une voiture dégagée qui vient en travers : elle traverse la ligne (plus de 1 m/s), ou elle roule sur sa propre trajectoire et croise la ligne dans les 2 s (`Converges`). Les bords sont lus 2 s en avant, pour rendre le décalage avant que la place manque (`RoomAhead`).

Changer de trajectoire sous les freins ou dans un virage se paie en vitesse (`PaceShare`) : la ligne y prend toute l'adhérence, et une voiture qui s'y déplace, comme après une attaque abandonnée au freinage, part au large. Dès qu'un déplacement de plus de 0,3 m ne sera pas fini 0,5 s avant le point de freinage, ou se fait dans un virage, la vitesse est calculée sur 92 % de l'adhérence (`CrossingShare`), jusqu'à ce que la voiture soit restée 0,5 s à moins de 0,3 m de sa trajectoire. Pas sur le couloir de départ, ni en ligne droite.

## 3. Air perturbé

`AirGripShare` = 1 − 0,06 · clamp(1 − g/25, 0, 1) · clamp((v − 30)/40, 0, 1) derrière une voiture alignée (|dl| < 1,5 m), 1 ailleurs. Il ne fait que réduire l'adhérence sur laquelle le pilote compte en virage ; la physique du sillage reste celle d'`AeroWakeField`.

## 4. Départ

- `StartGateDriver` : après le feu, temps de réaction par emplacement, tiré de la graine : 0,18 à 0,45 s, plus court avec le niveau. Il est nul par défaut (paramètre), et fourni par la composition des IA seulement.
- Pendant les 6 premières secondes de course ou tant que v < 25 m/s : garder son couloir de départ (décalage latéral constant à la vue du départ), revenir à la ligne à 1 m/s au plus, suivi prioritaire. Aucune attaque avant la sortie du premier virage.

## 5. Branchement dans `AiDriver`

- `PlanPeriodSeconds` = 0,05 ; `ShiftRateMps` = 2,5 (contrat du plan 142, § 4), atteint avec une accélération latérale bornée (5 m/s² en ligne droite, 1,5 au moins quand le virage prend toute l'adhérence). Sur la grille, le premier pas prend tout de suite le couloir de la voiture. Avec `Racecraft`, c'est lui qui est appelé, sinon `Tactics`.
- Pilote à la limite : `limit.Impose(décalage lissé, plafond, PaceShare)` ; `AirGripShare` multiplie l'adhérence comptée (`TrackGrip`), `PaceShare` seulement la part dont la vitesse visée est tirée (comme `DriverShare`). Pilote historique : contrat du plan 142.
- `LateralShiftMeters`, `SpeedCapMps` et `RaceMode` publient ce qui est appliqué. Sans `Tactics` ou sans vue : chemin inchangé au bit près.

## 6. Drapeaux et vue

`RaceTracker` calcule les drapeaux pour chaque participant ; le résultat du participant 0 ne change pas. Le serveur pose `RaceViewRace` (drapeaux, distance, position, arrivée) avant chaque construction de vue.

## 7. Scénarios (seuils « à fixer » par la mesure)

R1 dépassement d'une voiture à 95 % du rythme en moins de 3 tours, sans contact ; R2 deux voitures de même rythme côte à côte à travers un virage, sans contact ; R3 défense : au plus un changement de ligne par ligne droite ; R4 drapeau bleu : le retardataire cède en moins d'un tour ; R5 jaune : aucun dépassement dans la zone ; R6 départ de 16 voitures, premier virage sans carambolage ; R7 retour en piste sans contact ; R8 même graine, même course.
