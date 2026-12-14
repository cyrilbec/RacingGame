# Contrat — pont bloqué (témoin)

Lu par le prompt 08. Un pont bloqué (*spool*) lie les deux roues d'un essieu : il transmet le couple pour que leur vitesse soit égale à la fin du pas, couple de résistance des pneus compris.

## Formule (essieu seulement, pont central hors périmètre)

`SpoolDifferential.AxleLeftTorque(float axleTorque, float leftRightSpeed, float resistanceDifference, float sideInertiaKgM2, float dt)` :

- retour `0,5 · (axleTorque + resistanceDifference) − leftRightSpeed · I / (2 · dt)` ; la roue droite reçoit `axleTorque − gauche` (comme les autres variantes) ;
- `DifferentialModel.AxleLeftTorque` reçoit `resistanceDifference` en dernier paramètre optionnel (défaut 0, lu par le pont bloqué seulement) ; `PowertrainModel` (`SpoolAxles`) le fournit après `_distributeWheelTorque`, car les couples de résistance ne sont connus que du moteur de groupe motopropulseur.

`Δω = ω_gauche − ω_droite` (rad/s), `ΔR = R_gauche − R_droite` (N·m, couples de résistance des pneus, `forces.Longitudinal · rayon`), `I` en kg·m² (inertie d'un côté), `dt` en s, couples en N·m, positifs vers l'avant.

Justification : le pas avance `Δω' = Δω + (T_G − R_G − T_D + R_D) · dt / I`. Avec `T_G + T_D = axleTorque`, `Δω' = 0` donne `T_G − T_D = ΔR − Δω · I / dt`, d'où la formule. L'ancienne formule (`0,5 · axleTorque − Δω · I / (2 · dt)`) annulait `Δω` au début du pas, puis `ΔR` le recréait : résidu `−ΔR · dt / I`, proportionnel à `dt`, soit 0,84 rad/s à 1 000 Hz contre 1,91 rad/s pour le différentiel ouvert (44 %, seuil 25 %). Les freins par roue (écrêtage de la vitesse) ne sont pas modélisés : l'égalité n'est exacte que sans frein actif sur l'essieu.

## Cas numériques (`DifferentialModel`, ε = 1e-3 N·m)

| Cas | axleTorque | Δω | ΔR | I | dt | gauche | droite |
|---|---|---|---|---|---|---|---|
| A | 1 000 | 0 | 0 | 1,35 | 0,001 | 500 | 500 |
| B | 1 000 | 2 | 0 | 1,35 | 0,001 | −850 | 1 850 |
| C | −600 | −1,5 | 0 | 1,35 | 0,002 | 206,25 | −806,25 |
| D | 1 000 | 2 | 30 | 1,35 | 0,001 | −835 | 1 835 |
| E | −600 | −1,5 | −40 | 1,35 | 0,002 | 186,25 | −786,25 |

- Invariant D : `gauche + droite = axleTorque` à 1e-3 N·m sur 1 000 tirages (graine fixe) de couple dans ±3 000, Δω dans ±10, ΔR dans ±200, `dt` dans 0,0005 à 0,004.
- Invariant E (un pas isolé, résistance comprise) : `Δω' = Δω + (gauche − droite − ΔR) · dt / I = 0` à 1e-6 rad/s pour B à E, à 1e-3 rad/s sur les tirages.

## Scénarios

- `pont bloque : formule` (A à E).
- `pont bloque : manifeste` : `differentials.rear.kind = "spool"` se charge ; une valeur inconnue est refusée avec un message qui cite le champ.
- `pont bloque : virage a rayon constant` : variante en mémoire de la `2024_porsche_992_gt3_r`, `RearDifferential` avec `Kind = Spool`, contre la même voiture à différentiel ouvert (`PreloadNm 0`, verrouillages 0), même manœuvre (rayon constant, vitesse stabilisée, 5 s) : `max |ω_AR_gauche − ω_AR_droite|` sur les 3 dernières secondes, avec pont bloqué, ≤ 25 % de la valeur avec différentiel ouvert (le différentiel ouvert doit en outre dépasser 0,5 rad/s, sinon la manœuvre ne prouve rien). Mesure à 1 000 Hz : 1,909 rad/s ouvert, 0,000 rad/s bloqué ; l'ancienne formule laissait 0,84 rad/s.
