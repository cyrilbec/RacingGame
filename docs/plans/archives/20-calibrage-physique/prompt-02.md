# Prompt 02 — Banc de tenue de route (ISO 4138, ISO 7401)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-banc.md](contrat-banc.md).

- Objectif et périmètre : écrire `HandlingBench` (gradient de sous-virage à rayon constant et à vitesse constante, échelon de braquage) et `CalibrationBenchSetup`, exactement selon le contrat. Mesure seulement : aucun véhicule ni code de `RacingGame.Physics` modifié.
- Fichiers de départ : `src/RacingGame.Physics.Headless/WetGripScenarios.cs` (`Road`, `Water`, `Frozen`, `Sim` ~l.30-45 ; `LateralPeak` ~l.109-136 pour le correcteur de cercle et a_y) ; `WetTireScenarios.cs` (sélection du composé `wet` uniquement) ; `Program.cs` (forme des appels `Run(...)`, ~l.170-580 ; `VehicleManifest`, `LoadSpecs`). Le lacet et la vitesse viennent de `VehicleRenderSnapshot` / `PhysicsTelemetry` (lire leurs membres, rien d'autre).
- Fichiers à écrire : `src/RacingGame.Physics.Headless/HandlingBench.cs`, `CalibrationBench.Setup.cs` ; enregistrement dans `Program.cs` du scénario `banc réel : <véhicule>` pour les trois dossiers du contrat (partie tenue de route : formule de K sur le cas de référence, résultats finis, K sec R 40 m identique au bit sur deux exécutions).
- Rapport : ajouter l'option CLI `--calibrate-real <véhicule> [--group dry|wet|qss]` ; pour l'instant le groupe `dry` affiche K (R 40 m, 150 km/h), a_y max et l'échelon (100 km/h, 0,4 g) au format `REF` si `CalibrationTargets` existe, sinon en clair, puis la ligne `DUREE`. Les groupes `wet` et `qss` affichent « à venir ».
- Pièges : cadence 1000 Hz, pas 400 ; braquage volant / `SteeringRatio` pour δ ; K en °/g (conversion rad → deg à la fin seulement) ; virage à gauche ; la Cup n'a pas d'antipatinage (le PI des gaz doit rester stable sans lui).
- Scénarios d'itération : `RG_ONLY="banc réel"` ; fin de prompt : headless complet.
- Critère de sortie : scénario `banc réel` vert pour les trois voitures ; Acquis : K R 40, K 150, T90 lacet, dépassement, pour chaque voiture (valeurs brutes, sans jugement).
