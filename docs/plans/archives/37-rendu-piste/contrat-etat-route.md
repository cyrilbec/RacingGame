# Contrat — état de la route dans les matériaux opaques

Lu par les prompts 06, 07 et 08. Source des formules : `src/RacingGame.Client/Track/RubberOverlay.gdshader` (uniformes lignes ~4-19, `cell()` ~23-35, fragment ~67-120), à déplacer sans changer le résultat.

## Uniformes globaux (`project.godot`, `[shader_globals]`)

| Nom | Type | Contenu |
|---|---|---|
| `rg_road_rubber` | sampler2D | RGB8 gomme, billes, débris (texture de `RubberOverlay.UploadRubber`) |
| `rg_road_water` | sampler2D | R8 eau (`UploadWater`) |
| `rg_road_grid` | vec4 | `station_cells`, `lateral_cells`, `texture_width`, `road_length` |
| `rg_road_grid_b` | vec4 | `half_width`, `water_station_cells`, `water_lateral_cells`, `water_texture_width` |
| `rg_road_water_look` | vec4 | `water_half_width`, `wetness`, `wetness_reference`, `rain_density` |
| `rg_road_flags` | vec4 | `has_rubber`, `has_water`, `debug_mode` (0 aucun, 1 coordonnées, 2 classement), réservé |

Valeur nulle par défaut : un shader qui les lit sans données ne change rien.

## Publication (client)

- `Track/RoadStateTextures.cs` : extrait de `RubberOverlay.cs` (`Present` ~59-87, `UploadRubber` ~122-137, `UploadWater` ~140-155). Il garde les textures et la cadence (au plus toutes les 0,25 s, seulement quand `FrameView.Ground.RubberRevision` ou `WaterRevision` change).
- Il publie les textures et les valeurs par `RenderingServer.GlobalShaderParameterSet`.
- `RubberOverlay` lit ces mêmes valeurs. Il n'est installé que si `StageMaterials.ApplyRoad` n'a reconnu aucun matériau.

## Fichier d'inclusion `Track/RoadState.gdshaderinc`

- `bool road_valid(vec2 uv2)` : vaut `uv2.y < 500.0 && rg_road_grid.w > 0.0`.
- `vec3 road_rubber(vec2 so)` : gomme, billes, débris de 0 à 1, interpolés comme dans `RubberOverlay`. `so = (mod(s, L), offset)`.
- `float road_water_depth(vec2 so)` : `h` (m), décodage `0,005·v²`, interpolation sur 4 cellules.
- `void road_state_apply(vec2 so, vec3 world_pos, float time, inout vec3 albedo, inout float roughness, inout float specular, inout vec3 normal_view)` : mêmes effets que le fragment de `RubberOverlay`, appliqués aux sorties opaques au lieu d'un mélange alpha :
  - assombrissement par la gomme et lissage ;
  - billes claires et débris granuleux ;
  - eau, avec `w = 1 − exp(−h/H0)`, albedo × `(1 − 0,35·w)` et rugosité vers 0,05 ;
  - au-delà de 1 mm, eau stagnante : rugosité 0,02 et ondulations selon `rain_density`.
- Diagnostic : `debug_mode = 1` donne des bandes de 5 m en abscisse et des lignes tous les 1 m en décalage (sortie dans `ALBEDO`, émission nulle). `debug_mode = 2` donne une teinte unie : route vert, vibreur bleu.
- Opaque : le SSR s'applique.
- `RubberOverlay.gdshader` inclut ce fichier et garde son mélange alpha (repli).

## Shader `Track/RoadSurface.gdshader`

- Uniformes repris du `StandardMaterial3D` remplacé :
  - `albedo_tex`, `albedo_color`, `uv1_scale`, `uv1_offset` ;
  - `normal_tex`, `normal_scale`, `use_normal` ;
  - `roughness_tex`, `roughness_value`, `metallic_value` ;
  - `road_kind` (0 route, 1 vibreur).
- `fragment` : base du matériau, puis `road_state_apply` si `road_valid(UV2)`.
- Les prompts 07 (asphalte) et 08 (vibreurs) ajoutent leurs inclusions entre ces deux étapes. `AcMultilayer.gdshader` fait de même lorsque `road_state` est vrai.
