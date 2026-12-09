# Contrat — trajectoire optimale et résultat raffiné

Lu par les prompts 05, 06, 07, 08, 09, 10. Un prompt peut ajouter, pas renommer.

## `trajectory.json` (sortie de `mltp.py`)

`{ "schemaVersion":1, "stageId", "vehicleId", "theoreticalLapSeconds", "solverStatus", "nodes":[ { "s", "n", "v", "beta", "r", "xi", "delta", "fd", "fb", "ax", "ay" } ] }`, un nœud par nœud de `track.json` ; unités SI, signes du [contrat-modele.md](contrat-modele.md).

Précisions (prompt 05) : `vehicleId` = nom du dossier de travail ; `fd` et `fb` en N (`fb` ≤ 0) ; `ax = (fd + fb − traînée)/m` et `ay = Fy des pneus (repère véhicule)/m`, en m/s² ; `solverStatus` = statut IPOPT ; `theoreticalLapSeconds` = quadrature de Gauss de `dt/ds`. Le fichier ne contient ni durée ni journal (identique au bit près d'une résolution à l'autre).

## Résultat raffiné : `content/stages/<stage>/ai/<vehicule>.optimal.json`

Écrit par `--ai-optimal-refine`, lu par `OptimalTrajectoryFile` (`src/RacingGame.AI/OptimalTrajectoryFile.cs`) :

- `schemaVersion`, `stageId`, `vehicleId`, `sourceHash` (même empreinte que le plan 96 : `vehicle.json`, `stage.json`, révision d'algorithme), `solverRevision`.
- `theoreticalLapSeconds` (MLTP), `lapSeconds` (tour roulé sur le solveur, pneus partis des couvertures `TireStartConditions.Optimal(in specs, 20f)`, lancé après 2 tours d'échauffement), `gapToTheoretical` (= lapSeconds / theoreticalLapSeconds − 1).
- Par nœud : `lineOffsetsMeters` (ligne suivie, relative à l'axe), `targetSpeedMps`, `steerFeedforwardRad` (au volant), `longitudinalFeedforward` (−1 frein … +1 gaz), `referenceCurvature` (1/m).
- `capability` (comme `DriverCapability`), `pace` = 1.
- `localOptimality` : `{ "sweeps", "segmentMeters":40, "lineStepMeters":0.25, "speedStep":0.01, "brakeStepMeters":2, "bestImprovementSeconds" }` du dernier balayage.

## Types C#

- `public sealed record OptimalTrajectory` (champs ci-dessus) et `OptimalTrajectoryFile.Load/Save` (`System.Text.Json` source-généré).
- `public enum OptimalLapMethod { Learning, Trajectory }` dans `OptimalLapOptions.Method` (défaut `Learning` : comportement actuel au bit près).
- `OptimalLapResult` gagne `OptimalTrajectory? Trajectory` ; `CreateDriver` rend le pilote à anticipation quand il est présent.

## Suivi brut du `trajectory.json` (prompt 07)

`AiDriver(in specs, OptimalTrajectory, corridor, speedFactor)` rejoue une trajectoire avec anticipation ; `MltpExport.ReadTrajectory` (côté outil) transforme `trajectory.json` en `OptimalTrajectory` (ligne `−n`, braquage `δ·SR`, commande `(fd + fb)` rapportée à l'effort possible à cette vitesse, traînée tirée de `ax`). Le scénario « tour optimal : suivi brut » est mesuré sur Sebring à 72 % de `v_ref` (0,75 échoue, 90 % sort de la piste : le solveur exploite une dérive, β ≈ −5°, que l'anticipation ne reproduit pas sous `v_ref`), avec une marge de couloir de 1 m à l'intérieur de chaque limite, propre à ce contrôle (la ligne du solveur longe les limites). L'écart au modèle se corrige à l'apprentissage itératif (prompt 08).
