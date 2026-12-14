# Contrat — brosse discrétisée

Lu par les prompts 02, 03, 05, 08, 09. Un prompt peut ajouter, pas renommer. Seul le prompt 02 remplit « Réglé par le prototype ».

## Conventions

- ISO 8855 : +X avant, +Y gauche, +Z haut ; `M_z` positif autour de +Z.
- Glissement de la base, de même signe que l'effort (comme `TangentDynamics.Step`) : `v_s = (v_sx, v_sy) = (input.SlipVelocity, −input.LateralSpeed)` (m/s).
- Vitesse de défilement `u_r = input.TreadSpeed` (ω r_e, m/s, signée).
- Déflexion `δ` d'un élément (m) : pointe moins base ; effort de l'élément sur la roue `f = (k_x δ_x, k_y δ_y)`. Carcasse `e = (Ex, Ey)` : déplacement de l'empreinte par rapport à la jante ; effort `c e`.
- Coordonnée réduite `ξ ∈ [−1, 1]`, `x = ξ a` ; centres `ξ_i = −1 + (2i + 1)/N`, `i = 0 … N−1`.
- Calculs en `double`, état stocké en `float`.

## Type (`src/RacingGame.Physics/Components/Tires/DiscreteBrushModel.cs`)

- `internal sealed class DiscreteBrushModel(float[] carcassDeflection, float[] carcassTwist, float[] brushDeflection, int[] slidingMask, int elementCount)`
- `public const int MaxElements = 32;` ; `internal int ElementCount { get; }` ; `1 ≤ elementCount ≤ MaxElements`, sinon `ArgumentOutOfRangeException`.
- `internal TangentResult Step(int wheel, in TireTangentInput input, PhysicsModelAxleSpecs axle)`
- `internal void ReleaseCarcass(int wheel, float dt)` : comme `TireTangentModel.ReleaseCarcass`, plus `δ ← δ · exp(−dt / TangentDynamics.UnloadedTau)` sur les `MaxElements` éléments de la roue, et un masque remis à 0.
- Tableaux : `carcassDeflection` et `carcassTwist` sont ceux de `PhysicsModelState` (inchangés). `brushDeflection` = `PhysicsModelState.BrushDeflectionMeters`, `float[4 · MaxElements · 2]`, index `(wheel · MaxElements + i) · 2 + axe` (0 = x, 1 = y). `slidingMask` = `PhysicsModelState.BrushSlidingMask`, `int[4]`, bit `i` = élément `i` glissant.
- Tampons de travail alloués au constructeur. Aucune allocation, interface, méthode virtuelle ni LINQ dans `Step`.

## Pas d'une roue (`Step`), `N = ElementCount`

1. **Frottement** : même boucle des surfaces que `TireTangentModel.Step` (`muX`, `muY`, fraction glissante latérale `κ_y`, longitudinale `κ_x` selon freinage ou traction, `v_ref`, `gripMean`, `rolling`, `CamberMu`), et même sortie anticipée. Puis `μ_x ·= GripFactor(dp, p_px3, p_px4)` et `μ_y ·= GripFactor(dp, p_py3, p_py4)` ([contrat-pression.md](contrat-pression.md)).
2. **Empreinte** : `ρ = min(F_z / input.TireRateNPerMeter, 0,5 r)` (raideur déjà à la pression courante) ; `a = TangentDynamics.ContactHalfLength(r, ρ)` ; si `a ≤ 1e-6`, alors `ReleaseCarcass` et `default`. `Δx = 2a/N`, `k_x = c_px Δx`, `k_y = c_py Δx`. `c_x`, `c_y` = raideurs de carcasse × `CarcassStiffness` (contrat-pression).
3. **Charge** : `σ = +1` si `u_r ≥ 0`, sinon `−1`. `L = input.Lift × (poids des surfaces Paved / poids total)`, `ξ_W = 1 − 2L`, `h_i = clamp((ξ_W − σ ξ_i) N/2 + 0,5, 0, 1)`, `w_i = (1 − ξ_i²) h_i`, `W = Σ w_i` (si `W ≤ 0`, alors `ReleaseCarcass` et `default`), `q_i = F_z w_i / W`.
4. **Advection** (semi-lagrangienne) : `s = u_r + σ v_n` (`v_n = TangentDynamics.DefaultVn`), `ξ_L = σ`, `dξ = s dt / a`. Copier l'ancien champ et l'ancien masque de la roue. Pour chaque `i`, `ξ_d = ξ_i + dξ` :
   - si `σ ξ_d ≥ 1` (entrée pendant le pas), alors `τ_i = (ξ_L − ξ_i) a / s`, `δ⁰_i = 0` et l'élément n'est pas glissant ;
   - sinon `τ_i = dt`, `δ⁰_i` = interpolation linéaire de l'ancien champ en `ξ_d` (valeur 0 au bord `ξ_L` entre la cellule de tête et le bord), et l'élément est glissant si le bit `j = clamp(round((ξ_d + 1) N/2 − 0,5), 0, N−1)` de l'ancien masque l'est.
