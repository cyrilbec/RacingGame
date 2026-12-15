# Contrat — pression du pneu (MF-Tyre 6.1)

Lu par les prompts 02, 03, 06, 07, 08. Un prompt peut ajouter, pas renommer. Source : Besselink, Schmeitz, Pacejka, *Vehicle System Dynamics* 48, 2010.

## Lois (`src/RacingGame.Physics/Components/Tires/TirePressureLaw.cs`, `internal static class TirePressureLaw`, fonctions pures en double)

- `PressureRatio(double pressureBar, double nominalBar)` = `(p − p0) / p0` (pressions relatives, en bar).
- `RadialStiffness(double nominal, double dp, double pfz1)` = `nominal · (1 + pfz1 · dp)`.
- `CarcassStiffness(double nominal, double dp, double pcf3)` = `nominal · (1 + pcf3 · dp)`.
- `GripFactor(double dp, double pp3, double pp4)` = `max(0, 1 + pp3 · dp + pp4 · dp²)`.
- `p` = `_tireSpatial.PressureBar(wheel)` ; `p0` = `TireModelSettings.NominalPressureBar` de l'essieu (`_specs.GetTireModel(front)`).

## Clés d'essieu (`physicsModel.front|rear`), facultatives, 0 si absentes

Elles ne sont acceptées que si `physicsModel.tireModel = "discreteBrush"` ; sinon le chargement échoue (`InvalidDataException`). Membres `internal float` de `PhysicsModelAxleSpecs`, dont la propriété porte le nom de la clé en PascalCase.

| Clé | Symbole MF 6.1 | Plage acceptée |
|---|---|---|
| `pressureRadialStiffnessFactor` | p_fz1 | [0, 1] |
| `pressureCarcassLongitudinalFactor` | p_cfx3 | [−1, 2] |
| `pressureCarcassLateralFactor` | p_cfy3 | [−1, 2] |
| `pressureGripLongitudinalLinear` / `pressureGripLongitudinalQuadratic` | p_px3 / p_px4 | [−1, 1] |
| `pressureGripLateralLinear` / `pressureGripLateralQuadratic` | p_py3 / p_py4 | [−1, 1] |

Valeurs des voitures basculées, toutes marquées « estimation » dans la doc : `p_fz1 = 0,7` (fichier d'exemple MF 6.1 : 0,7098) ; `p_cfx3 = p_cfy3 = 0,5` (part membranaire de la raideur de carcasse, tension ∝ p, Pacejka 2012) ; termes de μ absents (0, pour ne pas compter la pression deux fois).

## Application dans le solveur (prompt 06)

- `VehicleSimulator._radialRate` (`float[4]`), recalculé au début de chaque pas, avant la suspension, ainsi qu'après `Reset` et `LoadState`. Voiture `discreteBrush` : `(float)RadialStiffness(TireRateNPerMeter, dp, p_fz1)`. Sinon : `TireRateNPerMeter` tel quel, même `float`, pour garder l'égalité au bit.
- Tous les usages de `TireRateNPerMeter` dans `VehicleSimulator.Kinematics.cs` et `VehicleSimulator.Suspension.cs`, ainsi que l'argument `tireRateNPerMeter` de `StepTangent`, lisent `_radialRate[wheel]`. `VehicleSpecs` (flèche statique) reste nominal.
- `TireTangentInput.PressureRatio` (`float`, paramètre facultatif en dernier, 0 par défaut) = `dp` pour une voiture `discreteBrush`, 0 sinon. `DiscreteBrushModel` applique `CarcassStiffness` et `GripFactor` (contrat-brosse, étapes 1 et 2).
- `ComputeTireForces` : `pressureGrip = 1` pour une voiture `discreteBrush`. Les autres voitures restent inchangées jusqu'au retrait (prompt 08).

## Cas de référence (`C_z0 = 275 000 N/m`, `p0 = 1,95 bar`, `p_fz1 = 0,7`, `p_cfy3 = 0,5`, `F_z = 5 000 N`, `r = 0,3475 m`, `c_py = 9,3e6`, `c_y0 = 515 000`, N = 20)

| p (bar) | dp | C_z (N/m) | a (m) | C_y = 2 c_py a² (N) | (a/3)(1 − 1/N²) (m) | c_y (N/m) |
|---|---|---|---|---|---|---|
| 1,45 | −0,256410256 | 225 641,0256 | 0,1240990 | 286 450,568 | 0,0412629 | 448 974,359 |
| 1,95 | 0 | 275 000,0000 | 0,1124116 | 235 036,364 | 0,0373769 | 515 000,000 |
| 2,20 | 0,128205128 | 299 679,4872 | 0,1076834 | 215 680,428 | 0,0358047 | 548 012,821 |

Tolérance : 1e-6 relatif pour les lois, 1e-5 pour les grandeurs dérivées. Si N ≠ 20 au prompt 02, la colonne de chasse se recalcule par la même formule.

## Attendus physiques

Quand p monte, `C_z` augmente, `a` raccourcit, la raideur de dérive et la chasse baissent. À accélération latérale fixe, le couple de colonne `T` baisse : contrôle de signe et d'ordre de grandeur, entre −1 % et −25 % (mesuré −2,4 % au prompt 06, borne basse alignée à la physique) de 1,45 à 1,95 bar sur la Porsche 992 GT3 R, à 1 000 Hz.
