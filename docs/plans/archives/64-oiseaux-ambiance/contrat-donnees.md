# Contrat — données

Seul lecteur de ces fichiers : `RacingGame.Frontend/Wildlife/` (`WildlifeData`, par `SceneJson`). Aucun client ni script d'import ne les ouvre : ils reçoivent espèces, modèles et `rig.json` par la description de scène ([contrat-frontiere.md](contrat-frontiere.md)).

## `content/wildlife/species.json`

`{"schemaVersion":1,"species":[{...}]}` ; champs : `id`, `kind` (`ground`, `perch`, `soar`), `flushHorizonSeconds` (H), `flushRadiusMeters` (Rf), `nearRadiusMeters` (Rn), `cruiseMps` (Vc), `climbMeters` (Hc ; altitude pour `soar`), `staggerSeconds`, `calmMinSeconds`, `calmMaxSeconds`, `flapHz`, `glide01`, `rainShelterPercent`, `wingspanMeters`, `lengthMeters`.

| id | kind | H | Rf | Rn | Vc | Hc | stagger | calm | flap | glide | pluie | env. | long. |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| white_ibis | ground | 1.4 | 18 | 15 | 11 | 12 | 0.5 | 25–45 | 3.5 | 0.2 | 60 | 0.95 | 0.60 |
| cattle_egret | ground | 1.6 | 20 | 18 | 10 | 10 | 0.4 | 20–40 | 3.0 | 0.25 | 60 | 0.90 | 0.50 |
| grackle | perch | 1.2 | 14 | 12 | 12 | 8 | 0.3 | 15–30 | 7 | 0.1 | 50 | 0.55 | 0.40 |
| turkey_vulture | soar | 0 | 0 | 0 | 11 | 90 | 0 | 0–0 | 1.5 | 0.9 | 30 | 1.70 | 0.70 |
| western_gull | ground | 1.2 | 14 | 12 | 12 | 12 | 0.6 | 15–35 | 3.0 | 0.4 | 80 | 1.35 | 0.60 |
| rock_pigeon | ground | 1.0 | 12 | 10 | 14 | 8 | 0.25 | 10–25 | 6 | 0.2 | 60 | 0.65 | 0.33 |
| american_crow | ground | 1.5 | 16 | 14 | 11 | 10 | 0.5 | 20–40 | 4 | 0.2 | 60 | 0.90 | 0.45 |
| red_tailed_hawk | soar | 0 | 0 | 0 | 12 | 70 | 0 | 0–0 | 2 | 0.85 | 30 | 1.20 | 0.55 |
| starling | ground | 1.1 | 14 | 12 | 13 | 8 | 0.2 | 10–25 | 10 | 0.15 | 50 | 0.38 | 0.21 |
| hooded_crow | ground | 1.5 | 16 | 14 | 11 | 10 | 0.5 | 20–40 | 4 | 0.2 | 60 | 0.95 | 0.46 |
| common_buzzard | soar | 0 | 0 | 0 | 11 | 80 | 0 | 0–0 | 2 | 0.85 | 30 | 1.20 | 0.52 |

## `content/stages/<id>/wildlife.json` (facultatif ; absent : aucun oiseau)

Repère **physique** (ISO 8855, mètres, comme `route.json`), lacet en radians depuis +X, sens trigonométrique.
`{"schemaVersion":1,"seed":n,"groups":[{"id","species","home":{"spots":[{"x","y","z","yaw"}]},"alternate":{"spots":[...]}}],"soar":[{"species","x","y","z","radiusMeters","count"}]}`
`alternate` facultatif, autant de points que `home`. `z` d'un point = contact (pieds). `soar` : `z` = sol sous le centre. Espèce inconnue ou fichier invalide : erreur de chargement explicite.
Repère de `vegetation.json` (Godot) vers physique : `(x, y, z)` → `(-z, -x, y)`.

## Modèles `content/wildlife/<id>/`

- `<id>.glb` : nœuds `ground_lod0`, `fly_lod0` (≤ 300 triangles), `ground_lod1`, `fly_lod1` (≤ 60) ; un matériau, texture intégrée ≤ 256² ; mêmes axes que les GLB de véhicules : Y haut, bec vers **-Z**, droite +X. Origine : pieds (`ground`), centre du corps (`fly`). Ailes de `fly` à plat, envergure réelle selon X ; `ground` ailes repliées. Espèce `soar` : mêmes quatre nœuds.
- `rig.json` : `shoulderHalfWidthMeters`, `shoulderHeightMeters`, `halfSpanMeters` (modèle `fly`) ; `neckForwardMeters`, `neckHeightMeters`, `headPitchDownDeg` (modèle `ground`, « avant » = -Z).

## Circuits

| Circuit | Espèces |
|---|---|
| sebring | white_ibis, cattle_egret, grackle, turkey_vulture |
| long_beach | western_gull, rock_pigeon |
| road_atlanta | american_crow, starling, red_tailed_hawk, turkey_vulture |
| daytona | western_gull, white_ibis, grackle, turkey_vulture |
| imola_2024 | hooded_crow, rock_pigeon, starling, common_buzzard |