5. **Couplage carcasse** (dix itérations de point fixe), par axe `j`. Classe fixée une fois par pas : `g⁰ = κ + (1 − κ) exp(−|v_s| / v_ref)` ; pour tout `i`, `δᵗ_i = δ⁰_i + v_s τ_i`, `u_i` ; `i` est glissant si `u_i > g⁰`, adhérent sinon. Cet ensemble ne change plus et sert à `S`, `A`, `B` ; l'étape 6 ne le reclasse jamais. Itérations, `v_sb⁽⁰⁾ = v_s` : pour `k = 0 … 9`, `δᵗ_i = δ⁰_i + v_sb⁽ᵏ⁾ τ_i`, `u_i` recalculés, `S_j = Σ_glissants k_j δ_ij` avec `δ_i = δᵗ_i min(1, g⁰/u_i)`, `A_j = Σ_adhérents k_j δ⁰_ij`, `B_j = Σ_adhérents k_j τ_i`, `e*_j = (A_j + S_j + B_j (v_sj + e_j/dt)) / (c_j + B_j/dt)`, puis `v_sb⁽ᵏ⁺¹⁾,j = v_sj − (e*_j − e_j)/dt`. Le `v_sb` final est `v_sb⁽¹⁰⁾`, utilisé à l'étape 6.
6. **Éléments** : `δᵗ_i = δ⁰_i + v_sb τ_i` ; `n_i = (k_x δᵗ_ix / (μ_x q_i), k_y δᵗ_iy / (μ_y q_i))`, `u_i = |n_i|`. Cinétique : `κ = κ_y + (κ_x − κ_y) n_x²/u_i²`, `g = κ + (1 − κ) exp(−|v_s| / v_ref)` (même `g⁰` que l'étape 5, calculé à `|v_s|`).
   - La classe (glissant ou adhérent) est celle de l'étape 5 et n'est jamais recalculée. Le facteur de limitation est continu : adhérent, `δ_i = δᵗ_i min(1, 1/u_i)` ; glissant, `δ_i = δᵗ_i min(1, g/u_i)`, `g` à `|v_s|`, `δᵗ` au `v_sb` final.
   - Bit = 1 si l'élément est glissant (classe de l'étape 5), 0 sinon.
   - `u_i = 0` ou `q_i = 0` : `δ_i = 0`, bit 0. Ensuite `f_i = (k_x δ_ix, k_y δ_iy)`.
7. **Sommes** : `F = Σ f_i` ; `M_b = Σ (x_i f_iy − y_i f_ix)`, avec `x_i = ξ_i a` et `y_i = e*_y + δ_iy`. Carcasse finale `e_j = F_j / c_j`. Cellules `N … MaxElements−1` : `δ = 0`, bit 0.
8. **Après la brosse**, sur `F` et comme `TireTangentModel.Step` : `CamberThrust`, résistance au roulement, `TireGripMath.ClampGrip`.
9. **Torsion** : comme `TireTangentModel.Step`, avec `TorsionStep`, `RelaxationLength(C_y, c_y)` et `C_y = TangentDynamics.SlipStiffness(c_py, a)` ; résultat `M_ψ`.
10. **Sortie** : `TangentResult(F_x, F_y, AligningMoment = M_b + M_ψ, TwistMoment = M_ψ, PneumaticTrail = |F_y| ≥ 1 N ? −M_b/F_y : 0, Saturation = Σ_glissants q_i / F_z, LimitX = μ_x F_z, LimitY = μ_y F_z, c_x, c_y)`.

