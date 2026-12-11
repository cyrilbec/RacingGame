# C4 — Tangent, carcasse et retour de force

Décision : [decision.md](decision.md). Lu par 108-01, 108-04, 108-05, 108-07, 109-03, 109-12. Ordre du pas et états : [C2](contrat-etat-cadence.md). Paramètres : [C6](contrat-calibrage.md).

## Conventions et signes

- Glissement longitudinal `v_sx = ω r_e − V_x` (positif = poussée vers l'avant) ; glissement latéral `v_sy = −V_cy`, `V_cy` composante de la vitesse du point de contact sur `left`. `F = +c e` : une déflexion `e` positive donne un effort positif sur son axe.
- Vitesse de roulement `V_r = |ω| r_e`. Carrossage rentrant `γ` (rad) distinct du carrossage local. `M_z` positif autour de +Z.
- Symétrie : le miroir gauche/droite (`y → −y`, carrossage, braquage, `v_sy`) change le signe de `e_y`, `F_y`, `M_z`, `ψ` et laisse `e_x`, `F_x` inchangés.

## Carcasse à états (remplace `staticGripMultiplier`, le mélange 0,25–0,75 m/s et la relaxation en distance)

Raideurs de glissement dérivées, jamais saisies : `a = √(2 r ρ)`, `C_α = 2 c_py a²`, `C_κ = 2 c_px a²`, chasse nominale `t_0 = a/3`, longueur de relaxation `σ = C / c`, angle de saturation `tan α* = 3 μ Fz / C_α`.

Par roue et par axe `a ∈ {x, y}` (étape 4 ; exécuté seulement si `Fz > 0`, sinon `e` est ramené vers 0 avec la constante `τ_c` de C6 et `ψ` de même) :

```text
k_v = C_a / (V_r + v_n)                   v_n = 0,1 m/s (défaut, plage 0,05 à 0,3)
τ   = (k_v + d_a) / c_a                   d_a = 0 tant qu'aucun essai ne l'identifie
e_ss = k_v · v_s_a / c_a
e_a ← e_ss + (e_a − e_ss) · exp(−dt / τ)  mise à jour exacte, aucune itération
F_lin = c e + d ė,  ė = (e_nouveau − e_ancien) / dt
u = ‖(F_lin_x / (3 μ_x Fz), F_lin_y / (3 μ_y Fz))‖
si u < 1 : F = μ Fz (3u − 3u² + u³) · F_lin / ‖F_lin‖_ellipse        (adhérence)
sinon    : e ← e / u ;  F = μ_glissant(v_exc) Fz · direction de F_lin  (glissement, post-pic existant)
```

`v_exc` = vitesse de glissement de la bande par rapport au sol, `‖v_s − ė‖`. À l'arrêt, `k_v` est grand et `ė ≈ v_s` : le pneu est un ressort. En roulage, relaxation `σ/(V_r + v_n)`. Les effets de charge (`μ ∝ (Fz/Fz0)^−n`), de carrossage (`F_γ = C_γ γ`, optimum `μ_y(γ) = μ (1 − k_γ (γ − γ_opt)²)`), d'eau, de température, d'usure et de sol multiplient `μ`, `C` ou `Fz` avant l'étape ci-dessus et ne portent aucun état propre.

Torsion à l'arrêt : `ψ̇ = (k_ψ ω_ψ − c_ψ ψ) / (k_ψ + d_ψ)`, `k_ψ = c_ψ σ / (V_r + v_n)`, `ω_ψ` vitesse de rotation relative de l'empreinte autour de la normale ; `|c_ψ ψ| ≤ (2/3) μ Fz r_e`, `M_ψ = c_ψ ψ + d_ψ ψ̇`. Auto-alignement total : `M_z = −t(λ) F_y + M_zr + M_ψ`.

Compliance : état `δ` de [C5](contrat-phenomenes.md), lu au début du pas : l'angle de pincement effectif est `toe + δ_pincement`. Elle ne porte que l'orientation et le recul ; la souplesse latérale vit dans `e` seul.

Résistance au roulement : `F_r = Fz (a_r + b_r V²)`, figée par les données du pneu ([C6](contrat-calibrage.md)).

## Retour de force

Couple colonne par travail virtuel : `T_col = Σ_i (∂s/∂θ_col) · J_crémaillère,iᵀ [F_i ; M_z,i]`, une seule contribution par effort (`s` course de crémaillère, m). Assistance : `T_bt = T_col − A(T_bt)`, `A` courbe monotone `A' ≥ 0`, `A(0) = 0`, tabulée par `assistCurve` (couples en N·m) ; résolue par **au plus 2 itérations de Newton** à partir de `T_0 = T_col / (1 + A'(0))`, résidu `≤ 1e-4 N·m` ; `A = 0` pour une direction non assistée. Le FFB est le résultat mécanique projeté ; aucune sortie de présentation n'y entre. Fréquence de production : [C2](contrat-etat-cadence.md).

## Cas numériques (valeurs analytiques, indépendantes du code)

`g = 9,80665 m/s²`. Fixture « roue » : `Fz = 3 180 N`, `μ = 1,0`, `C = 100 kN`, `c = 250 kN/m`, `d = 0`, `v_n = 0,1 m/s`.

| Id | Entrées | Résultat attendu | Tolérance |
| --- | --- | --- | --- |
| T1 | Voiture 1 300 kg, roues bloquées, pente de Road Atlanta stations 2 450 à 2 480 m (`+6,72 %`, θ = 3,844°), par roue `F = 213,70 N`, `Fz = 3 180 N` | `u = 0,02292`, `F_lin = 218,67 N`, `e = 0,875 mm` ; amplitude du mouvement ≤ 2 `e` ; dérive ≤ 10 mm sur 10 s (déplacement total, et moyenne de `|x − x(5 s)|` entre 5 et 10 s) | 3 % sur `e` ; dérive : seuil. Seuil de dérive relevé de 0,1 mm à 10 mm (recette en jeu, plus bas) : le fluage de la loi à l'arrêt (τ = 4 s) déplace la voiture d'environ 2,9 mm en 10 s ; seuil aligné sur la loi réelle, décidé par l'utilisateur |
| T2 | `V_r = 20 m/s`, `v_s = 0,05 m/s` constant, domaine linéaire | `σ = 0,4 m`, `τ = σ/(V_r + v_n) = 19,90 ms` ; `e(t) = e_ss (1 − exp(−t/τ))`, `e_ss = 0,995 mm` ; 63,2 % à 19,90 ms | 1 % à 400, 1 000 et 2 000 Hz |
| T2b | `V_r = 0`, `v_s = 0,01 m/s` pendant 0,1 s | ressort : `e = 0,04 m × (1 − exp(−0,1/4)) = 0,988 mm` (≈ ∫`v_s` dt = 1,0 mm) | 1 % |
| T3 | Roue bloquée sur plan incliné, masse portée 325 kg, `tan θ = 0,9 μ` (41,99°) puis `1,1 μ` (47,73°) | 0,9 : retenue, `e` à l'équilibre ≈ 15,2 mm (`u` ≈ 0,535) et pic de `e` ≤ 28,4 mm (`3 μ Fz / c`) sur l'oscillation non amortie (`d = 0`) ; 1,1 : glissement, `V(3 s) ≥ g cos θ (tan θ − μ) × 3 s = 1,98 m/s` moins l'étirement de carcasse (≥ 1,8 m/s) | seuils. Seuil de retenue `|x| ≤ 2 F/c` (17 mm) remplacé par la valeur réelle de la brosse à 0,9 μ (`3u − 3u² + u³ = 0,9`), mesurée dans le scénario : seuil aligné sur la loi réelle, décidé par l'utilisateur |
| T4 | `C_t = 3,5e-6 rad/N`, `C_α = 100 kN/rad`, essai braquage en échelon à 2 vitesses | gain établi `C_α / (1 + C_t C_α)` = 0,7407 `C_α` (−25,9 %), `σ_eff = 0,7407 σ` ; aucun état partagé entre `δ` et `e` | 1 % |
| T5 | `C_x = C_κ = 120 kN`, `C_y = C_α = 100 kN`, `v_s = (0,3 ; 0,4) k`, domaine linéaire ; puis `C_x = C_y` | angle de la force `atan(C_y v_sy / (C_x v_sx))` = 48,01° ; puis 53,13° | 0,1° |
| T6 | Poussée de carrossage `C_γ = 2,5 rad⁻¹`, `γ = 0,05 rad`, sans glissement, `Fz = 3 180 N` | `F_γ = C_γ γ Fz = 397,5 N` vers l'intérieur du virage | 1 % |
| T7 | `∂s/∂θ_col = 0,0191 m/rad`, levier `∂θ_roue/∂s = 6,667 rad/m`, deux roues avant `M_z = 60 N·m` seul puis avec `F_y = 4 000 N` et chasse mécanique 0,02 m | `T_col` = 15,28 N·m puis 35,65 N·m ; signe inversé au miroir ; une seule contribution par effort | 0,5 % |
| T8 | `T_col = 15,28 N·m`, `A(T) = 0,6 T` pour `|T| ≤ 8`, puis `4,8 + 0,2 (|T| − 8)` | `T_bt = 10,067 N·m`, `A = 5,213 N·m` en au plus 2 itérations ; sans assistance `T_bt = T_col` | 1e-4 N·m |
| T9 | Roue à l'arrêt braquée de 30°, `μ = 1,0`, `Fz = 3 180 N`, `r_e = 0,06 m` | `M_ψ` sature à `(2/3) μ Fz r_e` = 127,2 N·m | 1 % |
| T10 | `r = 0,33 m`, `ρ = 11 mm`, `c_py = 6,886e6 N/m²` | `a = 0,0852 m`, `C_α = 99,98 kN/rad`, `t_0 = 28,40 mm` | 0,5 % |

Mise en évidence d'échec : sur le chemin opt-in incomplet (carcasse absente, `e ≡ 0`), T1 échoue (la voiture glisse, aucune retenue) et T2 échoue (aucune relaxation).

Recette en jeu (décision 4) : Road Atlanta, stations 2 450 à 2 480 m (pente `+6,7 %`, courbure ≤ 0,002 m⁻¹) : arrêt freins tenus 10 s, dérive ≤ 10 mm ; relâcher le frein en première, démarrer, recul ≤ 0,3 m ; arrêt et démarrage répétés sans oscillation audible au volant.

## Compatibilité

`ComputeTireForces`, `BrushTireForceModel` et leurs seuils restent le chemin historique (H1 de [C1](contrat-chargement.md)). Le mode nouveau réutilise les fonctions de brosse, de post-pic et de carrossage en les alimentant par les grandeurs dérivées ci-dessus.
