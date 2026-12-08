# Prompt 08 — Apprentissage itératif et réconciliation

Modèle : Sonnet, thinking high (stabilité de l'apprentissage itératif)

Contrats à lire : [contrat-pilote-ff.md](contrat-pilote-ff.md), [contrat-trajectoire.md](contrat-trajectoire.md).

- Objectif : `IterativeLearning` et la commande headless `--ai-optimal-refine --vehicle <id> --stage <id> --trajectory <trajectory.json>` (sans l'affinage local, prompt 09) qui écrit `content/stages/<stage>/ai/<vehicule>.optimal.json` (`localOptimality.sweeps` = 0).
- Fichiers de départ : `src/RacingGame.AI/LapSimulation.cs` (relevés par nœud, `LapNodeStats`), `src/RacingGame.AI/TrajectoryFeedforward.cs` (prompt 07), `src/RacingGame.AI/OptimalTrajectoryFile.cs` (prompt 06). Simulations parallèles comme `OptimalLapSearch` (résultat indépendant du parallélisme).
- Lancer sur GT3 R / Imola et Mercedes / Sebring ; rapporter par itération : temps, RMS(e), RMS(ev), tour valide.
- Ne pas modifier les seuils des scénarios du prompt 06 ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=tour optimal`.
- Critère de sortie : « écart au théorique » vert pour les deux couples (sinon `Bloqué` avec l'écart et les 5 tronçons les plus coûteux) ; fichiers des deux couples commités.
