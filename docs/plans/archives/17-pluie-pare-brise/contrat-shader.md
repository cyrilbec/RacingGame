# Contrat — uniformes et rendu du pare-brise

Lu par les prompts 03 et 04. Fichiers : `src/RacingGame.Client/Vehicle/WindscreenRain.cs`, `WindscreenRain.gdshader`.

## Uniformes (le client les pousse dans `Push`, le shader les déclare)

| Uniforme | Type | Source (`WindscreenWater`) |
|---|---|---|
| `big_offset`, `small_offset` | vec2 | `DropOffsetGlass`, `SmallDropOffsetGlass` |
| `big_velocity`, `small_velocity` | vec2 | `DropVelocityGlass`, `SmallDropVelocityGlass` |
| `renew_phase` | float | `RenewPhase` |
| `blade_angle[4]` | float | angles affichés passés à `Step` (0 au-delà de `blade_count`) |
| `blade_dir[4]` | float | `BladeDirection(b)` |
| `blade_load[4]` | float | `BladeLoad(b)` |
| `edge_water[8]` | float | `EdgeWater(b, false)` en 2b, `EdgeWater(b, true)` en 2b + 1 |
| `since_wipe[128]` | float | `SinceWipe(b)[s]` en b·sectors + s |

Supprimés : `time_s` et `flow` (uniformes, `UniformTime`, `UniformFlow`, champ `_time`). Les tableaux client sont des champs alloués une fois (aucune allocation par image).

## Client

- `Present` : `air` = −`context.Motion.Velocity` + vent dans le repère de la caisse (`NVector3.Transform(WindWorldMps, NQuaternion.Inverse(state.Orientation))`) ; force spécifique = `context.Motion.SpecificForce` si `context.Motion.IsValid`, sinon (0, 0, 9,80665).
- `internal NVector3 WindWorldMps { get; set; }` (ISO monde, zéro par défaut) et `VehicleView.SetWind(NVector3)` à côté de `SetRainRate`. Le jeu n'a pas encore de vent.
- `Step(float dt, in NVector3 air, in NVector3 specificForce)` ; `DriveWindscreen` passe (0, 0, 9,80665).
- `Create` : specs `new() { InclinationRad = atan2(bounds.Size.Y, bounds.Size.Z) }` si la pente est non dégénérée (créer les specs après le calcul des bornes).

## Rendu (shader)

- Gouttes : la couche grosse lit `g − big_offset`, la petite `g − small_offset + vec2(13.7, 4.1)`. Cycle de vie `t = fract(renew_phase·(0,4 + h.y) + h.x·7)` (petite : `renew_phase·1,7`). Centre fixe `(h − 0,5)·0,3`, sans glissement dans la cellule.
- Traînée : dans le repère de la vitesse de la couche, la partie arrière (le long < 0) est divisée par 1 + min(4|v|, 1,5) ; masque × smoothstep(0,5, 0,42, max(|f.x|, |f.y|)).
- Bord net : dans le secteur de la lame (même indice que `blade_angle[i]`), un pixel en avant (`(theta − blade_angle)·blade_dir > 0`) prend `coverage` du secteur voisin `s + int(blade_dir)` (borné).
- Bourrelet : arc `a = (theta − blade_angle)·blade_dir·r` ; bande 0 < a < 0,004 + 0,01·load, réfractante (même rendu qu'une goutte) et d'opacité proportionnelle à `blade_load`.
- Dépôt : hors course, à moins de 0,06 rad de `sweep_min` / `sweep_max` et à r ≤ rayon·1,15, eau en bande d'opacité `edge_water`.
- Traces : derrière la lame, stries radiales `step(0,6, hash11(floor(r·400)))`, opacité 0,35·exp(−since_wipe/1,5).
- Coupe : masque des grosses gouttes × step(0,2, since_wipe du secteur du pixel).
- Aucune lecture de texture d'écran supplémentaire : le bourrelet et le dépôt réutilisent `sharp` et `blurred`.
