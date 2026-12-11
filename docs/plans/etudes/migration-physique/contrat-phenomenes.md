# C5 — Phénomènes étendus : thermique, usure, eau, sol, trains liés, compliance

Décision : [decision.md](decision.md). Lu par 109-01 à 109-05, 109-11, 109-12. Ordre du pas, états, sous-cadence : [C2](contrat-etat-cadence.md). Tangent et carcasse : [C4](contrat-tangent-ffb.md). Paramètres : [C6](contrat-calibrage.md).

## Thermique à couches (24 cellules par roue conservées)

- Surface (bande × secteur) : `C_s Ṫ_s = q_glisse + h_route (T_route − T_s) + h_air(V) (T_air − T_s) − G_sm (T_s − T_m)`.
- Masse (par bande) : `C_m Ṫ_m = q_hyst + G_sm Σ(T_s − T_m) − G_mc (T_m − T_c)`, `q_hyst ∝ V Fz ρ tan δ`.
- Carcasse : `C_c Ṫ_c = G_mc Σ(T_m − T_c) − G_cg (T_c − T_g) + G_j (T_jante − T_c)`.
- Gaz : `C_g Ṫ_g = G_cg (T_c − T_g)` ; pression absolue `p = p_0 (T_g + 273,15) / (T_0 + 273,15)`, `p_0` absolue = manométrique à froid + 1,01325 bar, `T_0 = 20 °C`.
- `μ` lit la surface (fenêtre et pente à froid existantes) ; `c_p` et `k_z0` lisent la pression et la température de masse.
- `T_air`, `T_route` : fournis par la session depuis la météo à chaque intégration de sous-cadence ; sans météo : 20 °C (valeur historique). `h_air(V) = h_0 + h_1 V`.
- Intégration : linéaire implicite par cellule (système creux, résolution directe, aucune itération), sur le temps accumulé de C2 (4 ms ; 4 à 6 ms pour un adversaire). Conservative : `Σ C_i T_i` ne change que par les échanges déclarés.
- Sortie : températures et pression publiées à l'étape 12 ; le client ne les relit pas dans le calcul.

## Usure, plats, salissure

Usure par cellule (existant) : réduit `μ`, le rayon et la profondeur de sculpture `d_t`. Plats (64 secteurs) : `profondeur = taux (mm/MJ) × énergie (MJ)` plafonnée par `flatSpotMaxDepthMm`. Salissure par roue : dépôt et récupération existants. Les trois consomment l'énergie de glissement accumulée à chaque pas et vidée à l'étape 11 : la somme intégrée est égale à la somme des pas.

## Eau, surfaces et sols

