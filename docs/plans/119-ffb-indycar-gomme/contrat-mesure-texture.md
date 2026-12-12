# Contrat — rapport « texture FFB »

Lu par les prompts 01, 02 et 06. Rapport sans assertion (le harnais affiche, n'échoue que sur exception ou valeur non finie).

## Enregistrement

- Un contrôle par voiture, pour `2024_porsche_992_gt3_r`, `porsche_992_gt3_cup`, `mercedes_amg_gt3`, `indycar_2026_road` :
  `texture FFB : <id> : allègement, ripage et volant lâché (rapport)`. Itération : `RG_ONLY="texture FFB"`.
- Construit `FfbPhysicsScenarios` avec les spécifications de la voiture et une fréquence de **1 000 Hz** (défaut du jeu). Les contrôles Porsche existants de `Program.RunFfbPhysics` restent inchangés, à 400 Hz.
- Grandeur mesurée : couple de colonne **physique** `T` (N·m, avant poids, mécanique de direction à 0), surface `TarmacDry`, piste plane du scénario existant.

## Mesures (une ligne de sortie chacune, format `clé = valeur unité`)

| Clé | Manœuvre | Définition |
| --- | --- | --- |
| `R98` | Rampe de `FfbPhysicalScenarios.RampToLimit` (rayon 24 m) jusqu'à la saturation de l'essieu avant | `T` à 98 % du pic d'effort latéral de l'essieu ÷ max de `T` sur la rampe, en %. Bande visée : 75 à 92 % |
| `MzRatio` | Même rampe, roue avant extérieure | angle de dérive au pic de Mz ÷ angle au pic de Fy. Bande visée : 0,38 à 0,55 |
| `HF_sous` | Rayon 24 m, vitesse tenue à 90 % de la vitesse de saturation `v_sat` de la rampe ; 1 s de mise en régime, puis 3 s mesurées | RMS de `T − PB20(T)`, N·m, où `PB20` est le passe-bas du premier ordre à 20 Hz, discrétisé `y += (1 − exp(−2π·20·dt))·(x − y)` |
| `HF_ripage` | Idem à 105 % de `v_sat` (sous-virage tenu, avant en glissement) | même définition |
| `H` | — | `HF_ripage / max(HF_sous, 1e-4)` |
| `f_HF` | Ripage | fréquence dominante de `T − PB20(T)` : nombre de passages à zéro ÷ (2 × 3 s), Hz |
| `Lache50`, `Lache150`, `Lache243` | Volant lâché comme `FfbReferenceScenarios.PhysicsOnlyReferenceReport`, mécanique de direction de la voiture **active** | amplitude d'angle après 5 s, rad ; cible < 0,03 |

Si une voiture ne tient pas 243 km/h ou ne sature pas sur la rampe, la ligne porte `n/a (raison)` au lieu d'une valeur.

## Critères du plan (appliqués par les prompts 02, 03 et 06, jamais par le rapport)

- A (prompt 02) : `R98` et `MzRatio` dans leurs bandes, `Lache*` < 0,03 rad, pour chaque voiture ; sinon la raison est consignée.
- Porte C′ (prompt 03) : continuer si `H` de l'IndyCar < 3.
- C′ (prompt 06) : `H` ≥ 3 pour l'IndyCar, et `HF_sous` au plus 1,2 fois sa valeur après A, pour chaque voiture.
