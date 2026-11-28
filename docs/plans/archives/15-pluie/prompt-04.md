# Prompt 04 — Adhérence progressive et aquaplanage

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-eau.md](contrat-eau.md), [contrat-pneus.md](contrat-pneus.md).

**But.** Le solveur lit et écrit l'eau : passage continu du sec au mouillé, aquaplanage roue par roue, trajectoire qui sèche sous les roues.

**Fichiers.** Modifiés : `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` (`SimulationSetup.Water`, `TrackWaterState?`, défaut null), `VehicleSimulator.Tires.cs`, `VehicleSimulator.cs` (appel de `Step`/`PublishIfDue` une fois par appel de `Step`), `PhysicsTelemetry.cs` (`AquaplaningLift01`), `src/RacingGame.Session/StageSetup.cs` (création de l'état si `Weather` n'est pas sec). Nouveau : `src/RacingGame.Physics.Headless/WetGripScenarios.cs`.

**Travail.**
1. Une seule projection `Road.Project` par roue et par pas, partagée avec la gomme. Hauteur d'eau au centre du contact (`DepthMeters`, ou `OffRoadDepthMeters` hors bande) affectée aux échantillons de la roue.
2. Asphalte : le poids `TarmacDry` de l'échantillon est partagé en `(1 − w)` sec et `w` `TarmacWet` (hauteur d'eau portée par l'entrée mouillée). Vibreurs, herbe, terre : règle continue du plan 03 avec `w`. Gomme : `GripFactor(material, w, …)`. La règle de calcul de `w` reste en un seul endroit.
3. Avec `Water` : `profile.WaterDepthMeters` est ignoré ; aquaplanage du contrat à la place de la formule actuelle. Sans `Water` : code actuel inchangé.
4. `ApplyWheelPass` pour chaque roue en contact (largeur du pneu, vitesse au sol). La masse chassée n'est pas réinjectée dans les émissions du plan 13, qui la calculent déjà depuis la hauteur d'eau.

**Scénarios (`WetGripScenarios.cs`, Porsche, piste plate synthétique avec route).**
- Freinage 200 → 50 km/h avec ABS, hauteur uniforme imposée : distance strictement croissante pour 0 ; 0,05 ; 0,3 ; 1 mm.
- Avec 2 mm uniformes, rayon constant : accélération latérale à ± 3 % de la même voiture sur `TarmacWet` (cohérence avec l'existant).
- Aquaplanage, slick à 1,95 bar : 3 mm → λ ≥ 0,5 à 95 km/h et ≤ 0,1 à 65 km/h ; 0,5 mm → λ < 0,1 sous 110 km/h. Roues avant à λ 0,6 : couple d'auto-alignement en baisse d'au moins 40 %.
- Ligne droite à 150 km/h sous I 50 : la roue arrière voit moins d'eau que l'avant du même côté.
- Sans `Water` : empreinte du solveur identique (`SolverFingerprintScenarios` inchangé) ; 0 octet par pas avec `Water`.

**Sortie.** scénarios ciblés verts (`RG_ONLY`). Doc : `docs/tire-model.md` (sections humidité et aquaplanage), `docs/force-feedback.md` (allègement par aquaplanage), README physique.

**Hors périmètre.** Pneus pluie (prompt 05), menu.
