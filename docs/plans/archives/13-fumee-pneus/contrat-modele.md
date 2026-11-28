# Contrat — modèle d'émission

Lu par le prompt 01. Un prompt peut ajouter, pas renommer. Les constantes sont des valeurs initiales : les changer demande une justification physique dans le compte rendu.

## Composant et appel

- `src/RacingGame.Physics/Simulation/TireEmissionModel.cs`, `internal sealed`, état préalloué au constructeur : `Reset()`, `Step(int wheel, in TireEmissionInput input)`, `NoContact(int wheel)` (débits nuls, cumuls figés), sorties en lecture seule `Rates(wheel)`, `Totals(wheel)`, `EjectionVelocityMps(wheel)`.
- `TireEmissionInput` : `ref struct` interne. Champs : `Dt`, `SlipPowerW` (la valeur `tireSlipHeating` déjà calculée), `LongitudinalSpeedMps`, `LateralSpeedMps`, `TreadSpeedMps`, `SlipVelocityMps`, `TreadTemperatureC` (`_tireTempC[wheel]` après l'échauffement), `AmbientC`, `PatchLengthMeters` (2 × `ContactPatchHalfLengthMeters`), `PatchWidthMeters` (`TireModelSettings.WidthMeters`), `Forward`, `Left`, `Up` (unitaires, monde ISO), `Patch` (`ReadOnlySpan<TireSurface>` : poids normalisés et hauteur d'eau par surface).
- Appel dans `ComputeTireForces` juste après `_tireTempC[wheel] = …` (aujourd'hui l. 401), sans rien déplacer. `VehicleSimulator.Tires.cs` fait 471 lignes : au plus 10 lignes ajoutées. Une roue sans contact appelle `NoContact`.

## Équations (par entrée `i` de l'empreinte, de poids `wᵢ` ; débit total = Σ wᵢ · débitᵢ)

Notations : `A = L·w` (aire de l'empreinte), `V_g = √(Vx² + Vy²)`, `P` la puissance de glissement, `hᵢ` la hauteur d'eau (sur `TarmacWet`, au moins `WaterDepthMeters` du profil de surface).

Surfaces « gomme » (colonne de la table) :
1. `βᵢ = e_g / (e_g + e_sᵢ)` (part de la chaleur qui entre dans le pneu).
2. Eau : `ṁ_w = ρ_w · hᵢ · w · max(V_g, L / τ_refill)` ; `Q_max = ṁ_w · E_v` ; vapeur `= min(P, Q_max) / E_v` ; gerbe `= max(0, ρ_w · hᵢ · w · V_g − vapeur)` ; `P_sec = max(0, P − Q_max)`.
3. Temps de contact `t_c = min(L / max(|TreadSpeed|, 1e-3), t_max)`.
4. Température éclair `T_f = T_bande + 2 · (βᵢ · P_sec / A) · √(t_c / π) / e_g`.
5. Fumée `= smoothstep(T_on, T_full, T_f) · βᵢ · P_sec / E_abl`.

Surfaces « sol » :
1. Matière arrachée `ṁ_s = P / E_solᵢ + ρ_solᵢ · dᵢ · w · |TreadSpeed|`.
2. Fraction fine `f = f_fineᵢ · exp(−hᵢ / h_sec)` ; poussière `= f · ṁ_s` ; projections `= (1 − f) · ṁ_s`.
3. Gerbe d'eau si `hᵢ > 0` : `ρ_w · hᵢ · w · V_g`.

Vitesse d'éjection (monde ISO) : `v_ej = −SlipVelocity · Forward + LateralSpeed · Left + λ · |TreadSpeed| · Up`. Cumuls (`double`) : `+= débit · Dt`. `FlashTemperatureC` publiée = `T_f` pondérée sur les surfaces gomme (sinon `T_bande`).

## Constantes (une seule définition, `TireEmissionModel.Default*`)

| Nom | Valeur | Nom | Valeur |
|---|---|---|---|
| `e_g` effusivité gomme | 700 W·s½/(m²·K) | `T_on` / `T_full` | 200 / 320 °C |
| `E_abl` ablation gomme | 4 MJ/kg | `t_max` | 0,2 s |
| `ρ_w` | 1 000 kg/m³ | `E_v` = 4 186·(100 − `AmbientC`) + 2,257·10⁶ | J/kg |
| `τ_refill` | 4 s | `h_sec` | 0,2 mm |
| `λ` levée | 0,25 | | |

## Table des surfaces

| `SurfaceType` | Famille | `e_s` | `E_sol` J/kg | `ρ_sol` kg/m³ | `d` m | `f_fine` |
|---|---|---|---|---|---|---|
| TarmacDry, TarmacWet | gomme | 1 300 | | | | |
| Ice | gomme | 2 000 | | | | |
| Gravel | sol | 700 | 5 000 | 1 600 | 5e-5 | 0,03 |
| Dirt | sol | 900 | 8 000 | 1 400 | 3e-5 | 0,15 |
| Mud | sol | 1 600 | 10 000 | 1 700 | 1e-4 | 0 |
| Snow | sol | 300 | 2 000 | 300 | 1e-4 | 0,30 |
| Curb (plan 03) | gomme | 1 500 | | | | |
| Grass (plan 03) | sol | 1 000 | 15 000 | 900 | 5e-6 | 0,01 |
| Sand (plan 03) | sol | 500 | 3 000 | 1 550 | 5e-5 | 0,05 |

Tableau `static readonly` indexé par `(int)SurfaceType`, à côté du modèle ; le plan 03 le déplacera dans son catalogue.

## Télémétrie

`Contracts/TireEmission.cs` : `public readonly record struct TireEmissionRates(float RubberSmokeKgPerS, float SteamKgPerS, float WaterSprayKgPerS, float SoilDustKgPerS, float SoilDebrisKgPerS, float FlashTemperatureC)`. `WheelTelemetry.Emission { get; init; }` reçoit `Rates(wheel)`.
