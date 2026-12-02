# Prompt 06 — Empreinte, portée, grappes et journal

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-grappes.md](contrat-grappes.md).

- Préalable : si « Acquis » du prompt 04 porte `Décision : cible atteinte`, ne rien modifier ; rendre `Fait — sans objet`.
- Objectif et périmètre : remplacer les squelettes du prompt 05 par le comportement du contrat. La phase des adversaires reste en série (le prompt 07 ajoute les travailleurs).
- Fichiers de départ :
  - `src/RacingGame.Physics/Track/TrackRubberState.cs` (~l.26-98) et `RubberGrid.cs` (`Sample` ~l.73-82, `Splat` ~l.76-99, cellule ~l.41) ;
  - `src/RacingGame.Physics/Track/TrackWaterState.cs` (`_stationStep` ~l.58, `DepthMeters` ~l.358-366, `ApplyWheelPass` ~l.372-402) ;
  - `src/RacingGame.Physics/VehicleSimulator.Water.cs` (`_wheelRoad` ~l.13-15, ~l.58-64) ;
  - `src/RacingGame.Physics/Track/RoadFrame.cs` (`Curvature`) ;
  - `src/RacingGame.Session/PhysicsSession.cs` (`ConfigureTrackRubber`, `ConfigureTrackWater`, `AdvanceOpponents`) ;
  - squelettes du prompt 05 (noms dans « Acquis »).
  - Le sous-agent ne cherche rien d'autre.
- À faire :
  1. `AccessReachMeters` : écrire la formule d'après le code (la justifier en commentaire). Couvrir écritures et lectures, `Sample` compris.
  2. `ReadFootprint` : contacts monde de la dernière étape et `OffGrid`.
  3. `OpponentClusters.Build`, avec union-find sur tableaux préalloués.
  4. Journal `_wheel`.
  5. Journal : la session journalise toujours les adversaires et rejoue après eux.
  6. Ordre d'exécution :
     - avec `workers > 0`, la session forme les grappes à chaque pas et exécute, sur le seul thread de simulation, grappe par grappe puis par indice ;
     - avec `workers == 0`, ordre des indices, comme avant.
- Scénarios intouchables : ne pas modifier `ParallelismeScenarios.cs`, `AdversairesScenarios.cs`, `PasLegerScenarios.cs`, `fingerprints/` ni leurs seuils. Un seuil faux donne `Bloqué (échec : …)`.
- Égalité au bit : le scénario 3 compare `(0)` (ordre des indices) et `(4)` (ordre des grappes). Leur égalité valide la règle des grappes avant tout thread. Vérifier aussi `RG_ONLY=solo identique|indépendantes|instantané`.
- Scénarios d'itération : `RG_ONLY=grappes|portée d'accès|adversaires|eau|gomme` ; fin de prompt : headless complet. Seul échec attendu : `ParallelOpponentSteps > 0` du scénario 3.
- Acquis proposés : valeurs de `AccessReachMeters` (gomme, eau) et de K sur la spéciale de référence ; nombre de grappes au départ groupé du scénario 3.
- Critère de sortie : scénarios 1, 2, 4 et 5 réussis ; scénario 3 identique au bit, en échec seulement sur `ParallelOpponentSteps`.
