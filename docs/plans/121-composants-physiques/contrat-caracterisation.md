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
| Lignes de `VehicleSimulator*.cs` (28 fichiers avant) | à remplir |
| Champs privés de `VehicleSimulator*.cs` | à remplir |
| Coût du pas, moyenne et 99e centile : `2024_porsche_992_gt3_r` 1 000 Hz | à remplir |
| Coût du pas : `indycar_2026_road` 2 000 Hz | à remplir |
| Coût du pas : `porsche_992_gt3_cup`, `mercedes_amg_gt3` 1 000 Hz | à remplir |
| Échecs préexistants des scénarios ciblés du plan (liste) | à remplir |

## Couverture des branches (rempli par le prompt 01)

| Branche | Voiture ou variante | Couverte |
|---|---|---|
| à remplir | | |
