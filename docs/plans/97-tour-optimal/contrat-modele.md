# Contrat — modèle à deux voies et problème de temps minimal

Lu par les prompts 03, 04, 05. Python ≥ 3.11, `casadi` (version épinglée dans `tools/ai/optimal_lap/requirements.txt`), `numpy`, `scipy`. Code dans `tools/ai/optimal_lap/` : `identify.py`, `model.py`, `mltp.py`, `cli.py` (`python tools/ai/optimal_lap/cli.py identify|validate|solve <dossier>`).

## Pneus (par essieu, `model.json` écrit par `identify`)

Formule magique simplifiée : `Fy = μy(Fz)·Fz·sin(C·atan(B·α − E·(B·α − atan(B·α))))`, `μy(Fz) = μy0·(1 + pD·(Fz − Fz0)/Fz0)`, `Fz0` = charge statique de la roue. Même forme en longitudinal (`μx0`, `pDx`). Ajustement aux moindres carrés (`scipy.optimize.least_squares`) sur `skidpad` et `longitudinal`. Combiné : ellipse `(Fx/(μx·Fz))² + (Fy/(μy·Fz))² ≤ 1`.

## Dynamique (abscisse curviligne `s`)

États : `v` (m/s), `β` dérive (rad), `r` lacet (rad/s), `n` décalage latéral (+ gauche, m), `ξ` cap relatif à la route (rad). Commandes : `δ` braquage roues (rad), `Fd ≥ 0` effort moteur, `Fb ≤ 0` effort de freinage, `γ` transfert latéral (algébrique). `dt/ds = (1 − n·κ) / (v·cos(ξ + β))`. Équations de Newton-Euler d'un véhicule à quatre roues (Perantoni et Limebeer 2014, éq. 1-6), charges : statique + transfert longitudinal `m·ax·h/L` + transfert latéral `γ` réparti par `rollStiffnessFrontFraction` + appui aéro (ajusté `aero` : `F = c·v²`) ; 3D : `g·cos(slope)·cos(bank)` normal, `−m·g·sin(slope)` longitudinal, `m·g·sin(bank)` latéral (Lot et Biral 2014). Contraintes : `Fd·v ≤ maxDriveForceN(v)·v`, `Fb ≥ −maxBrakeForceN(v)`, freinage réparti par `brakeBiasFront`, `left ≥ n ≥ right`, `|δ| ≤ maxSteerWheelRad/steeringRatio`, ellipse par roue, charges ≥ 0.

## Problème

`min ∫ dt/ds ds + 1e-3·∫ (δ'² + ((Fd + Fb)'/m g)²) ds`, collocation de Legendre degré 3 sur les nœuds de `track.json`, boucle fermée (états et commandes périodiques). Départ : ligne d'axe, vitesse du profil quasi-statique. IPOPT : `tol = 1e-6`, `max_iter = 3000`, solveur linéaire `mumps`. Sortie : `trajectory.json` ([contrat-trajectoire.md](contrat-trajectoire.md)).

## Ajouts du prompt 04 (écarts constatés entre le modèle du contrat et le solveur)

Le modèle de départ (appui `c·v²` entier, transfert de charge des specs, freinage réparti par `brakeBiasFront`) s'écartait de 5 à 25 % du solveur. Causes, dans l'ordre où elles ont été levées ; chaque correction garde la forme du contrat et ajoute un paramètre identifié (`identify`, écrit dans `model.json`).

