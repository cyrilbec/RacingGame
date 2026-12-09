# Prompt 01 — Diagnostic de l'écart actuel

Modèle : Sonnet, thinking medium

- Objectif : expliquer où se perd l'écart entre le tour « optimal » actuel de la GT3 R à Imola et le profil quasi-statique de sa ligne (première exécution, pneus froids : 126,6 s contre 120,0 s). Aucun code de production modifié.
- Reprise (après le plan 98) : `--ai-diagnose` et `OptimalLapDiagnosis.cs` existent : les relancer, sans réécrire ; `OptimalLapSearch` part déjà des couvertures. Ajouter au résumé la température moyenne des pneus par essieu et la part du tour passée dans leur plage optimale. Sebring : si le spin persiste (nœud 1110 à la première exécution), la cause signalée par l'utilisateur est le contact du muret en sortie du dernier virage ; la confirmer (nœud, contact), sans corriger.
- Fichiers de départ : `src/RacingGame.AI/OptimalLapSearch.cs` (`Run` ~143), `src/RacingGame.AI/LapSimulation.cs` (`LapNodeStats` ~24, `LapRun` ~43), `src/RacingGame.Physics.Headless/OptimalLapScenarios.cs` (`VerifyImola`), `HeadlessOptions.cs` (`--ai-lap`, `--ai-mode optimal`).
- Ajouter l'option headless `--ai-diagnose --vehicle <id> --stage <id>` (`src/RacingGame.Physics.Headless/OptimalLapDiagnosis.cs`) : rejoue le meilleur tour d'`OptimalLapSearch` (options par défaut) et écrit `artifacts/optimal/diagnose-<stage>-<vehicule>.csv` (par nœud : vitesse réelle, cible, profil quasi-statique, écart de ligne, utilisation d'adhérence avant/arrière, températures, gaz, frein, braquage), puis affiche un résumé : temps perdu par tronçon de 200 m (Σ Δs·(1/v − 1/v_qss)), classé, et la part des pertes en freinage, en appui, en sortie de virage et en ligne droite ; température moyenne des pneus ; utilisation d'adhérence moyenne aux sommets de virage.
- Lancer sur GT3 R / Imola et Mercedes AMG GT3 / Sebring.
- Scénarios d'itération : aucun (outil seul) ; build headless.
- Critère de sortie : dans « Acquis » (3 lignes) : les chronos, le profil quasi-statique de la ligne en s (repris par les prompts 05 et 06), les 5 tronçons les plus coûteux et la répartition des pertes en % (freinage / virage / sortie / ligne droite), avec le constat principal (ligne, pilote, pneus).
