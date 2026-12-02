# Contrat — salissures, pluie, frein, rayures (prompt 05)

## Quantités (C#, `Vehicle/VehicleSurfaceState.cs`, sans allocation dans `Present`)

Entrées `FrameView`, via `VehiclePresentContext`, `dt = DeltaSeconds` :
- `v = Dynamics.SpeedMps` ;
- `rain = Weather.Rain01` ;
- `off` = part des roues dont `Tyres.Emissions[i]` est valide (`Presence` bit 7) et dont `Surface` vaut `Grass`, `Gravel`, `Sand` ou `Dirt` (`HostSurfaceKind`) ;
- `wetTrack = 1` si une roue valide est sur `TarmacWet`, ou si `rain > 0.05`.

`d = v * dt` (m). Toutes les quantités sont bornées à [0, 1] :
- `dirt_spray += d * (1/300000 + off/400 + wetTrack/40000)` ;
- `dirt_front += d / 150000` ;
- `dirt_top += d * off / 2000`, puis `dirt_top -= dt * rain / 600` (lavage) ;
- `brake_dust += d / 100000` ;
- `wet` tend vers `cible = clamp(rain*1.5 + off*wetTrack*0.5, 0, 1)` : vers le haut avec τ = 20 s, vers le bas avec τ = 180 s / (1 + v/30). Discrétisation `wet += (cible - wet) * (1 - exp(-dt/τ))`.

Autres sorties :
- **Incandescence** de chaque disque (`Tyres.BrakeDiscTemperatureC[i]`, Presence bit 3) :
  - `g = smoothstep(450, 900, T)` ;
  - couleur : linéaire par morceaux (0,6 ; 0,05 ; 0) à 450 °C, (1 ; 0,35 ; 0,05) à 750 °C, (1 ; 0,65 ; 0,3) à 950 °C ;
  - énergie `6 g²` ;
  - un `ShaderMaterial` dupliqué par disque : le maillage du rôle `brakeDisc` est rattaché à la roue dont le centre est le plus proche du centre de son AABB.
- **Rayures** : `scratch` vec4 = `clamp(crush / 0.05 m)` par direction (avant, arrière, gauche, droite). Correspondance `DamageZone` → direction : lire l'enum, chaque zone va à une ou deux directions (maximum), à consigner dans « Acquis ».
- `Reset()` remet tout à 0.
- `SetSurfaceStateForVerification(string)` sur `VehicleView` fige l'état :
  - `"sale"` : spray 0,8, front 0,6, top 0,5, poussière de frein 0,7 ;
  - `"pluie"` : `wet` 1 ;
  - `"degats"` : `scratch` (0,8 ; 0 ; 0,6 ; 0) ;
  - `"propre"` : tout à 0.

## Shader (`CarSurface.gdshaderinc`), `h = v_car_pos.y - ground_y`, `n = v_car_nrm`

**Expositions** dans [0, 1] :
- `e_low = 1 - smoothstep(0.15, 0.55, h)` ;
- pour chaque roue `w`, `q = v_car_pos - wheel_center[w]` :
  `e_w = exp(-(q.x/0.45)²) * smoothstep(-0.1, 0.3, q.z) * exp(-max(q.z, 0)/1.2) * (1 - smoothstep(0.1, 0.6, q.y))` ;
- `e_spray = max(e_low*0.7, max des e_w)` ;
- `e_front = smoothstep(0.3, 0.9, -n.z)` ;
- `e_top = smoothstep(0.5, 0.9, n.y)`.

**Couverture** : `cov(e, a) = smoothstep(1 - a, 1.25 - a, e * (0.6 + 0.4 * bruit))`, avec `bruit = valeur_bruit3(v_car_pos*6)*0.6 + valeur_bruit3(v_car_pos*25)*0.4`. On en tire `c = max(cov(e_spray, dirt_spray), cov(e_front, dirt_front)*0.7, cov(e_top, dirt_top))`. Effet :
- couleur de saleté `mix((0.42,0.38,0.32), (0.18,0.15,0.11), wet)` ;
- `ALBEDO = mix(ALBEDO, saleté, c*0.85)` ;
- `ROUGHNESS = mix(R, mix(0.85, 0.45, wet), c)` ;
- `CLEARCOAT *= 1 - c` ; `METALLIC *= 1 - c` ; paillettes multipliées par `1 - c`.

**Pluie** (`wet > 0`) :
- `CLEARCOAT_ROUGHNESS = mix(cr, 0.02, wet)` ; les surfaces sans vernis prennent `ROUGHNESS *= 1 - 0.5*wet` et `ALBEDO *= 1 - 0.25*wet*(1 - m)` ;
- **gouttes** si `n.y > 0.2` : cellules `floor(v_car_pos*60)`, une goutte quand `hash < wet * 0.6 * (1 - smoothstep(5, 15, speed_mps))`. Dôme de rayon 0,35 cellule autour d'un centre aléatoire ; normale perturbée par le gradient du dôme (×0,6) ;
- **coulures** sur les surfaces verticales (`abs(n.y) < 0.5`) : direction `dir = normalize(mix((0,-1,0), (0,0,1), clamp(speed_mps/25, 0, 1)))`, projetée sur la surface. Motif `valeur_bruit3` étiré : 40/m en travers, 4/m le long, défilant à `TIME * (0.3 + speed_mps*0.05)`. Seuil 0,7, ce qui donne `ROUGHNESS` 0,05 et un assombrissement de 0,15.

**Poussière de frein** (`role_rim`) : `ALBEDO = mix(ALBEDO, (0.12,0.11,0.10), brake_dust*0.7*bruit)`, `ROUGHNESS` vers 0,7.

**Disques** (`role_disc`) : `EMISSION += disc_glow.rgb * disc_glow.a`.

**Rayures** :
- poids `wf = smoothstep(0.55, 0.85, -zn)`, `wb = smoothstep(0.55, 0.85, zn)`, `wl = smoothstep(0.55, 0.85, -xn)`, `wr = smoothstep(0.55, 0.85, xn)`, où `xn` et `zn` sont `v_car_pos` normalisé dans [-1, 1] par `ao_min`/`ao_size`, ou à défaut par les uniformes de boîte posés par le prompt 05 ;
- masque `s = dot(scratch, (wf, wb, wl, wr))` × lignes horizontales `step(0.8, valeur_bruit3(v_car_pos * (8, 120, 3)))` ;
- effet : `CLEARCOAT = 0`, `ROUGHNESS = 0.6`, `ALBEDO = 0.55` gris apprêt, ou 0,05 pour `carbon`.
