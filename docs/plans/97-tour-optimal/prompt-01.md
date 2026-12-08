# Prompt 01 — Diagnostic de l'écart actuel

Modèle : Sonnet, thinking medium

- Objectif : expliquer où se perdent les ~26 s du tour « optimal » actuel de la GT3 R à Imola (128,1 s) face au profil quasi-statique (99-103 s). Aucun code de production modifié.
- Fichiers de départ : `src/RacingGame.AI/OptimalLapSearch.cs` (`Run` ~143), `src/RacingGame.AI/LapSimulation.cs` (`LapNodeStats` ~24, `LapRun` ~43), `src/RacingGame.Physics.Headless/OptimalLapScenarios.cs` (`VerifyImola`), `HeadlessOptions.cs` (`--ai-lap`, `--ai-mode optimal`).
- Ajouter l'option headless `--ai-diagnose --vehicle <id> --stage <id>` (`src/RacingGame.Physics.Headless/OptimalLapDiagnosis.cs`) : rejoue le meilleur tour d'`OptimalLapSearch` (options par défaut) et écrit `artifacts/optimal/diagnose-<stage>-<vehicule>.csv` (par nœud : vitesse réelle, cible, profil quasi-statique, écart de ligne, utilisation d'adhérence avant/arrière, températures, gaz, frein, braquage), puis affiche un résumé : temps perdu par tronçon de 200 m (Σ Δs·(1/v − 1/v_qss)), classé, et la part des pertes en freinage, en appui, en sortie de virage et en ligne droite ; température moyenne des pneus ; utilisation d'adhérence moyenne aux sommets de virage.
- Lancer sur GT3 R / Imola et Mercedes AMG GT3 / Sebring.
- Scénarios d'itération : aucun (outil seul) ; build headless.
- Critère de sortie : dans « Acquis » (3 lignes) : les chronos, les 5 tronçons les plus coûteux et la répartition des pertes en % (freinage / virage / sortie / ligne droite), avec le constat principal (ligne, pilote, pneus).
