# Contrat — pont bloqué (témoin)

Lu par le prompt 08. Un pont bloqué (*spool*) lie les deux roues d'un essieu : il transmet le couple nécessaire pour que leur écart de vitesse soit nul à la fin du pas, quel que soit le couple.

## Formule (essieu seulement, pont central hors périmètre)

`SpoolDifferential.AxleLeftTorque(float axleTorque, float leftRightSpeed, float sideInertiaKgM2, float dt)` :

- `transfer = DifferentialModel.LimitTransfer(leftRightSpeed, float.PositiveInfinity, sideInertiaKgM2, dt)`, soit `Math.Clamp(Δω·I / (2·dt), −∞, +∞) = Δω·I / (2·dt)` ;
- retour `0.5f · axleTorque − transfer` ; la roue droite reçoit `axleTorque − gauche` (comme les autres variantes).

`Δω = ω_gauche − ω_droite` (rad/s), `I` en kg·m² (inertie d'un côté), `dt` en s, couples en N·m, positifs vers l'avant.

## Cas numériques (`DifferentialModel`, ε = 1e-3 N·m)

| Cas | axleTorque | Δω | I | dt | gauche | droite |
|---|---|---|---|---|---|---|
| A | 1 000 | 0 | 1,35 | 0,001 | 500 | 500 |
| B | 1 000 | 2 | 1,35 | 0,001 | −850 | 1 850 |
| C | −600 | −1,5 | 1,35 | 0,002 | 206,25 | −806,25 |

- Invariant D : `gauche + droite = axleTorque` à 1e-3 N·m sur 1 000 tirages (graine fixe) de couple dans ±3 000, Δω dans ±10, `dt` dans 0,0005 à 0,004.
- Invariant E (un pas isolé, sans résistance) : `Δω' = Δω − 2·transfer·dt / I = 0` à 1e-6 rad/s pour B et C.

## Scénarios

- `pont bloque : formule` (A à E).
- `pont bloque : manifeste` : `differentials.rear.kind = "spool"` se charge ; une valeur inconnue est refusée avec un message qui cite le champ.
- `pont bloque : virage a rayon constant` : variante en mémoire de la `2024_porsche_992_gt3_r`, `RearDifferential` avec `Kind = Spool`, contre la même voiture à différentiel ouvert (`PreloadNm 0`, verrouillages 0), même manœuvre (rayon constant, vitesse stabilisée, 5 s) : `max |ω_AR_gauche − ω_AR_droite|` sur les 3 dernières secondes, avec pont bloqué, ≤ 25 % de la valeur avec différentiel ouvert (le différentiel ouvert doit en outre dépasser 0,5 rad/s, sinon la manœuvre ne prouve rien).
