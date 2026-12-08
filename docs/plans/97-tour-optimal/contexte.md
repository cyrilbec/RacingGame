# Chantier « tour-optimal » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-08)

- **Symptôme** : le « tour optimal » de l'IA (`OptimalLapSearch`) est 25 % plus lent que ce que la voiture simulée sait faire : Porsche GT3 R à Imola, 128,1 s (README de `RacingGame.AI`, « Mesures »), contre un temps quasi-statique calibré de 99-103 s (cible P1, `docs/calibration-references.md`) et une pole réelle WEC LMGT3 2024 de 1:42,365. La recherche actuelle est un meilleur tour dans un budget, sans optimalité.
- **Demande** : « que ce soit vraiment le tour optimal ».
- **Réussi si** : (mesurable) le tour roulé sur le solveur est à **≤ 2 % du temps théorique** du problème de temps minimal résolu sur le modèle identifié, et c'est un **optimum local** : aucune perturbation de la paramétrisation (décalage de ligne de ±0,25 m par tronçon de 40 m, vitesse de ±1 % par tronçon, point de freinage de ±2 m) ne gagne plus de 0,05 s. Vérifié sur GT3 R / Imola et Mercedes AMG GT3 / Sebring. (En jeu) l'IA à 100 % au plan 96 roule à ce chrono ; à Imola, la GT3 R est dans les 99-103 s.
- **Priorité** : fidélité du tour optimal ; précalcul des 15 couples ≤ 2 h de temps réel (machine de référence 16 cœurs), plan 96 compris (calibrage de la force).
- **Hors périmètre** : optimum global prouvé (impossible sur le solveur complet), usure et carburant sur un relais, pluie (ligne « pluie »), trajectoires de dépassement (plan 96), recalcul en jeu.

## Choix validés par l'utilisateur (2026-12-08)

Approche B (contrôle optimal + apprentissage) ; dépendance Python hors ligne (CasADi, IPOPT) acceptée, ni le jeu ni la suite n'en dépendent ; budget de précalcul 2 h.

## Option retenue et sources

1. **Diagnostic** de l'écart actuel (où se perdent les 26 s).
2. **Identification** d'un modèle à deux voies (double-track) sur le solveur : géométrie et masses des specs, aéro et pneus mesurés (formule magique simplifiée par essieu, sensibilité à la charge, ellipse de frottement), enveloppe moteur et frein mesurée ; validé à 3 % sur le diagramme g-g-v du solveur.
3. **Problème de temps minimal** (MLTP) en abscisse curviligne sur piste 3D, collocation directe, IPOPT : Perantoni et Limebeer, *Optimal control for a Formula One car with variable parameters*, Vehicle System Dynamics 52(5), 2014 ; Lot et Biral, *A curvilinear abscissa approach for the lap time optimization of racing vehicles*, IFAC 2014 ; Christ, Wischnewski, Heilmeier, Lohmann, *Time-optimal trajectory planning for a race car considering variable tyre-road friction coefficients*, Vehicle System Dynamics 59(4), 2021 (outil libre TUM `global_racetrajectory_optimization`, non copié : LGPL).
4. **Suivi à la limite par apprentissage itératif** (ILC) sur la vraie physique : Kapania et Gerdes, *Path tracking of highly dynamic autonomous vehicle trajectories via iterative learning control*, ACC 2015 ; Kapania, Subosits, Gerdes, *A sequential two-step algorithm for fast generation of vehicle racing trajectories*, JDSMC 2016.
5. **Affinage local** sur le solveur (descente par coordonnées sur une paramétrisation par tronçons) et preuve d'optimum local par perturbations.

Écartées : A (réglages de l'existant : quelques % au mieux, l'écart est structurel) ; C seule (CMA-ES sur le solveur : coûteux, part d'une solution à 25 % et peut y rester ; reprise pour l'affinage final).

## Décisions

- 2026-12-08 — Chaîne hors ligne : headless `--export-mltp` (piste, specs, essais d'identification) → Python `tools/ai/optimal_lap/` (identification, MLTP) → headless `--ai-optimal-refine` (ILC, affinage, preuve) → `content/stages/<stage>/ai/<vehicule>.optimal.json`. La suite headless ne lance pas Python : elle lit les fichiers commités.
- 2026-12-08 — Grille de calcul : les nœuds de `DrivableCorridor` (5 m), règle `Curbs`, collocation de Legendre degré 3 ; la sortie est alignée sur ces nœuds.
- 2026-12-08 — L'ancien mode d'`OptimalLapSearch` reste (`OptimalLapMethod.Learning`) au bit près ; le nouveau est `OptimalLapMethod.Trajectory`.
- 2026-12-08 — Plan 96 : son prompt 03 lit `<vehicule>.optimal.json` au lieu de lancer `OptimalLapSearch` (mise à jour de son contrat de données) ; ce plan-ci doit être fusionné avant.

## Pré-mortem

- Modèle identifié optimiste → le critère des 2 % échoue alors que le tour est bon : validation g-g-v à 3 % (prompt 04) avant tout MLTP ; écart par virage rapporté.
- Pneus froids ou surchauffés sur le solveur → identification à température de fonctionnement, échauffement de 2 tours avant ILC.
- ILC instable (oscillations) → filtre Q à phase nulle, gains du contrat, arrêt à 15 itérations, repli sur la meilleure itération.
- Budget de 2 h dépassé → mesure par couple au prompt 10, nombre de balayages d'affinage borné.
- IPOPT non déterministe d'une machine à l'autre → sortie commitée ; la suite ne relance pas l'optimiseur.
