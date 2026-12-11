# C3 — Verticale, suspension et aéro

Décision : [decision.md](decision.md). Lu par 108-01, 108-03, 108-07, 109-02, 109-11. Conventions et ordre du pas : [C2](contrat-etat-cadence.md). Paramètres et sources : [C6](contrat-calibrage.md).

## Modèle

Par coordonnée généralisée `q` (m, compression positive en bosse), roue non suspendue de masse `m_u` (15 à 60 kg, défaut : manifeste `unsprungMassKg`). Efforts : ressort `F = k_s (x_s − x_0)` avec `x_s` intégré par le rapport de levier `MR_s(q)` ; barre `F = ± k_a (x_G − x_D)` ; pompage `F = k_h (x_G + x_D)/2 + butée de pompage` ; amortisseur à quatre pentes (`c_bv`, `c_hv`, `v_c`, compression et détente distinctes) ; butée `F = k_1 δ + k_3 δ³ + c_b δ̇` pour `δ = x − jeu > 0` ; limites de course par impulsions (existant). Pneu radial : `Fz = max(0, k_z ρ + c_z ρ̇)` avec `k_z = k_z0 (1 + k_2 ρ)`, jamais tractif.

Raideurs ramenées à la roue : pompage `K_h = MR_s² k_s + MR_h² k_h / 2`, roulis `K_r = MR_s² k_s + 2 MR_a² k_a`. Effort transmis au châssis : opposé, inertie de roue comprise (comme le solveur actuel), appliqué une seule fois.

Réaction des couples (ajout nécessaire) : `brakeMount` = `outboard` (réaction sur le porte-moyeu) ou `inboard` (sur le châssis), `driveshaft` = `inboard` ou `outboard`. Défaut : `outboard` et `inboard`, ce que le solveur actuel suppose implicitement.

## Intégration verticale (aucune itération)

```text
pour chaque coordonnée (ou paire (q_G, q_D) d'un train lié, résolue par la règle de Cramer 2×2) :
  contact_n  = (k_z ρ_n + c_z ρ̇_n) > 0
  k_eff = contact_n·k_z,tan + MR_s² k_s + butée_tan + ...   (tangentes évaluées en S_n)
  c_eff = contact_n·c_z + MR_s² c_amort(v_n) + c_b
  Δq̇ = dt·Q_n / (m + dt·c_eff + dt²·k_eff)
  q̇ ← q̇ + Δq̇ ; q ← q + dt·q̇ ; puis limites par impulsions
```

`Q_n` est l'effort généralisé complet calculé depuis S_n (étapes 3 à 7). Le châssis reste en Euler semi-implicite. Stabilité inconditionnelle ; amortissement numérique d'un mode `ω` : `ζ_num = ω dt / 2` (5,7 % pour 114 rad/s à 1 000 Hz, 2,9 % à 2 000 Hz). La perte de contact annule `k_z` et `c_z` dans la tangente ; la reprise est amortie sans rebond numérique.

Aéro : hauteurs de caisse et assiette lues sur la pose de S_n aux points de référence de la carte d'appui ; aucun filtre. Raideur de pompage effective à vérifier : `K_h − ∂F_aéro/∂h`, avec `(∂F/∂h) dt² / M ≪ 1` (valeur de référence `2e5 × 1e-6 / 1000 = 2e-4`).

## Cas numériques (valeurs analytiques, indépendantes du code)

`g = 9,80665 m/s²`. Fixture « coin » : `m_s = 300 kg`, `m_u = 35 kg`, `k_z = 300 kN/m`, `k_s = 150 kN/m` (`MR = 1`), `c_s = 4 500 N·s/m`, `c_z = 200 N·s/m`.

| Id | Entrées | Résultat attendu | Tolérance |
| --- | --- | --- | --- |
| V1 | Fixture coin, lâchée à l'équilibre, 5 s | compression pneu `(m_s+m_u) g / k_z` = 10,951 mm ; ressort `m_s g / k_s` = 19,613 mm | 1 % à 400, 1 000 et 2 000 Hz |
| V2 | Fixture coin sans amortissement, impulsion | périodes propres 346,43 ms et 55,05 ms ; modes `f = 2,887` et `18,166 Hz` | période mesurée : 3 % à 400 Hz, 1 % à 1 000 Hz, 0,5 % à 2 000 Hz (le schéma décale `atan(ω dt)/(ω dt)`) |
| V3 | `m = 15 kg`, `k_eff = 2,4 MN/m` (`ω = 400 rad/s`), sans amortissement | énergie après 10 pas : `(1 + (ω dt)²)⁻¹⁰` = 0,2267 à 1 000 Hz, 0,6756 à 2 000 Hz ; énergie jamais croissante | 0,1 % relatif ; passivité exacte |
| V4 | Roue seule, `m = 20 kg`, `k_z = 300 kN/m`, `c_z = 0`, lâchée de 0,05 m | temps de chute 100,98 ms, vitesse d'impact 0,990 m/s ; durée de contact `π √(m/k_z)` = 25,65 ms ; `Fz ≥ 0` à tout pas ; énergie après rebond ≤ avant | chute ± 1 ms (1 000 Hz), ± 2,5 ms (400 Hz) ; contact 10 % ; passivité exacte |
| V5 | `k_s = 150 kN/m`, `k_h = 50 kN/m`, `k_a = 60 kN/m`, `MR_s = MR_h = 1`, `MR_a = 0,8` ; +1 000 N sur les deux roues puis ±1 000 N | `K_h` = 175 kN/m, soit 5,714 mm ; `K_r` = 226,8 kN/m, soit 4,409 mm | 0,1 % |
| V6 | Butée `k_1 = 2e5 N/m`, `k_3 = 5e9 N/m³`, `δ = 5 mm`, `δ̇ = 0` | `F = 1 000 + 625` = 1 625 N | 0,1 % |
| V7 | `½ ρ SCz V²` avec `ρ = 1,225 kg/m³` (donnée d'essai), `SCz = 3,0 m²`, `V = 60 m/s`, 45 % sur l'avant, `K_h = 175 kN/m` par roue | appui 6 615 N ; compression avant 8,505 mm | 0,5 % |
| V8 | Même cas, échelon de vitesse de 0 à 60 m/s au pas `n` | l'effort aéro du pas `n` ne dépend pas de la pose du pas `n` | exact (retard d'un pas) |
| K1 | Anti-plongée, frein `outboard`, `ε = 4°`, empattement 2,7 m, hauteur de centre de gravité 0,48 m, 62 % du freinage à l'avant | `AD = tan ε × (l / h) × 0,62` = 24,4 % | 1 % |
| K1b | Même cas, frein `inboard` | réaction sur le châssis : `AD` du cas outboard moins la part du couple de frein, pas de double comptage (somme des réactions = couple appliqué) | 0,1 % sur le bilan |

Mise en évidence d'échec : chaque scénario doit échouer sur le chemin opt-in incomplet avec la cause attendue (par exemple V5 sans élément de pompage donne `K_h = 150 kN/m`).

## Compatibilité

Mode historique : `IntegrateSuspensionTravel` et ses sous-pas restent inchangés (empreintes H1 de [C1](contrat-chargement.md)). Le mode nouveau ne partage avec lui que les tables de cinématique et leurs producteurs.
