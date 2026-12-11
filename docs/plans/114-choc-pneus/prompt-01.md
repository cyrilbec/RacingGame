# Prompt 01 — Scénario « choc pneus » et mesure de référence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenario-choc.md](contrat-scenario-choc.md).

- Préalable : `git merge origin/main` dans le worktree du plan. Si `simulation.tracksidePhysics` est absent de `src/RacingGame.Physics.Headless/OptionsScenarios.cs`, le plan 113 n'est pas fusionné : `Bloqué (prérequis : plan 113 non fusionné)`, aucun commit.
- Objectif et périmètre : écrire le scénario `ChocPneus` exactement selon le contrat (mise en place, mesures, plages, lignes de sortie), plus la ligne de mesure `ChocPneus rigide`. Aucune modification du solveur ni des données.
- Fichiers de départ : `src/RacingGame.Physics.Headless/TireBarrierScenarios.cs` (`Trial` ~32-58, `Manifest` ~87-123 : pose d'une voiture et chargement du manifeste), `src/RacingGame.Physics.Headless/Bench/RealtimeBench.cs` (~78, configuration Porsche 992), `src/RacingGame.Session/PhysicsSession.TireBarriers.cs` (`TireBarrierCompressions`), `src/RacingGame.Session/StagePackage.cs` (~100) et le paramètre d'option ajouté par le plan 113 sur ce chemin.
- Résultat attendu : le scénario compile et s'exécute ; il échoue aujourd'hui sur au moins une plage (constat attendu, c'est la mesure de référence). Ne pas modifier les plages pour le faire passer.
- Scénarios d'itération : `RG_ONLY=ChocPneus|TireBarrier`. Pas de suite complète à ce prompt.
- Critère de sortie : `ChocPneus` exécuté ; `TireBarrierScenarios` toujours vert ; le compte rendu donne dans « Acquis » les lignes de sortie des deux cas et de `ChocPneus rigide` (pic en g, e, énergie, durée, compression), et la plage qui échoue. Commit du scénario.
