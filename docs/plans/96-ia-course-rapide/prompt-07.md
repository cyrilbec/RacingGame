# Prompt 07 — Vue du trafic pour les pilotes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-trafic.md](contrat-trafic.md), [contrat-course.md](contrat-course.md).

- Objectif : `TrafficCar`, `TrafficSnapshot` rempli au début de chaque pas dès qu'il y a un adversaire, `DriverObservation.Traffic` et `CarIndex` renseignés pour le joueur et chaque adversaire. Aucun pilote ne l'utilise encore : résultats identiques au bit près.
- Fichiers de départ : `src/RacingGame.Session/DriverObservation.cs` (record ~14, `FromState` ~17), `src/RacingGame.Session/PhysicsSession.cs` (`AdvanceCore` ~68), `src/RacingGame.Session/OpponentWorkers.cs` (`StepOpponent` ~168, parallèle ~293), `src/RacingGame.Session/Race/RaceTracker.cs` (stations ; en pratique, le suivi tourne sans phase de course pour fournir les stations). Longueur et largeur : `VehicleSpecs` (empattement + porte-à-faux, ou dimensions de collision existantes, `grep -n "Length\|Width" src/RacingGame.Physics/Contracts/VehicleSpecs.cs`).
- Scénarios (`CourseScenarios.cs`) :
  - « course : instantané du trafic » : 4 voitures ; le pilote espion de l'adversaire 2 lit au pas n les positions du pas n − 1 exactes ; `CarIndex` correct ; `LateralMeters` du bon signe (voiture à gauche de l'axe > 0).
  - « course : trafic séquentiel = parallèle » : 8 adversaires, 20 s, travailleurs 0 puis 4 : empreintes égales.
  - « course : trafic 0 allocation » : 0 octet par pas.
- Scénarios d'itération : `RG_ONLY=course :|adversaires`.
- Critère de sortie : scénarios verts ; banc `adversaires : coût` sans `FAIL`.
