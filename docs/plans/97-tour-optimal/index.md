# Chantier « tour-optimal » — index

Orchestrateur : Haiku, thinking low

Objectif : un tour optimal de l'IA à ≤ 2 % du temps théorique (contrôle optimal sur modèle identifié) et optimum local prouvé sur le solveur, précalculé pour les 15 couples voiture/circuit, en ≤ 2 h.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 97-tour-optimal

## Règles communes

- Couples de référence : `2024_porsche_992_gt3_r` / `imola_2024` et `mercedes_amg_gt3` / `sebring`.
- Python seulement hors ligne (`tools/ai/optimal_lap/`) : jamais appelé par la suite headless ni par le jeu.
- `OptimalLapMethod.Learning` (défaut) et `AiDriver` sans trajectoire : identiques au bit près à `main`.
- Fichiers `.optimal.json` écrits seulement par `--ai-optimal-refine` ; `artifacts/` jamais commité.
- Validation : règle de `AGENTS.md` ; `RG_ONLY` et `pytest` par prompt, complet au prompt 12.

## Contrats figés

- [contrat-export.md](contrat-export.md) : `--export-mltp`, `track.json`, `vehicle.json`, `ident.json`.
- [contrat-modele.md](contrat-modele.md) : modèle à deux voies, pneus, problème de temps minimal, validation.
- [contrat-trajectoire.md](contrat-trajectoire.md) : `trajectory.json`, `.optimal.json`, `OptimalTrajectory`.
- [contrat-pilote-ff.md](contrat-pilote-ff.md) : anticipation, apprentissage itératif, affinage local.
- [contrat-preuve.md](contrat-preuve.md) : scénarios de preuve et budget.

## Acquis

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

## Prompts

- [Prompt 01 — Diagnostic de l'écart actuel](prompt-01.md) — Fait
- [Prompt 02 — Export piste, voiture et essais d'identification](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Outil Python et identification du modèle](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Validation du modèle sur le diagramme g-g-v](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Problème de temps minimal (CasADi, IPOPT)](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Scénarios de preuve (écrits d'abord)](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Pilote à anticipation](prompt-07.md) — À faire — dépend de 06 — essai en jeu
- [Prompt 08 — Apprentissage itératif et réconciliation](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Affinage local et preuve d'optimum](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Chaîne complète et 15 couples](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Revue](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 11
