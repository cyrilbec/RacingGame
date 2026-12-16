# RacingGame.Harness

Bibliothèque partagée des scénarios de test, des bancs et des outils de calibrage (plan 125). Elle n'a pas de `Main` : elle est référencée par [`RacingGame.Physics.Headless`](../RacingGame.Physics.Headless/README.md) (suite de contrôles) et par [`RacingGame.DevTools`](../RacingGame.DevTools/README.md) (outils en ligne de commande).

Contenu : environnement headless (`HeadlessEnvironment`), chargement des packages et circuits (`HarnessLoader`, `VehiclePackages`), pilote scripté et pilote de tour (`ScriptedDriver`, `LapDriver`), piste plate (`FlatTrack`), bancs de limite et de manipulation (`HandlingBench*`), bancs de calibrage (`CalibrationBenchSetup`, `CalibrationScenarios`, `CalibrationReport`, `CalibrationTargets`), mesures de dégâts et de caisse, cartes de gomme et de drainage, export MLTP.

Règle de placement :

- un type utilisé par la suite de contrôles ou par un outil va ici ;
- un outil qui ne fait que produire un rapport ou un fichier, sans contrôle, va dans `RacingGame.DevTools` ;
- le solveur ne dépend jamais de Harness : la dépendance va de Harness vers `RacingGame.Physics` (`InternalsVisibleTo` de Physics vers Harness, exemption RG2001).

Aucun exécutable, aucune donnée de jeu ici : les données restent dans `content/`.
