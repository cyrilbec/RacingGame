# Physique du véhicule

Vue d’ensemble du solveur `RacingGame.Physics`. Les détails de chaque sous-système sont dans les documents liés ; ce fichier fixe le cadre commun : pas de temps, unités, champs du manifeste et constantes codées en dur.

## Pas de temps et intégration

- La session appelle `IVehicleSimulation.Step` à pas fixe : 2,5 ms à 400 Hz (défaut), 1,25 ms à 800 Hz, 1 ms à 1 000 Hz. Le pas effectif est `PhysicsSession.Rate` ; les constantes `PhysicsSession.Default*` ne désignent que la valeur par défaut.
- Pour un appel à `Step` plus long, le solveur découpe en sous-pas de 2,5 ms au maximum ([détails](../src/RacingGame.Physics/README.md#terrain-empreinte-des-pneus-et-suspension)).
- La vitesse linéaire et la vitesse angulaire ne sont plus bornées artificiellement : il n’y a ni plafond de vitesse, ni amortissement angulaire ajouté (décision 5 de l’[audit](AUDIT.md)).
- Déroulement d’un pas : [physique, § Déroulement d’un pas](../src/RacingGame.Physics/README.md#déroulement-dun-pas).

## Repères et unités

Repère ISO 8855 : **+X avant, +Y gauche, +Z haut**. Unités SI : mètres, kilogrammes, secondes, newtons, radians ; régimes en tr/min, températures en °C, pressions en bar. Les valeurs du manifeste suivent les unités de leur nom de champ (`...Meters`, `...Kg`, `...NPerMeter`, `...Radians`). Conversion vers Godot : `(x, y, z) → (-y, z, -x)` ([architecture](ARCHITECTURE.md)).

## Sous-systèmes

| Sous-système | Document |
|---|---|
| Aérodynamique (traînée, appui, effet de sol, ouvertures actives) | [aerodynamics.md](aerodynamics.md) |
| Méthode de calibrage d’un véhicule (banc, ligne, temps quasi-statique, pilote de référence) | [vehicle-calibration.md](vehicle-calibration.md) |
| Pneus : empreinte, courbe de force, thermique, usure | [tire-model.md](tire-model.md) |
| Châssis, masses, inertie, contacts de caisse | [Physique § Châssis](../src/RacingGame.Physics/README.md#châssis-et-répartition-des-masses) |
| Essence : charge de départ, consommation, panne sèche (à 0 kg le moteur s’arrête et ne redémarre pas), masse variable par paliers de 0,25 kg | [Guide des véhicules § fuel](../src/RacingGame.Client/vehicles/README.md#caractéristiques-physiques) |
| Suspension et terrain | [Physique § Terrain](../src/RacingGame.Physics/README.md#terrain-empreinte-des-pneus-et-suspension) |
| Transmission, différentiels, boîte | [Physique § Transmission](../src/RacingGame.Physics/README.md#transmission) |
| Direction et couple de retour de force | [Physique § Direction](../src/RacingGame.Physics/README.md#direction-et-retour-de-force), [force-feedback.md](force-feedback.md) |

## Champs du manifeste

Le manifeste `vehicle.json` (bloc `physics`) est lu par le client et par le headless. Champs principaux : `massComponents` (obligatoire : véhicule vide, `driver`, `fuel`, `ballast`), `fuel` (dont `capacityKg`), `wheelbaseMeters`, `drivetrain`, `suspension`, `tires` (`frontModel` / `rearModel`), `steering`, `aerodynamics`, `engine`, `gearbox`, `differentials`, `surfaces`. La description champ par champ est dans le [guide des véhicules](../src/RacingGame.Client/vehicles/README.md#caractéristiques-physiques).

Point d’attention : `tires.frontModel.inertiaKgM2` et `rearModel.inertiaKgM2` ne servent qu’à la rotation de chaque roue et à la thermique des freins. Les autres calculs utilisent l’inertie de roue du solveur, réglable par véhicule avec `tires.wheelInertiaKgM2` (ci-dessous).

## Inertie des roues

Deux valeurs coexistent :

- **L’inertie du manifeste** (`InertiaKgM2` de `TireModelSettings`) : rotation de chaque roue et thermique des freins.
- **L’inertie de roue du solveur**, `tires.wheelInertiaKgM2` (kg·m², **1,35** si le champ est absent, strictement positive et finie) : limite de transfert des différentiels, inertie ramenée à l’arbre de boîte, régularisation du glissement à basse vitesse, résolution implicite de l’adhérence statique. Elle est lue une fois par `SetVehicleSpecs`.

## Constantes de pneu du manifeste

Ces quatre valeurs sont des constantes du solveur. Elles se règlent dans `physics.tires`, sont facultatives, doivent être strictement positives et finies (sinon le chargement échoue), et valent les constantes par défaut quand elles sont absentes : la Porsche ne les renseigne pas.

| Champ | Rôle | Unité | Défaut |
|---|---|---|---|
| `wheelInertiaKgM2` | Inertie de roue du solveur (différentiels, arbre de boîte, régularisation du glissement, adhérence statique) | kg·m² | 1,35 |
| `staticStiffness` | Raideur de l’empreinte à l’arrêt, par unité de charge | 1/m | 95 |
| `staticVelocityDamping` | Amortissement de l’empreinte à l’arrêt, par unité de charge | s/m | 0,85 |
| `longitudinalSlipStiffness` | Raideur longitudinale des profils de surface qui n’ont pas la leur (`surfaces.<profil>.longitudinalSlipStiffness`, 0 à 60, reste prioritaire) | par unité de glissement | 5,2 |

Scénario de vérification : `TireConstantsScenarios` (défauts explicites identiques à l’absence de champ, surcharges prises en compte, valeurs négatives, nulles ou non finies refusées).

## Constantes codées en dur

Ces valeurs sont des choix de calibration du jeu, pas des mesures. Les rechercher par nom dans les fichiers indiqués.

| Constante | Valeur | Fichier |
|---|---|---|
| Thermique des freins (diviseur de chauffe / refroidissement / plafond) | 7000 / 0,003 / 950 °C | `VehicleSimulator.cs` |
| Répartition AWD par défaut | 0,5 | `VehicleSimulator.cs` |
| Traînée par défaut | 0,62 kg/m | `VehicleSimulator.cs` (`DefaultAirDrag`) |
| Forme de la courbe latérale | 0,12 / 0,10 / 0,72 / 0,60 / 0,88 | `VehicleSimulator.Tires.cs` |
| Seuils d’impact audio | 22 / 120 N·s | `PhysicsSession.cs` |

Toute modification de ces valeurs demande la validation complète d’`AGENTS.md`.

## Aides électroniques et charge nominale des pneus

- **ABS** (`driverAids.abs`) : chaque roue garde une fraction de pression entre 0 et 1, relâchée quand le glissement au freinage dépasse la cible, puis réappliquée. Sans `cycle`, c’est l’intégrateur continu (relâche à `releaseRatePerSecond`, remontée à `applyRatePerSecond`), qui se stabilise au lieu de cycler. `VehicleSimulator.DriverAids.cs`.
- **Modulateur ABS à cycles** (`driverAids.abs.cycle`, facultatif : absent = ancien intégrateur, valeurs par défaut ci-dessous) : chaque roue passe par les phases `Apply` (pression 1), `Dump` (relâche à `releaseRatePerSecond` × échelle de vitesse du niveau, jusqu’à ce que le glissement absolu repasse sous `recoverySlipFraction` × cible), `Hold` (`holdSeconds`, 0,012 s) et `Reapply` (première marche à `applyRatePerSecond` × `reapplyStepSeconds`, puis marches de `reapplyStepFraction` (0,12) toutes les `reapplyStepSeconds` (0,010 s) divisées par l’échelle de vitesse du niveau ; un glissement au-dessus de la cible reprend une relâche). Le plancher de relâche vaut `minimumPressure` (0,05) au niveau 1 et s’interpole linéairement jusqu’à `minimumPressureAtHighestLevel` (absent = `minimumPressure`) au niveau maximal ; une relâche bloquée sur ce plancher pendant `floorRelaxSeconds` (0,025 s) descend jusqu’à `minimumPressure` (surface glissante). Le glissement utilisé pour les seuils est extrapolé de 2,5 pas pour compenser la latence ; toutes les durées sont en secondes, jamais en pas. Niveau 0 : pression 1, phases `Apply`. État publié dans `PhysicsTelemetry.AbsModulator` (phase, nombre de relâches, instant de la dernière, profondeur du cycle, couple de freinage retiré par roue).
- **Impulsions ABS au volant** (`physics.steering.cues.absPulseNm`, 3,5 N·m, 0 à 12 ; `absPulseHertz`, 40 Hz, 10 à 150) : une période de sinus bipolaire par début de relâche d’une roue avant, d’amplitude `absPulseNm` × profondeur de la relâche précédente. Composante `AbsNm`, hors `NominalGain`, réglée par le curseur « ABS » du panneau FFB. Détail dans [la physique du véhicule](../src/RacingGame.Physics/README.md#direction-et-retour-de-force).
- **Antipatinage** (`driverAids.tractionControl`) : la demande de gaz est multipliée par une fraction réduite tant que le glissement de motricité des roues motrices dépasse la cible. Les télémétries `AbsBrakePressure` et `TractionTorqueFraction` exposent l’état.
- **Charge nominale** (`tires.frontModel.nominalLoadNewtons`, `rearModel`) : la sensibilité à la charge est relative à la charge nominale du pneu de l’essieu. Un pneu arrière plus gros, dimensionné pour une voiture à moteur arrière, perd ainsi moins de coefficient d’adhérence sous la même charge.