- `h_eff = max(0, h − k_d φ_v d_t)` (`k_d` sans dimension, `φ_v` taux d'entaille 0..1, `d_t` profondeur de sculpture, m). Aquaplanage de Horne : `v_on = 1,76 √p` avec `p` en kPa, `v_on` en m/s, modulé par `h_eff`. Portance `λ_h` : adhérence × `(1 − 0,85 λ_h)`, chasse × `(1 − 0,8 λ_h)`. Un slick a `d_t = 0` ; un pneu pluie usé perd son drainage. Eau nulle : résultat égal au sec.
- Gomme, billes, débris : existants. Plan sec, vibreurs et air : `Fz` de [C3](contrat-vertical-aero.md).
- Sol meuble : enfoncement de Bekker `z = (p / (k_c/b + k_φ))^(1/n)` (existant) et cisaillement de Janosi–Hanamoto `τ = (c + σ tan φ)(1 − e^(−j/K))` pour la motricité sur terre, sable, neige. Glace et neige : `μ` de catalogue dépendant de la température.

## Trains liés

- Essieu semi-rigide : coordonnées `(q_G, q_D)`, tables à deux entrées pour carrossage et pincement de chaque roue, raideur de torsion `k_t` (N·m/rad) ; effort par roue `± k_t (q_G − q_D) / t²` (`t` voie). Intégration : système 2×2 de [C3](contrat-vertical-aero.md), règle de Cramer.
- Pont rigide : pompage `z_a` et roulis `φ_a`, masse et inertie de roulis d'essieu ; guidage Panhard, Watt ou quatre barres : tables `T(z_a, φ_a)` donnant centre de roulis, braquage de roulis, anti-cabrage.
- Compatibilité du débattement de part et d'autre : `|q_G − q_D| ≤ torsion maximale` ; au-delà, butée par impulsion.

## Compliance des silentblocs (trains routiers seulement)

`τ_c δ̇ + δ = C · F_moyeu`, `δ = (Δpincement, Δcarrossage, recul)`, `C` matrice 3×3 creuse (pincement/Fy, pincement/Fx, carrossage/Fy, recul/Fx). `F_moyeu` vient des états du début du pas ; mise à jour exacte `δ ← δ_ss + (δ − δ_ss) exp(−dt/τ_c)` ; aucune boucle algébrique. Bornes : `|Δpincement| ≤ 0,05 rad`, `|Δcarrossage| ≤ 0,03 rad`, `|recul| ≤ 0,02 m` (au-delà : saturation, drapeau de diagnostic). Défaut : `C = 0`, `τ_c = 0,02 s`.

## Cas numériques (valeurs analytiques, indépendantes du code)

| Id | Entrées | Résultat attendu | Tolérance |
| --- | --- | --- | --- |
| P1 | Un nœud : `C = 2 000 J/°C`, `G = 100 W/°C`, `P = 1 500 W`, `T_air = 20 °C`, 20 s | `τ = 20 s`, `T_∞ = 35 °C`, `ΔT(20 s) = 15 (1 − e⁻¹)` = 9,482 °C ; identique avec `N = 1` (1 000 Hz plein), `N = 4` et `dt` 4 à 6 ms | 0,1 % |
| P2 | Système isolé : `C_s = 2 000` à 100 °C, `C_m = 6 000` et `C_c = 8 000` à 20 °C, `G_sm = 200`, `G_mc = 100`, sans air | `T_eq = Σ C T / Σ C` = 30 °C ; `Σ C T` constant | 1e-6 relatif |
| P3 | `p_manométrique à froid = 1,8 bar` à 20 °C ; gaz à 80 °C ; puis pneu froid à 35 °C ambiants | 2,376 bar ; 1,944 bar | 0,1 % |
| P4 | Énergie de glissement accumulée sur 1 000 pas puis vidée tous les 4 pas ; plat `10 mm/MJ`, plafond 3 mm, 0,2 MJ puis 0,5 MJ | somme intégrée = somme des pas ; profondeur 2,0 mm puis 3,0 mm | 1e-6 relatif ; exact |
| P5 | `p = 240 kPa` ; `h = 2 mm`, `φ_v = 0,2`, `k_d = 1`, `d_t = 6 mm` puis slick `d_t = 0` ; `λ_h = 0,5` | `v_on = 27,27 m/s` (98,2 km/h) ; `h_eff` 0,8 mm puis 2,0 mm ; facteurs 0,575 (adhérence) et 0,6 (chasse) | 1 % ; exact |
| P6 | Sable sec (Wong) : `c = 1,04 kPa`, `φ = 28°`, `K = 0,025 m`, `σ = 100 kPa`, `j = 0,05 m` ; Bekker `n = 1,1`, `k_c = 0,99`, `k_φ = 1 528,43`, `b = 0,3 m`, `p = 100 kPa` | `τ = 46,87 kPa` ; `z = 83,7 mm` | 1 % |
| K2 | Poutre `k_t = 45 000 N·m/rad`, `t = 1,5 m`, `q_G − q_D = 10 mm` ; puis `q_G = q_D` | 200 N par roue (sens opposés) ; 0 N | 0,1 % ; exact |
| K3 | Panhard incliné : extrémités à 0,28 m (essieu) et 0,34 m (caisse), longueur 1,2 m, essieu centré ; pompage ± 50 mm | centre de roulis 0,31 m ; déplacement latéral −2,5 mm par +50 mm de pompage | 1 mm ; 0,1 mm |
| K4 | `C_t = 3,5e-6 rad/N`, `F_y = 4 000 N`, `τ_c = 0,02 s`, échelon | `δ_ss = 0,014 rad` (0,80°) ; 63,2 % à 20 ms ; pas de dérive à `F_y = 0` | 1 % |

Chaque cas échoue sur le chemin opt-in incomplet avec sa cause (par exemple P3 sans gaz donne une pression constante).

## Montes

Chaque monte déclarée d'un manifeste (slicks de profils différents, pluie, semi-slicks, route, rallye, diagonaux) porte son bloc de pneu complet : pas de repli sur une autre monte. Une monte sans bloc du mode nouveau dans un véhicule en mode nouveau : refus au chargement ([C1](contrat-chargement.md)). Diagonaux : carcasse plus souple (`c_py` plus faible, `σ` plus long), poussée de carrossage plus forte (NBS Monograph 122, Pacejka).
