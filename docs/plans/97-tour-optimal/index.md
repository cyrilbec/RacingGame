# Chantier « tour-optimal » — index

Orchestrateur : Haiku, thinking low

Objectif : un tour optimal de l'IA à ≤ 2 % du temps théorique (contrôle optimal sur modèle identifié) et optimum local prouvé sur le solveur, précalculé pour les 15 couples voiture/circuit, en ≤ 2 h.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 97-tour-optimal

## Règles communes

- Couples de référence : `2024_porsche_992_gt3_r` / `imola_2024` et `mercedes_amg_gt3` / `sebring` ; pneus partis des couvertures (`TireStartConditions.Optimal(in specs, 20f)`, plan 98) dans tout essai et tout tour, sauf `ggv` (pneus froids).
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

- Prompt 01 : Imola GT3 R, pneus partis des couvertures : 126,565 s trouvé contre 120,712 s de quasi-statique de la même ligne (écart 5,9 s). Tronçons les plus coûteux : 3315-3510 m (0,92 s, freinage), 2730-2925 m (0,86 s, appui), 4095-4290 m (0,64 s, freinage), 1560-1755 m (0,46 s, appui), 2340-2535 m (0,39 s, appui). Pertes : freinage 32 %, appui 32 %, sortie 10 %, ligne droite 26 %.
- Prompt 01 : constat principal : les pneus ne limitent pas (adhérence 0,64 avant, 0,74 arrière aux sommets ; 69 °C avant, 84 °C arrière). L'écart vient du suivi de ligne et de vitesse, surtout au freinage et à l'appui (écart de ligne moyen 0,38 m, maximal 3,09 m).
- Prompt 01 : Sebring (Mercedes AMG GT3) : aucun tour valide, spin persistant au nœud 1110 (121,217 s de quasi-statique). Contact de muret confirmé au nœud 1073 (frottement châssis, zone Front, 2878 N, 34,8 m/s), non corrigé.

- Prompt 02 : `--export-mltp` vérifié après le plan 98 : GT3 R / Imola 15,0 s, Mercedes / Sebring 16,7 s (exports dans `artifacts/optimal/`, non commités). Warmup GT3 R : 63 s, pneus 109/89/98/93 °C, `reachedOptimal` vrai, `settled` faux.

- Prompt 03 : le résidu des pneus venait de la température (47 à 165 °C pendant les rampes, grip solveur 0,68-1). L'export porte `tireTempC` et `gripFactor` par échantillon ; `identify` ramène les efforts à la gomme de référence. Résidu RMS ≤ 3,93 % (GT3 R / Imola), ≤ 2,49 % (Mercedes / Sebring).
- Prompt 03 : `ggvWarm.ayMaxMps2` est normalisé ; `validate` dépasse 3 % (GT3 R 6,5 %, Mercedes 10,2 %, `ayMax` presque plat avec la vitesse), à recaler au prompt 04.

- Prompt 04 : l'écart modèle/solveur venait de la mesure (skidpad coupé avant le pic normalisé, gomme à 140-160 °C). Skidpad corrigé et `loads` recalés en multi-départs ; `validate` ≤ 1,7 % (GT3 R et Mercedes), `rollStiffnessFrontFraction` identifiée à 0,40.
- Prompt 04 : réserve : GT3 R à +4,8 % au pic d'identification à 45 m/s (coude entre 48 et 50 m/s), hors des vitesses de `validate` ; à traiter avant le prompt 05 si le solveur l'exige. Les exemples réduits ont besoin d'au moins 10 échantillons de skidpad par vitesse.

- Prompt 05 (décision de l'utilisateur, critère accepté sur Sebring) : Mercedes / Sebring 109,593 s, ratio 0,925 du quasi-statique lissé (118,53 s), donc hors de la borne 0,95-1,02 ; Porsche / Sebring 113,301 s, validate 1,7 %, `Solve_Succeeded`. Imola (courbure lissée) : IPOPT ne converge pas (inf_pr oscille, itération 1052), abandonné. Fenêtre de lissage choisie après avoir vu les quasi-statiques lissés.

- Prompt 06 : types et scénarios de preuve en place ; « ancien mode identique » vert sans recalage (ovale 28,1646 s, spéciale 17,6839 s). Les 6 scénarios sur fichier échouent comme prévu, faute de `.optimal.json` (prompts 08-10). Bornes « référence P1 » refixées à [111 ; 123,1] s d'après le quasi-statique du prompt 01 (120,712 s), comme le prompt le demande. `Replay` (07) et `PerturbedSeconds` (07, 09) restent à implémenter.

- Prompt 07 : mode trajectoire d'`AiDriver` (anticipation de braquage et longitudinale, aperçu 0,1 s), construit depuis `OptimalLapResult.CreateDriver` ou `MltpExport.ReadTrajectory`. Sans trajectoire : identique à `main` aux bits près.
- Prompt 07 : suivi brut de Sebring valide à 72 % de `v_ref` avec 1 m de marge de couloir (décision de l'utilisateur, option 1). À 90 %, le solveur exploite une dérive (β ≈ −5°) que l'anticipation ne reproduit pas : à corriger par l'ILC du prompt 08. Mercedes 151,8 s, RMS 0,27 m ; Porsche 157,3 s, RMS 0,40 m.

## Prompts

- [Prompt 01 — Diagnostic de l'écart actuel](prompt-01.md) — Fait
- [Prompt 02 — Export piste, voiture et essais d'identification](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Outil Python et identification du modèle](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Validation du modèle sur le diagramme g-g-v](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Problème de temps minimal (CasADi, IPOPT)](prompt-05.md) — Fait — dépend de 04 ; critère accepté par l'utilisateur sur Sebring
- [Prompt 06 — Scénarios de preuve (écrits d'abord)](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Pilote à anticipation](prompt-07.md) — Fait — dépend de 06 ; essai en jeu à faire (prompt 08)
- [Prompt 08 — Apprentissage itératif et réconciliation](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Affinage local et preuve d'optimum](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Chaîne complète et 15 couples](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Revue](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 11
