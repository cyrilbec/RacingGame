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
- 2026-12-09 — Plan 98 (pneus thermiques à trois nœuds, couvertures chauffantes) fusionné dans `main` : `OptimalLapSearch` et `MltpIdentificationRuns.Warm` partent des couvertures (`TireStartConditions.Optimal(in specs, 20f)`), bits de l'ancien mode recalés (`de8e7292`), `SolverRevision` 10. Les mesures des prompts 01 à 05 ne valent plus : décision de l'utilisateur, prompts 01 à 06 repassés à faire et réexécutés sur le code existant (reprise, pas de réécriture). L'amendement « solveur v2 » (prompts 13-19) et le prompt 07 de la première exécution sont abandonnés.
- 2026-12-09 — Sebring : le spin du nœud 1110 vient, selon l'utilisateur, du contact du muret en sortie du dernier virage (non modélisé par le solveur MLTP).
- 2026-12-08 — Plan 96 : son prompt 03 lit `<vehicule>.optimal.json` au lieu de lancer `OptimalLapSearch` (mise à jour de son contrat de données) ; ce plan-ci doit être fusionné avant.

## Pré-mortem

- Modèle identifié optimiste → le critère des 2 % échoue alors que le tour est bon : validation g-g-v à 3 % (prompt 04) avant tout MLTP ; écart par virage rapporté.
- Pneus froids ou surchauffés sur le solveur → départ aux couvertures (plan 98), identification à température de fonctionnement, échauffement de 2 tours avant ILC.
- ILC instable (oscillations) → filtre Q à phase nulle, gains du contrat, arrêt à 15 itérations, repli sur la meilleure itération.
- Budget de 2 h dépassé → mesure par couple au prompt 10, nombre de balayages d'affinage borné.
- IPOPT non déterministe d'une machine à l'autre → sortie commitée ; la suite ne relance pas l'optimiseur.

## Première exécution (avant le plan 98, pneus froids)

Mesures caduques, gardées pour comparaison :

- Prompt 01 : Imola GT3 R, tour rejoué 126,6 s contre 120,0 s de quasi-statique sur la même ligne (écart 6,6 s) ; pertes freinage 32 %, appui 32 %, sortie 13 %, ligne droite 24 %.
- Prompt 01 : pneus froids (32 °C avant, 36 °C arrière) ; la voiture suit sa ligne (écart 0,38 m) mais n'utilise que ~98 % de l'adhérence quasi-statique.
- Prompt 01 : Sebring Mercedes sans tour valide (spin au nœud 1110 pour tous les candidats), non investigué ; à traiter avant le prompt 02.
- Prompt 02 : `--export-mltp` écrit `track.json`, `vehicle.json`, `ident.json` en ≈ 16 s par couple ; pneus stabilisés vers 35 °C, jamais dans leur plage optimale (65 °C et plus), plafond mesuré à 40 °C.
- Prompt 02 : Imola n'a pas de courbure importée (`RoadFrame.Curvature` = 0) : courbure = variation du cap sur deux pas ; Sebring tourne dans le sens horaire (courbure intégrée −2π).
- Prompt 06 : « ancien mode identique » fige l'ovale à 27,370490501535023 s et la spéciale en ligne à 17,885482395172428 s ; 6 scénarios échouent (fichier `.optimal.json` absent), attendu. Le rejeu et la perturbation lèvent `NotImplementedException` jusqu'aux prompts 07 et 09.
- Prompt 06 : `OptimalTrajectoryFile.ComputeSourceHash` = SHA-256 de `vehicle.json`, `stage.json` et `AlgorithmRevision` (1) ; à aligner si le plan 96 change l'empreinte.
- Prompt 05 : `cli.py solve <dossier>` écrit `trajectory.json` (identique au bit près) ; GT3 R / Imola 97,08 s en 220 s (550 itérations, 8 fils via `MLTP_THREADS`), Mercedes / Sebring 110,66 s en 131 s. Écart au tour de 126,6 s du prompt 01 : attendu avec le pilote réel, à traiter au prompt 07.
- Prompt 05 : IPOPT ne converge qu'avec max/min des charges lissés (`model.smax`, 40 N) ; `ζ` (part avant du freinage) borné à `brakeBiasFront ± 0,15` ; `ax`, `ay` du fichier = efforts pneus / m (repère véhicule).
- Prompt 04 : écarts g-g-v ≤ 2,1 % partout (référence `ggvWarm`, pneus chauds) ; ax± ≤ 0,3 %. Le modèle ne tient que avec `model.json["loads"]` (rétention d'appui, pertes, ABS par essieu) : le prompt 05 doit reprendre `wheel_loads(..., loads)`, `pair_loads` et un freinage non réparti par `brakeBiasFront`.
- Prompt 04 : exemples réduits dans `tools/ai/optimal_lap/examples/` (≈28 Ko chacun) ; `cli.py validate` sort en 1 au-delà de 3 %. Export passé à ≈25 s par couple (`ggvWarm`, `power`, skidpad 65 m/s).
- Prompt 03 : `tools/ai/optimal_lap/` épinglé (Python 3.15, `casadi==3.8.2`, `numpy==2.5.5`, `scipy==1.18.1`, `pytest==9.2.0`) ; ajustement par essieu, deux roues de charge égale (Fz/2, Fy/2).
- Prompt 03 : résidu RMS pneus ≤ 5 % ; longitudinal avant mal contraint (données de freinage seules, C et pD aux bornes sur Imola). `model.json` stocke enveloppes moteur et frein lissées (moyenne glissante 5 pas) et brutes ; aéro `F = c·v²` ajusté (résidu jusqu'à 7 %).