## Propriétés (scénarios du prompt 03)

- Adhérence stationnaire, sans élément glissant (`v_s/s = 1e-4`, `μ = 1,6`, `F_z = 4 000 N`) : `F_j = 2 c_pj a² v_sj / s` et `−M_b/F_y = (a/3)(1 − 1/N²)`, à 1e-5 relatif près, quelle que soit la carcasse.
- Même régime stationnaire à 400, 1 000, 2 000 et 4 000 Hz (comparaison en régime établi par palier : environ 0,5 s par angle, en continuation) : écarts ≤ 1e-5 relatif en adhérence, et ≤ la tolérance du prototype au-delà du pic.
- Marche arrière : chasse de signe opposé.
- Finitude : vitesses 0, 0,5, 5, 30 et 90 m/s × charges 0, 100, 4 000 et 8 000 N × pas 0,25, 1 et 2,5 ms × α 0, 5, 30 et 90° × taux de glissement −1, 0 et 0,2 ; 200 pas par combinaison ; sorties finies, avec `|F_x| ≤ LimitX` et `|F_y| ≤ LimitY` à 1e-4 près.

## Réglé par le prototype (prompt 02)

Mesuré par `tools/pneu/brosse_discretisee.py` avec les étapes 1 à 10 ci-dessus (dix itérations à l'étape 5), quatre voitures, roue extérieure avant (1,4 × la charge statique), 17 m/s.

- `ElementCount` = **32**. MzRatio à N = 10, 16, 20, 24, 32 : 992 GT3 R 0,3962 / 0,3547 / 0,3661 / 0,3745 / 0,3791 ; Cup 0,4063 / 0,3665 / 0,3745 / 0,3781 / 0,3875 ; AMG GT3 0,4008 / 0,3616 / 0,3713 / 0,3735 / 0,3839 ; IndyCar 0,4073 / 0,3664 / 0,3742 / 0,3783 / 0,3874. Écart maximal à N = 32 : 0,0199 (N = 10), 0,0244 (16), 0,0132 (20), 0,0104 (24, AMG GT3 : juste au-dessus de 0,01, d'où 32).
- `OpponentElementCount` = **10** (écart maximal à N = 32 : 0,0199 ≤ 0,03, et N = 16, 20, 24 restent ≤ 0,0244).
- Bande MzRatio 0,35 à 0,55 : respectée pour tout N de 10 à 32 (minimum 0,3547 : 992 GT3 R, N = 16 ; 0,3791 à 0,3875 à N = 32).
- Ondulation admise (écart type de `M_b` / moyenne, glissement constant, 0,9 α_pic, 50 m/s, 1 000 Hz) : **1e-6**. Mesuré à N = 32 : au plus 4,5e-16 (régime établi exactement constant), soit 6,8e-16 une fois multiplié par 1,5 ; au plus 2,8e-8 sur les vitesses 5 à 90 m/s à N = 20. La valeur 1e-6 est un plancher qui absorbe l'arrondi de l'état `float` en C#.
- Tolérance de cohérence entre cadences (400, 1 000, 2 000, 4 000 Hz, N = 20) : adhérence ≤ 2,8e-6 mesuré, donc 1e-5 ; au pic et au-delà **3,8e-5** relatif (mesuré 1,874e-5 sur `M_b` au pic de la Cup, × 2). `F_y` : au plus 1,5e-7 au pic ; `M_b` se compare à `max(|moyenne|, 5 % du maximum de `M_b` du balayage)`, car au-delà de 1,25 α_pic tous les éléments glissent et `M_b` = 0 (symétrie de `q_i`, écart ≤ 6e-15).
- Constat pour le prompt 03 : à glissement latéral pur, `M_b` du régime totalement glissant vaut 0 (valeurs 1e-15 à 1e-14 N·m selon l'arrondi) : le plancher de 1e-4 N·m s'y applique.
