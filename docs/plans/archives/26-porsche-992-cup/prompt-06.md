# Prompt 06 — Package du véhicule

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-rayon.md](contrat-rayon.md), [contrat-physique.md](contrat-physique.md), [contrat-modele.md](contrat-modele.md).

- Objectif : `src/RacingGame.Client/vehicles/porsche_992_gt3_cup/` chargeable en jeu et en headless (sans son ni écran : prompts 07 et 08).
- Fichiers de départ : `vehicles/README.md` (étapes 1 à 8 d'ajout d'un véhicule), `2024_porsche_992_gt3_r/vehicle.json` et `model.tscn` (modèle à suivre), `artifacts/porsche-992-cup/physics-fragment.json` (prompt 04), positions de marqueurs dans « Acquis » (prompt 05), `tools/generate_chassis_probes.py`, `tools/analyze_vehicle_aero.py`, `tools/validate_vehicle_schema.py`.
- `vehicle.json` : `id` `porsche_992_gt3_cup`, `displayName` « Porsche 911 GT3 Cup (992) » ; `physics` = fragment + rayons du contrat (avant 0,325, arrière 0,355) ; `visual.importedWheelRadiusMeters` et `importedFrontWheelRadiusMeters` mesurés sur la GLB ; `chassisGroundProbes` générées ; `chassisCollisionSpheres` de la GT3 R remises à l'échelle de la boîte englobante ; aéro selon la section « Aéro » du contrat physique (surface frontale par `analyze_vehicle_aero.py`) ; `keychain` de la GT3 R (copier `props/`).
- Aides : ni `driverAids` ni `cockpit.abs`/`cockpit.tractionControl`. Vérifier dans `VehicleConfigLoader` que leur absence ne crée aucune aide par défaut et l'affirmer par un cas « 992 Cup sans ABS ni TC » dans `CockpitScenarios.cs` (specs chargées : ABS et TC absents, réglages cockpit correspondants absents). Si le chargeur impose une aide par défaut : `Bloqué (échec : …)`.
- `model.tscn` : comme celui de la GT3 R (`VehicleModelNormalizer.gd`, `Asset`, pivots de roues, `SteeringWheel`, `DriverEye`, `BrakeLight*`).
- `SPECIFICATIONS.md` : sources (mod AC, données Porsche de la 992 GT3 Cup 992.1 du contrat), tableau des valeurs `réel` contre celles du mod, valeurs `repli`, configuration sans ABS ni TC, limites connues (pneu non AC, `aeroMap` de la GT3 R mise à l'échelle).
- Empreinte : ajouter celle de la Cup par `--update-fingerprints`, puis vérifier par `git diff` sur `fingerprints/solver.json` que seule l'entrée de la Cup est ajoutée ; sinon `Bloqué`.
- Import Godot : `./tools/verify-quick.ps1 -ImportAssets` une fois, pour importer la GLB (exception au « Godot au dernier prompt » : la GLB doit être importée pour être chargée).
- Scénarios d'itération : `RG_ONLY="contrat|Empreinte du solveur|porsche_992_gt3_cup"` ; fin de prompt : headless complet.
- Critère de sortie : schéma valide ; contrat et empreinte verts pour les trois voitures ; la Cup apparaît dans le menu (`VehicleCatalog`).
