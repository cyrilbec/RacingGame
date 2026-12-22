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
| `Turn` | cap > 1,3 rad et vitesse ≤ 5 m/s, ou sortie de `Slide` | première, braquage maximal vers la ligne, gaz `clamp(0,3 × (4 − v), 0, 0,4)`, frein 0,3 au-delà de 5 m/s | cap < 0,5 rad : `Drive` |

- 1,3 rad est le seuil de tête-à-queue de `LapSimulation` : un relais validé n'entre jamais dans ces états.
- En `Turn`, `TargetSpeedMps` vaut 10 : une voiture coincée passe par `AiDriver.UpdateRecovery` (arrêt de 2 s, puis marche arrière).
- `Confidence` et `BrakeGain` n'apprennent rien hors de `Drive`.

## 5. Reculs successifs

- Durée maximale d'un recul : `MaxRecoverySeconds × min(k, 3)`, `k` étant le rang du recul depuis la dernière fois que la voiture a parcouru 100 m sans recul.
- `int AiDriver.RecoveryCount` compte les reculs depuis `Reset` (outils et tests).
