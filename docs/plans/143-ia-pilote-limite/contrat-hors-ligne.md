# Contrat — hors de la ligne, reprise, consignes imposées

Lu par les prompts 05 et 09. Un prompt peut ajouter un membre, jamais en renommer un. Tout ce contrat ne vaut qu'avec `AiDriver.Limit` : le pilote historique ne change pas d'un bit.

## 1. Consignes imposées de l'extérieur

- `void LimitControl.Impose(float shiftLeftMeters, float speedCapMps)` ; valeurs neutres : 0 et `+∞`. `Reset` les remet au neutre. Elles tiennent jusqu'au prochain appel.
- Décalage `d` positif à gauche, déjà lissé par l'appelant. `LeftOfLineMeters` reste mesuré depuis la ligne **non** décalée ; l'erreur corrigée est `e' = e − d`.
- Courbure suivie : `κ' = κ / (1 − κ d)` (κ positif à gauche) ; vitesse visée multipliée par `min(1, √(1 − κ d))`, puis bornée par le plafond. `1 − κ d` est borné à 0,5 au moins.
- Cas : κ = 0,02, d = +2 → κ' = 0,020833, vitesse × 0,9798 ; d = −2 → κ' = 0,019231, vitesse × 1.
- Avec les valeurs neutres, aucun calcul ne change.

## 2. Retour sur la ligne

- Part du pilote multipliée par `r(e') = clamp(1 − 0,09 × (|e'| − 1,5), 0,5, 1)`.
- 1,5 m : au-dessus du plus grand écart des relais de course valides (1,23 m) ; ces relais ne changent donc pas. Pente : 0,6 à 6 m, l'écart où le banc déclare la voiture perdue.
- Cas : 1,5 m → 1 ; 3,5 m → 0,82 ; 6 m → 0,595 ; 8 m → 0,5.

## 3. Repérage

`LimitControl.Locate` n'avance que vers l'avant. Si la voiture est à plus de 15 m de sa station, chercher la station la plus proche de 150 m en arrière à 150 m en avant, une fois par pas au plus, sans allocation. Sinon, code actuel.

## 4. États

`enum LimitState { Drive, Slide, Turn }`, publié par `LimitControl.State`. Cap : valeur absolue de `CourseErrorRad`, nez de la voiture contre la ligne.

| État | Entrée | Commande | Sortie |
|---|---|---|---|
| `Drive` | état initial | pilote normal | cap au-delà de 1,3 rad |
| `Slide` | cap > 1,3 rad et vitesse > 5 m/s | gaz 0, frein 0,5, volant vers la direction de déplacement | cap < 0,5 rad : `Drive` ; vitesse ≤ 5 m/s : `Turn` |
| `Turn` | cap > 1,3 rad et vitesse ≤ 5 m/s, ou sortie de `Slide` | demi-tour en plusieurs manœuvres (ci-dessous) | cap < 0,5 rad : `Drive` |

- 1,3 rad est le seuil de tête-à-queue de `LapSimulation` : un relais validé n'entre jamais dans ces états.
- En `Turn`, `TargetSpeedMps` vaut 10 : une voiture coincée passe par `AiDriver.UpdateRecovery` (arrêt de 2 s, puis marche arrière).
- `Confidence` et `BrakeGain` n'apprennent rien hors de `Drive`.

### Demi-tour (`Turn`)

- **Côté.** Cap sous 2,6 rad : le côté du signe du cap (le plus court). Cap au-delà (nez presque à l'envers, les deux sens se valent) : le côté du couloir où il y a le plus de place, mesurée de la voiture au bord de chaque côté. Choisi à l'entrée dans `Turn`, tenu jusqu'à la sortie.
- **Manœuvres.** Première, braquage maximal de ce côté, gaz `clamp(0,3 × (4 − v), 0, 1)`, frein 0,3 au-delà de 5 m/s. Quand un coin de l'extrémité qui mène (nez en marche avant, queue en marche arrière), prolongée de la distance d'arrêt `v² / 12` et de 0,9 empattement, atteint à 0,3 m le bord de la chaussée (limite du couloir plus la demi-largeur de la voiture), la voiture s'arrête au point mort, freins à fond, puis repart dans l'autre sens, braquage inversé. Le sens de rotation du nez ne change pas. Le premier mouvement part sans regarder le bord (une voiture aux deux bords ne ferait que changer d'avis) : le bord compte une fois qu'elle roule à plus de 1 m/s. `LimitControl.TurnReversals` compte les marches arrière de ce demi-tour ; elles ne sont pas des reculs au sens du § 5.
- **Gaz jusqu'à 1 au lieu de 0,4.** L'embrayage automatique de l'IndyCar ne prend pas sous 0,4 : la voiture reste à 0,1 m/s et `AiDriver` la prend pour coincée. Le gaz tombe de lui-même à 0 à 4 m/s.
- **Pas de recul sans arrêt.** `Drive` d'une voiture qui recule à plus de 0,5 m/s : point mort et freins jusqu'à l'arrêt (la boîte refuse une marche avant en marche arrière ; sans cela, la fin d'un demi-tour en marche arrière emportait la voiture à 10 m/s en arrière).

### Calage et départ

- **Moteur calé, dans les trois états.** Moteur sous 0,45 × ralenti : point mort, démarreur (`RestartEngine`), gaz 0, freins 0,5 si la voiture roule à plus de 1 m/s. Il repart de la première quand le moteur dépasse 0,85 × ralenti. `LimitControl.Stalled` le publie.
- **Départ.** Sous 3 m/s, le glissement des roues motrices ne coupe pas les gaz (un rapport de glissement à l'arrêt ne mesure rien, et la coupure faisait caler le moteur à la prise de l'embrayage).
- **Fin d'un recul de `AiDriver`.** Le pilote à la limite freine au point mort tant que la voiture roule : la marche arrière engagée freinée à fond faisait caler le moteur, puis la boucle recommençait.

## 5. Reculs successifs

- Durée maximale d'un recul : `MaxRecoverySeconds × min(k, 3)`, `k` étant le rang du recul depuis la dernière fois que la voiture a parcouru 100 m sans recul.
- `int AiDriver.RecoveryCount` compte les reculs de `AiDriver.UpdateRecovery` depuis `Reset` (outils et tests) ; c'est lui que lit H5. Les marches arrière du demi-tour (§ 4) sont comptées à part par `LimitControl.TurnReversals` et bornées par les 40 s de H3.
- À la voiture qui recule encore, la fin du recul de `AiDriver` demande le point mort (et non la marche arrière) avec les freins à fond, pour le pilote à la limite seulement.