- **Appui en manœuvre** : mesuré en ligne droite, l'appui du solveur s'effondre en virage et au freinage (carte aéro sensible à l'assiette) : en freinage fort, somme des charges des pneus ≈ poids pour la GT3 R (appui nul), 15 à 25 % de l'appui pour la Mercedes. `model.json["loads"]` : `retentionFront`, `retentionRear` (appui × max(0, 1 − s·A), `A` = intensité de manœuvre √((ax/g)² + (ay_eq/g)²), `ay_eq = γ·t/(2·m·h)`), `deficitFront`, `deficitRear` (perte de charge d'essieu en poids × A : la GT3 R perd jusqu'à 13 % du poids en virage), `longTransferScale` σ (transfert longitudinal σ·m·ax·h/L : 0,57 GT3 R, 0,93 Mercedes). `wheel_loads(..., loads=None)` : sans `loads`, modèle du contrat.
- **Roue intérieure** : la répartition de raideur des specs (barres seules, 0,75 et 0,69) décolle la roue avant intérieure. `identify` identifie la part avant effective (`geometry.rollStiffnessFrontFraction`, spec gardée dans `rollStiffnessFrontFractionSpec`) ; les pneus latéraux sont ajustés sur deux roues de charges inégales (transfert `part · m · ay · h / t` par côté, sur les charges d'essieu mesurées) ; `model.pair_loads` borne la roue intérieure à 0 (somme conservée).
- **Équilibre de lacet** : la part avant de la force latérale au pic dépasse `frontWeightFraction` (couple d'auto-alignement, braquage) : `loads.yawBalanceOffset` + `yawBalanceSteer · ay·L/v²`.
- **Freinage** : l'ABS par essieu tient les deux essieux à leur pic ; la répartition réelle suit les charges, pas `brakeBiasFront`. L'adhérence au freinage est la somme des pics des essieux ; `brakeBiasFront` ne borne plus que le matériel (enveloppe de frein).
- **Enveloppes de force** (`power`) : `m·accélération mesurée ± trainée ajustée`, lissées sur 5 tranches (la somme des forces des pneus ignore des pertes propres à la voiture : GT3 R, 500 à 1 200 N).
- **Réglage conjoint** : la part de roulis et les paramètres de `loads` minimisent le résidu des pneus et l'écart du pic d'ay aux six skidpads (les vitesses de `ggvWarm` à 20 et 50 m/s restent hors de l'identification).

## Validation (`validate`)

`python tools/ai/optimal_lap/cli.py validate <dossier>` : `ggvWarm` de `ident.json` contre l'enveloppe du modèle (`validate.py`, mêmes fonctions que `solve`). `ayMax` : virage stationnaire, chaque essieu fournit sa part de `m·ay` (équilibre de lacet corrigé), charges d'essieu à cet `ay`, pneus à un même angle de dérive ; `axMax` : min(enveloppe moteur, adhérence arrière) − trainée ; `axMin` : −(min(enveloppe de frein, somme des adhérences) + trainée). Écart relatif ≤ 3 % sur `ayMax`, `axMax`, `axMin` à chaque vitesse ; sinon code de retour 1 et tableau des écarts.

## Ajouts du prompt 05 (`mltp.py`)

- États mis à l'échelle (`v/50`, `n/5`, efforts `/m·g`, braquage `/0,1`) ; commandes aux nœuds, linéaires dans l'intervalle ; `γ` (une valeur par point de collocation) est une variable algébrique, `γ = 2·h/t · Fy_pneus` (`t` voie moyenne).
- Variable de commande supplémentaire `ζ` (part avant du freinage) bornée à `brakeBiasFront ± 0,15` ; `Fd` agit sur l'essieu arrière, la force d'un essieu se répartit sur ses roues au prorata des charges ; ellipse par roue écrite sans division (`Fx²/μx² + Fy²/μy² ≤ Fz²`), `Fy` par pneu à dérive commune de l'essieu (formule magique pure).
- Couple de lacet : forces des pneus, différences gauche/droite de `Fx`, plus le terme `loads.yawBalanceOffset / yawBalanceSteer` de `validate` ; pesanteur latérale `−m·g·cos(pente)·sin(dévers)` (repère + à gauche).
- Lissage des `max/min` des charges (`model.smax`, 40 N) pour IPOPT : sans lui, IPOPT oscille (1200 itérations sans converger sur le stade). `validate` garde le calcul exact.
- Enveloppes moteur et frein : contraintes en MX (interpolation linéaire de `model.json["power"]`).
- Continuation si IPOPT échoue : plat sans transfert (γ = 0), puis sans 3D, puis modèle complet.
