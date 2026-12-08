# Contrat — modèle à deux voies et problème de temps minimal

Lu par les prompts 03, 04, 05. Python ≥ 3.11, `casadi` (version épinglée dans `tools/ai/optimal_lap/requirements.txt`), `numpy`, `scipy`. Code dans `tools/ai/optimal_lap/` : `identify.py`, `model.py`, `mltp.py`, `cli.py` (`python tools/ai/optimal_lap/cli.py identify|validate|solve <dossier>`).

## Pneus (par essieu, `model.json` écrit par `identify`)

Formule magique simplifiée : `Fy = μy(Fz)·Fz·sin(C·atan(B·α − E·(B·α − atan(B·α))))`, `μy(Fz) = μy0·(1 + pD·(Fz − Fz0)/Fz0)`, `Fz0` = charge statique de la roue. Même forme en longitudinal (`μx0`, `pDx`). Ajustement aux moindres carrés (`scipy.optimize.least_squares`) sur `skidpad` et `longitudinal`. Combiné : ellipse `(Fx/(μx·Fz))² + (Fy/(μy·Fz))² ≤ 1`.

## Dynamique (abscisse curviligne `s`)

États : `v` (m/s), `β` dérive (rad), `r` lacet (rad/s), `n` décalage latéral (+ gauche, m), `ξ` cap relatif à la route (rad). Commandes : `δ` braquage roues (rad), `Fd ≥ 0` effort moteur, `Fb ≤ 0` effort de freinage, `γ` transfert latéral (algébrique). `dt/ds = (1 − n·κ) / (v·cos(ξ + β))`. Équations de Newton-Euler d'un véhicule à quatre roues (Perantoni et Limebeer 2014, éq. 1-6), charges : statique + transfert longitudinal `m·ax·h/L` + transfert latéral `γ` réparti par `rollStiffnessFrontFraction` + appui aéro (ajusté `aero` : `F = c·v²`) ; 3D : `g·cos(slope)·cos(bank)` normal, `−m·g·sin(slope)` longitudinal, `m·g·sin(bank)` latéral (Lot et Biral 2014). Contraintes : `Fd·v ≤ maxDriveForceN(v)·v`, `Fb ≥ −maxBrakeForceN(v)`, freinage réparti par `brakeBiasFront`, `left ≥ n ≥ right`, `|δ| ≤ maxSteerWheelRad/steeringRatio`, ellipse par roue, charges ≥ 0.

## Problème

`min ∫ dt/ds ds + 1e-3·∫ (δ'² + ((Fd + Fb)'/m g)²) ds`, collocation de Legendre degré 3 sur les nœuds de `track.json`, boucle fermée (états et commandes périodiques). Départ : ligne d'axe, vitesse du profil quasi-statique. IPOPT : `tol = 1e-6`, `max_iter = 3000`, solveur linéaire `mumps`. Sortie : `trajectory.json` ([contrat-trajectoire.md](contrat-trajectoire.md)).

## Validation (`validate`)

`ggv` du modèle (états stationnaires) contre `ident.json` : écart relatif ≤ 3 % sur `ayMax`, `axMax`, `axMin` à chaque vitesse ; sinon code de retour 1 et tableau des écarts.
