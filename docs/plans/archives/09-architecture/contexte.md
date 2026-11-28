# Chantier « architecture » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Bilan

- **Lignes `VehicleSimulator*.cs`** (`src/RacingGame.Physics`) : avant (`f0e4136`, prompt 01) 3 273 lignes en 15 fichiers ; après 2 109 en 12 fichiers, dont `VehicleSimulator.cs` 584 → 579. Les 6 classes de `Simulation/` totalisent 1 336 lignes ; l'ensemble passe à 3 445 (en-têtes, usings et contrats ajoutés).
- **Composants créés** (`Simulation/`, `internal sealed`) : `PowertrainModel` (avec `.Drivetrain`), `GearboxModel`, `DriverAidsModel`, `AerodynamicsModel`, `VehicleSystemsModel`. Côté client : `CockpitCameraSettings`, `CommandGates`, `VehicleAssembler`, `StudioBankLocator`, `WorldEnvironmentBuilder`, et les partiels `VehicleView.Cockpit/Dashboard/Wheels`, `ControlsHost.Driving`.
- **Allocations** : 0 octet par pas avant et après, deux véhicules, 400 et 1 000 Hz.
- **Temps par pas** (µs, une mesure par configuration, machine de dev, bruit de quelques pour cent) :

| Véhicule | Fréquence | Avant (`f0e4136`) | Après (`HEAD`) |
|---|---|---|---|
| 992 GT3 R | 400 Hz | 14,98 | 15,50 |
| 992 GT3 R | 1 000 Hz | 10,68 | 10,42 |
| AMG GT3 | 400 Hz | 8,68 | 8,44 |
| AMG GT3 | 1 000 Hz | 8,71 | 8,76 |

- **Empreintes** : identiques (scénario `SolverFingerprintScenarios` passé avant et après, référence `fingerprints/solver.json` inchangée).
- **Validation** : `./tools/verify-quick.ps1` complet, code de retour 0 (Godot disponible).
- **Essais en jeu** : à faire par l'utilisateur sur la branche (conduite, cockpit, HUD, retour de force).

## Objectif

L'architecture des projets est saine : aucune dépendance circulaire, Godot confiné au client, contrat du solveur minimal (`IVehicleSimulation`). La dette est à l'intérieur des projets :

- `VehicleSimulator` fait tout : environ 3 400 lignes en 15 fichiers `partial` et environ 124 champs d'état partagés. Le découpage en fichiers ne sépare pas les responsabilités : aucun sous-système n'est testable ni remplaçable seul.
- Des valeurs par défaut sont dupliquées : couples de freinage `?? 760f` / `?? 560f` à quatre endroits (client et solveur), seuils d'alarme `112f` / `145f` recopiés dans le client alors que `VehicleSystemSpecs` les définit déjà ; le client recalcule la répartition de freinage.
- Trois classes du client sont trop grosses : `ControlsHost` (992 lignes, 64 champs), `VehicleView` (842 lignes), `RacingGameRoot` (515 lignes, 34 champs).
- `docs/ARCHITECTURE.md` ne suit plus le code : la référence `Physics.Headless → AI` manque au tableau et au diagramme, `AI` est absent du diagramme.

Résultat attendu : **comportement identique au bit près** pour tous les véhicules et fréquences, aucune allocation supplémentaire par pas, API publique de `VehicleSimulator` inchangée, sous-systèmes extraits dans des classes qui possèdent leur état.

## Faits établis (2026-11-27)

Champs de `VehicleSimulator` par fichier et lectures depuis un autre fichier `partial` :

| Fichier | Lignes | Champs | Lus ailleurs |
|---|---|---|---|
| `VehicleSimulator.cs` (cœur) | 584 | 36 | 30 (roues, pneus, suspension) |
| `Tires` | 471 | 6 | 5 |
| `Aerodynamics` | 354 | 9 | 4 (cœur, `Contract`) |
| `Chassis` | 310 | 0 | — |
| `Drivetrain` | 300 | 10 | 1 |
| `Suspension` | 217 | 3 | 3 |
| `DriverAids` | 198 | 11 | 5 (`_tractionTorqueFraction` lu par `Engine`, `SteeringCues`, `Systems`) |
| `Engine` | 189 | 11 | 4 |
| `SteeringCues` | 181 | 10 | 0 |
| `Shifting` | 163 | 8 | 4 (vers `Drivetrain`, `Engine`) |
| `Systems` | 162 | 8 | 3 (`_fuelKg` lu par `Fuel`) |
| `Steering` | 137 | 8 | 5 |
| `Fuel` | 78 | 4 | 0 |

Des sous-systèmes sont déjà des objets (`_engineDynamics`, `_engineLimiter`, `_pitCap`, `_chassis`, `_bodyResponse`) : le chantier prolonge cette direction.

Conflits avec les plans actifs : le plan [07](../archives/07-ffb-physique-pure.md) réécrit `VehicleSimulator.SteeringCues.cs`, le plan [08](../08-cinematique-suspension/index.md) modifie `VehicleSimulator.Steering.cs` et la suspension. Ce chantier ne touche donc ni aux indices de direction, ni à la direction, ni à la suspension, ni aux pneus (voir « Suite »). Le plan [04](../archives/04-mercedes-amg-gt3.md) touche le client (`RacingGameRoot`, véhicules) : rebaser avant les prompts 07 et 08.

## Décisions

- **Pas de renommage de `RacingGame.Physics`.** Le projet contient aussi des dynamiques de présentation (`Presentation/`), le tableau de bord et `TripleBuffer` ; il joue le rôle de noyau déterministe. Le renommage touche tous les `using` et les références sans gain fonctionnel. Documenter ce rôle dans `src/RacingGame.Physics/README.md` au prompt 09.
- **`FreeCameraRig` reste dans `RacingGame.Controls`** : sans dépendance à Godot, il est vérifié par `ControlsScenarios` en headless.
- **Pas de framework de test.** Le runner headless et `RG_ONLY` restent l'outil de validation.

## Suite (hors de ce chantier)

Après les plans 07 et 08 : extraire les indices de direction (`SteeringCues`), la direction, la suspension et les pneus, puis regrouper l'état par roue du cœur (`_wheelAngularSpeed`, `_suspensionCompression`, glissements, saturation) dans un état de roue. Ces parties concentrent la plupart des lectures croisées (30 des 36 champs du cœur) : à planifier une fois l'empreinte du prompt 01 en place.
