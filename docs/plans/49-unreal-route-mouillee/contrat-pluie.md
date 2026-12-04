# Contrat — pluie vivante et reflets

Tout se calcule dans `Shaders/RgRoad.ush` (fonctions `RgRipples`, `RgImpacts`, `RgRunoff`) et alimente `M_RgRoadNormal`. Unités : positions monde Unreal en cm, converties en m (`Pm = WorldPosition.xy / 100`) ; temps = `View.GameTime` en s (nœud Time).

## 1. Anneaux dans l'eau stagnante (parité avec Godot)

`g1 = road_ripple_gradient(Pm · 4, t, RainDensity) · 0,1 · standing` (portage de `RoadState.gdshaderinc` l.62-81). Pour `RippleQuality` = 2, s'ajoute une seconde octave : `0,5 · road_ripple_gradient(Pm · 9,2 + (17 ; 31), t · 1,3, RainDensity) · 0,1 · standing`.

## 2. Impacts sur le film (hors eau stagnante)

Cellule de 6 cm : `q = Pm / 0,06`, `c = floor(q)`, une seule cellule (sans voisines). `h1 = road_noise(c)`, `h2 = road_noise(c + 17,3)`, `h3 = road_noise(c + 41,7)`. Si `h3 > 0,5 · RainDensity` : aucun impact. Sinon `phase = frac(t / 0,25 + h2)`, `d = q − (c + (h1, h2))`, `r = |d|`, `bosse = (1 − phase) · exp(−r² · 40)`, `g2 = bosse · d / max(r ; 1e-3) · 0,06 · w · (1 − standing)`.

## 3. Ruissellement le long de la pente

`N` = normale monde du sommet. `pente = |N.xy|` ; si `pente` < 0,01 : aucun ruissellement. Direction de descente `dir = N.xy / pente`, perpendiculaire `perp = (−dir.y ; dir.x)`. Vitesse `v = min(0,8 ; 0,4 · sqrt(pente / 0,05))` m/s. Coordonnées `u = dot(Pm, dir) − v · t`, `s = dot(Pm, perp)`. Bruit de valeur `VN(x, y)` : interpolation bilinéaire, poids `smoothstep`, de `road_noise` aux quatre coins entiers. `f(s) = VN(s · 40 ; u · 4)`, `df = (f(s + 0,01) − f(s − 0,01)) / 0,02`, `g3 = perp · df · 0,03 · w · (1 − standing) · min(1 ; pente / 0,03)`.

## Normale et opacité

- `G = (g1 + g2 + g3, 0)` en espace monde (composante z nulle). Termes coupés selon `RippleQuality` (table ci-dessous).
- `On = max(standing · step(1e-3, RainDensity) ; w · (1 − standing) · actif23)`, où `actif23` = 1 si les impacts ou le ruissellement sont actifs, 0 sinon.
- Valeur de `M_RgRoadNormal` : `normalize(N + G / max(On ; 1e-3))`, opacité `On`. « Tangent Space Normal » faux.
- Test `RacingGame.Road.Runoff` (miroir C++ `RacingRoad::RunoffDirection`) : `N` = (0,0499 ; 0 ; 0,99875) → `pente` = 0,0499, `dir` = (1 ; 0), `v` = 0,3995 à 1e-3 ; `N` = (0 ; 0 ; 1) → aucun ruissellement.

## Qualité (`RippleQuality`, posé par `RacingRender::ApplyQuality`)

| Préréglage | `RippleQuality` | Anneaux | Impacts | Ruissellement |
|---|---|---|---|---|
| Bas | 0 | non | non | non |
| Moyen | 1 | une octave | non | non |
| Haut | 1 | une octave | oui | oui |
| Ultra | 2 | deux octaves | oui | oui |

`Flags.w` porte `RippleQuality` ; le matériau reçoit en plus un scalaire `Effects` : 0 Bas et Moyen, 1 Haut et Ultra (impacts et ruissellement).

## Reflets de l'eau stagnante (prompt 09)

- Lumen trace les reflets jusqu'à la rugosité `r.Lumen.Reflections.MaxRoughnessToTrace` (défaut moteur 0,4 ; à relever par `-ListCVars`). L'eau stagnante (0,02) et le film (0,05) sont dessous : aucun réglage nécessaire si la valeur lue est ≥ 0,1.
- Bas (sans reflets Lumen) : réflexions d'écran (`r.SSR.Quality` 2 par `RacingRender::SetCVarOptional` dans `ApplyQuality` Bas), à vérifier par la planche.
- Planche `p09` : `-State mouille` en Haut et en Ultra. Contrôle à l'œil : ciel et décor reflétés dans les flaques des vues `depart` et `rasant`. `gpu_ms` relevé pour les deux préréglages et comparé à la planche `mouille` du prompt 07.
