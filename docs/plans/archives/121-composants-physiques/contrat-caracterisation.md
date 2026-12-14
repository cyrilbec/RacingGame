# Contrat — mesures de référence et empreinte de caractérisation

Lu par les prompts 01 (qui le remplit), 04 à 07 et 09. Valeurs propres à la machine ; un prompt peut ajouter, pas renommer.

## Empreinte de caractérisation

Nouvelle référence `src/RacingGame.Physics.Headless/fingerprints/composants-m1.json`, enregistrée au prompt 01 sur le code d'avant extraction, jamais régénérée ensuite. Scénario `Caractérisation des composants au bit près : <variante>` (registre à côté de « Empreinte du mode nouveau »), réutilise `SolverFingerprintScenarios.Fingerprint` et ses manœuvres, 1 000 Hz. `Maneuvers` de `solver-m1.json` inchangée ; une manœuvre `FreinAMain` s'y ajoute pour les variantes seulement (3 s d'accélération, frein à main 1 avec volant 0,3 pendant 1,5 s, relâché).

Variantes, copies en mémoire de `VehicleSpecs` (champs publics) à partir de la `2024_porsche_992_gt3_r` :

| Variante | Modification |
|---|---|
| `awd-embrayage` | `Drivetrain = Awd`, `CenterDifferential = new ActiveDiffConfig(50, 60, 30, 1, 1, 0.5f, 1)`, `CenterDiffHandbrakeThreshold = 0.5` |
| `awd-visqueux` | `Drivetrain = Awd`, `CenterViscousCouplingNmPerRadPerSec = 150` |
| `fwd-embrayage` | `Drivetrain = Fwd`, `FrontDifferential = new ActiveDiffConfig(50, 40, 20, 1, 1, 0.5f, 1)` |
| `rwd-sans-rampe` | `RearDifferential` sans `RampLsd`, `new ActiveDiffConfig(50, 50, 25, 1, 1, 0.5f, 1)` |
| `frein-sans-thermique` | `BrakeThermal = null` |

`awd-embrayage`, `awd-visqueux` et `rwd-sans-rampe` passent aussi par `FreinAMain`. Suspension et direction : le prompt 01 relève, pour `_hasKinematics`, `RigidAxleOf`, `_rackSteering`, la branche classique de `ComputeSuspensionForce` et l'anti-roulis, quelle voiture couvre quelle branche, et ajoute une variante si une branche n'est couverte par aucune ; une branche impossible à couvrir est notée « non couverte » : son code est alors déplacé tel quel, sans réécriture.

## Mesures (rempli par le prompt 01)

| Mesure | Valeur |
|---|---|
| Lignes de `VehicleSimulator*.cs` (28 fichiers avant) | 3 822 |
| Champs privés de `VehicleSimulator*.cs` | environ 100 (champs d'instance `_x`, hors statiques et constantes) |
| Coût du pas, moyenne et 99e centile : `2024_porsche_992_gt3_r` 1 000 Hz | 14,5 µs et 28,4 µs (passe 1) ; 14,7 µs et 28,8 µs (passe 2) |
| Coût du pas : `indycar_2026_road` 2 000 Hz | 10,0 µs et 19,7 µs ; 10,1 µs et 20,2 µs |
| Coût du pas : `porsche_992_gt3_cup`, `mercedes_amg_gt3` 1 000 Hz | cup 18,9 µs et 27,7 µs, puis 18,0 µs et 25,7 µs ; AMG 14,7 µs et 23,5 µs, puis 15,0 µs et 25,1 µs |
| Échecs préexistants des scénarios ciblés du plan (liste) | confirmés sur la base sans modification : `direction IndyCar : rapport réel conforme au manifeste…` (10,95:1 pour 11,2:1), `json : configuration, empreintes des véhicules, des surfaces et des spéciales…`, `freins : thermique, manifeste du bloc brakes.thermal` (BrakeThermal doit rester nul sans le bloc), `host : frameview…` (cas Unreal, position de la caméra) |

Autres mesures : IndyCar 1 000 Hz 15,6 et 15,4 µs (99e : 38,2 et 31,1) ; GT3 R 2 000 Hz 11,0 et 9,2 µs ; cup 2 000 Hz 7,9 et 7,7 µs ; AMG 2 000 Hz 8,4 et 9,6 µs.

Variantes ajoutées au prompt 01 : `sans-cinematique` (`Kinematics = null` aux deux essieux) et `essieu-rigide` (`Linked` rigide Watt à l'arrière, 90 kg, 40 kg·m²) ; 7 variantes au total, 73 empreintes. Drapeau : `--update-characterization` (avec `RG_JOBS=1`).

## Couverture des branches (rempli par le prompt 01)

Les quatre voitures ont la cinématique double triangle et la direction à crémaillère aux deux essieux (aucun `Linked`).

| Branche | Voiture ou variante | Couverte |
|---|---|---|
| `_hasKinematics` vrai | les quatre voitures et toutes les variantes sauf `sans-cinematique` | oui |
| `_hasKinematics` faux | `sans-cinematique` | oui |
| `_rackSteering` vrai | les quatre voitures | oui |
| `_rackSteering` faux (direction sans crémaillère) | `sans-cinematique` (pas de crémaillère sans cinématique) | oui |
| `RigidAxleOf` non nul (pont rigide) | `essieu-rigide` | oui |
| `RigidAxleOf` nul | les quatre voitures | oui |
| `ComputeSuspensionForce`, branche cinématique | les quatre voitures | oui |
| `ComputeSuspensionForce`, branche classique | `sans-cinematique` | oui |
| anti-roulis classique (`AntiRollRateNPerMeter * (compression - opposé)`, `WheelTangent` classique) | `sans-cinematique` | oui |
| anti-roulis cinématique (`pose.AntiRollRatio`) | les quatre voitures | oui |
| essieu semi-rigide (`SemiRigid`, poutre déformable) | aucune | non couverte |
