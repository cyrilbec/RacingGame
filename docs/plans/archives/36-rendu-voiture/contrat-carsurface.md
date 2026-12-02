# Contrat — shader `CarSurface`

## Fichiers

- `Vehicle/CarSurface.gdshaderinc` : uniformes et fonctions communes.
- `Vehicle/CarSurface.gdshader` : `render_mode cull_back` + `#include`.
- `Vehicle/CarSurfaceDouble.gdshader` : `render_mode cull_disabled` + `#include`.
- Tous deux sont `shader_type spatial`, `diffuse_burley` et `specular_schlick_ggx` (valeurs par défaut).

Repère voiture : positions et normales du modèle (X droite, Y haut, Z arrière), en mètres.

Dans `vertex()` :
- `v_car_pos = (car_world_to_local * MODEL_MATRIX * vec4(VERTEX,1)).xyz` ;
- `v_car_nrm`, calculé de même avec `w = 0` puis normalisé ;
- `v_ao` (prompt 04).

## Recopie depuis le `StandardMaterial3D` source

| Uniforme | Source |
|---|---|
| `albedo_color` (vec4, source_color) | `AlbedoColor` |
| `albedo_tex` (source_color, `hint_default_white`, filtre anisotrope avec mipmaps) | `AlbedoTexture` |
| `uv1_scale`, `uv1_offset` (vec3) | `Uv1Scale`, `Uv1Offset` |
| `normal_tex` (`hint_normal`), `use_normal` (bool), `normal_scale` | `NormalTexture`, `NormalEnabled`, `NormalScale` |
| `metallic`, `metallic_tex` (`hint_default_white`), `metallic_ch` (vec4 masque) | `Metallic`, `MetallicTexture`, `MetallicTextureChannel` |
| `roughness`, `roughness_tex`, `roughness_ch` | idem |
| `emission` (vec3), `emission_tex`, `emission_energy` | seulement si `EmissionEnabled` (sinon 0) |
| `alpha_scissor` (-1 = aucun) | `AlphaScissorThreshold` si `Transparency == AlphaScissor` |

## Rôle et peinture (prompt 02)

Uniformes :

| Uniforme | Défaut | Sens |
|---|---|---|
| `role_paint` | 0 | 1 pour `paint` |
| `clearcoat_amount` | 0 | `paint` → `visual.paint.clearcoat` ; `carbon` → 1 ; sinon 0 |
| `clearcoat_rough` | 0,03 | rugosité du vernis |
| `flake_amount` | 0 | `paint` seulement |
| `flake_density` | 900 cellules/m | taille des paillettes |
| `flake_normal` | 0,15 | perturbation de normale par paillette |
| `flip_color` (vec3), `flip_amount` | 0 | effet nacré |
| `orange_peel` | 0,012 | `paint` et `carbon` |

Calculs :
- **Métal et rugosité source** : `m = metallic * dot(texture(metallic_tex,uv), metallic_ch)`, `r` de même. En atlas, les paillettes sont pondérées par `w = role_paint * m` et le vernis par `clearcoat_amount * (1 - smoothstep(0.6, 0.9, r))`.
- **Paillettes** :
  - cellule `c = floor(v_car_pos * flake_density)` ; vecteur aléatoire `h = hash33(c) * 2 - 1` ;
  - atténuation `f = flake_amount * w * (1 - smoothstep(0.4, 1.0, length(fwidth(v_car_pos * flake_density))))` ;
  - `NORMAL = normalize(NORMAL + f * flake_normal * h)`, l'aléa étant isotrope dans n'importe quel repère ;
  - métal et rugosité : `METALLIC = mix(m, 1.0, f*0.8)`, `ROUGHNESS = mix(r, 0.28, f)`.
- **Effet nacré** : `ALBEDO = mix(albedo, flip_color, flip_amount * pow(1 - clamp(dot(NORMAL, VIEW), 0, 1), 2))`.
- **Peau d'orange** : `NORMAL += orange_peel * (valeur_bruit3(v_car_pos * 40) - 0.5) * 2` (vecteur), puis normaliser.
- **Sorties** : `CLEARCOAT = vernis`, `CLEARCOAT_ROUGHNESS = clearcoat_rough`.
- **Si le vernis suit la normale perturbée** (grain visible sur la capture) : ramener `flake_normal` à 0,06 et le consigner dans « Acquis ».

## Uniformes réservés aux prompts suivants (déclarés en 02, à valeur neutre)

| Uniforme | Défaut | Prompt |
|---|---|---|
| `car_world_to_local` (mat4) | identité | posé par `VehicleSurfaceMaterials.Present` |
| `ao_volume` (sampler3D, `hint_default_white`), `ao_min`, `ao_size` (vec3), `ao_strength` | `ao_strength` = 0 | 04 : `AO = mix(1, texture(ao_volume, (v_car_pos + v_car_nrm*0.03 - ao_min)/ao_size).r, ao_strength)`, `AO_LIGHT_AFFECT = 0.15` |
| `ground_y`, `wheel_center[4]` (vec3), `wheel_radius` | 0 | 05 |
| `dirt_spray`, `dirt_front`, `dirt_top`, `wet`, `brake_dust` | 0 | 05 |
| `scratch` (vec4 : avant, arrière, gauche, droite) | 0 | 05 |
| `role_rim`, `role_disc`, `disc_glow` (vec4 : rgb + énergie) | 0 | 05-06 |
| `speed_mps` | 0 | 05 |
