# Contrat — modèle thermique à trois nœuds

Unités SI, températures en °C, pressions relatives (jauge) en bar sauf mention, `P_atm = TireSpatialState.AtmosphericPressureBar` (1,01325).

## Données : `TireThermalSettings`

`src/RacingGame.Physics/Contracts/TireThermalSettings.cs`, `public readonly record struct TireThermalSettings`, propriétés `{ get; init; }` (JSON camelCase), toutes obligatoires dans le bloc :

| Propriété | Symbole | Bornes (`IsValid`) |
|---|---|---|
| `SurfaceHeatCapacityJPerC` | C_s (24 cellules ensemble) | 300 – 4000 |
| `GasHeatCapacityJPerC` | C_g | 10 – 200 |
| `HysteresisLossFraction` | h | 0 – 0,6 |
| `SurfaceToBulkWPerC` | G_sb | 20 – 2000 |
| `BulkToGasWPerC` | G_bg | 1 – 200 |
| `GasToAirWPerC` | G_ga (par la jante) | 0 – 100 |
| `SurfaceAirWPerC`, `SurfaceAirWPerCPerMps` | A0, A1 | 0 – 200, 0 – 10 |
| `BulkAirWPerC`, `BulkAirWPerCPerMps` | B0, B1 | 0 – 100, 0 – 5 |
| `RoadWPerC` | G_r | 0 – 2000 |
| `ColdPressureBar` | p_froid (jauge à 20 °C) | 0,8 – 3 |

`TireModelSettings` gagne `public TireThermalSettings? Thermal { get; init; }` (JSON `thermal`, facultatif) ; `IsValid` exige en plus, si présent : `Thermal.IsValid` et `HeatCapacityJPerC − SurfaceHeatCapacityJPerC ≥ 1000`. Masse : C_b = `HeatCapacityJPerC − SurfaceHeatCapacityJPerC`. `modelOverrides` ne connaît pas `thermal`.

## Puissances (calculées dans `ComputeTireForces`)

- Glissement (inchangé) : `P_slip = |Fx·v_slip| + |Fy·v_lat|` ; part au pneu η = 0,85.
- Hystérésis, `public static float TireThermalModel.HysteresisPowerW(float h, float rollSpeedMps, float patchLengthM, float loadN, float fxN, float fyN, float kz, float kx, float ky)` (classe statique publique `src/RacingGame.Physics/TireThermalModel.cs`) :
  `P_h = h · |v_roll| / L · (N²/(2k_z) + Fx²/(2k_x) + Fy²/(2k_y))`, v_roll = ω·r_roulement, L = 2·`ContactPatchHalfLengthMeters` (0,15 m si ≤ 0), k_z = `CarcassStiffnessNPerM`, k_x et k_y = raideurs de carcasse longitudinale et latérale de `ComputeTireForces` (`longitudinalCarcass`, `lateralCarcass`, l. ~215-216, calcul à remonter avant l'appel thermique sans changer leur valeur) ; une raideur ≤ 0 ou non finie est remplacée par k_z.
- Cas de référence : h = 0,25, v_roll = 40, L = 0,2, N = 4000, Fx = 1000, Fy = 3000, k_z = 250 000, k_x = 400 000, k_y = 200 000 → **2787,5 W** (±0,01).
- Sans bloc `thermal` : l'ancien terme `casingFlexHeating` reste, à l'identique.

## Pas thermique (Euler explicite, avec bloc)

Rotation, répartition au contact (`laneFactor`, `contactWeight`, `contactWeightSum`, décalage de carrossage), diffusion de surface (`0,015·(voisins − T)`), refroidissement par l'eau et usure : **identiques** à l'ancien `Step`. Poids de contact d'une cellule : `w_c = laneFactor·contactWeight/contactWeightSum` (somme 1). Avec C_cell = C_s/24, G_sa = A0 + A1·min(|v|,70), G_ba = B0 + B1·min(|v|,70), toutes les températures lues **avant** le pas :

- Surface : `T_c += dt/C_cell · (η·P_slip·w_c − G_sa/24·(T_c − T_air) − G_r·w_c·(T_c − T_air) − G_sb/24·(T_c − T_b)) + (diffusion − eau)·dt`, borne [T_air, 220].
- Masse : `T_b += dt/C_b · (P_h + Σ_c G_sb/24·(T_c − T_b) − G_ba·(T_b − T_air) − G_bg·(T_b − T_g))`, borne [T_air − 10, 180].
- Air intérieur : `T_g += dt/C_g · (G_bg·(T_b − T_g) − G_ga·(T_g − T_air))`, borne [T_air − 10, 180].
- Pression (après le pas) : `p = (p_froid + P_atm)·(273,15 + T_g)/293,15 − P_atm`, puis la fuite existante (`_airMass`, `_leakBarPerSecond`) appliquée à cette valeur, borne [0,5, 5].
- Le grip (`TireTemperatureGrip`) et l'affichage lisent la moyenne de surface (`MeanTemperature`), comme aujourd'hui ; `CarcassTemperature` rend T_b.

Cas de référence d'un pas (ω = 0, v = 0, eau 0, carrossage 0, P_slip = 0, P_h = 1000 W, dt = 0,01) : C_s = 1200, `HeatCapacityJPerC` = 9600, C_g = 40, G_sb = 480, G_bg = 24, G_ga = 4, A0 = 24, A1 = 0, B0 = 12, B1 = 0, G_r = 60, p_froid = 1,4 ; départ T_c = 50 (toutes), T_b = 40, T_g = 30, T_air = 20. Attendu (±1e-4) : cellule hors contact 49,954 ; secteur 0 épaule 49,848549 ; secteur 0 centre 49,887979 ; secteur 1 épaule 49,938182 ; T_b 40,006333 ; T_g 30,05 ; pression 1,482733 (±1e-4).

## Départ et état

- `TireSpatialState.Reset(float airC, TireModelSettings front, TireModelSettings rear, float blanketFrontC = 0, float blanketRearC = 0)` : départ T_0 = couverture si > 0, sinon airC, pour surface, masse et air intérieur. Pression : avec bloc, formule ci-dessus à T_g = T_0 (couverture 80 °C, p_froid 1,4 → **1,893928** ; air 20 °C → 1,4) ; sans bloc, `NominalPressureBar` (inchangé).
- `_gasC` (4 valeurs) ajouté à la fin de `Save`/`Load` ; `public float GasTemperature(int wheel)`.
- `VehicleRenderSnapshot` : `public Vector4 TireBulkTemperatureC; public Vector4 TireGasTemperatureC;` (X AVG, Y AVD, Z ARG, W ARD).
