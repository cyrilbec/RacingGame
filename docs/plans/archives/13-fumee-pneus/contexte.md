# Chantier « fumée des pneus » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-28)

- La poussière actuelle est décidée par le client : `WheelDust.UpdateEmission` (seuil sur le glissement longitudinal seul, vitesse / 8 m/s) et requête `ITrackQuery` faite par `VehicleView.Wheels.cs` (`dustWeight`). C'est une règle de simulation dans le client, contraire à `docs/ARCHITECTURE.md`. Il n'existe aucune fumée de gomme.
- Le solveur a déjà, dans `ComputeTireForces`, tout ce que demande l'émission : puissance de glissement `tireSlipHeating` (W), vitesses de glissement, charge, température de bande après échauffement, composition de l'empreinte par `SurfaceType` avec hauteur d'eau.
- `VehicleSimulator.Tires.cs` fait 471 lignes (plafond 500) : le modèle doit être un composant séparé.
- Plan 03 (surfaces hors piste, non commencé) : son prompt 01 remplace `SurfaceType` (ajoute Grass, Sand, Curb ; retire Mud, Snow, Ice). Son prompt 05 (projections et poussière calculées dans le client) recouvrait ce plan.
- Plan 02 (gomme et traces) : son prompt 04 recalcule une puissance de glissement côté session à partir de la télémétrie ; il pourra lire `WheelTelemetry.Emission` ou la puissance du modèle.

## Ordres de grandeur (contrat initial, Porsche, empreinte d'environ 0,15 × 0,30 m)

- Blocage à 50 m/s : P ≈ 300 kW, t_c = 0,2 s, ΔT éclair ≈ 1 700 K : fumée saturée.
- ABS (glissement 10 %) : ΔT ≈ 20 K : pas de fumée.
- Burnout à l'arrêt : P ≈ 70 kW, t_c ≈ 7 ms, ΔT ≈ 80 K au-dessus d'une bande à 150-180 °C : fumée partielle à pleine.
- Mouillé, 1 mm à 50 m/s : l'eau qui arrive sous l'empreinte absorbe environ 39 MW avant de s'évaporer : vapeur, pas de fumée. Burnout mouillé à l'arrêt : l'eau se renouvelle lentement (`τ_refill`), d'où vapeur puis fumée.

## Décisions

- 2026-11-28 : calcul dans le solveur, pas dans la session. La température de bande et la composition de l'empreinte n'existent pas dans la télémétrie, et la demande est « entièrement calculée par la physique ».
- 2026-11-28 : publication de compteurs cumulés plutôt que de débits. Pas de perte quand le client saute des publications, et résultat identique de 400 à 4 000 Hz et en rejeu.
- 2026-11-28 : l'émission n'alimente pas l'usure, donc aucune rétroaction et une empreinte stable. Le scénario de blocage borne seulement la masse de fumée par la masse arrachée par le plat.
- 2026-11-28 : aucun champ de manifeste au départ (constantes `Default*` uniques). Les propriétés de surface rejoindront le catalogue du plan 03.
- 2026-11-28 : le prompt 05 du plan 03 est retiré au profit de ce plan. Son prompt 01 reçoit une ligne pour adapter la table d'émission.

## Suite possible

- Pneus sales après une sortie (plan 03) : terre perdue sur la piste, donc poussière sur bitume.
- Propriétés de la gomme par composé dans le manifeste, si deux voitures doivent fumer différemment.
- Vent et sillage aérodynamique appliqués aux particules.
