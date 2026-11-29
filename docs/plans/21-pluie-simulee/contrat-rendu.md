# Contrat — rendu GPU (carte de hauteur des gouttes, texture du film)

Lu par les prompts 01 et 05. Modèle et repère vitre : [contrat-api.md](contrat-api.md). Budget : surcoût GPU ≤ 1 ms par image (vue intérieure, Porsche, pluie I 60), mesuré par `RenderingServer.viewport_get_measured_render_time_gpu` (modèle : `gpu_ms` de `tools/verify_rain_render.gd` l. 143-154, 120 images après 10 de chauffe).

## Repère vitre côté client (`WindscreenRain.Create`)

- `bounds` = boîte englobante des maillages de la vitre dans le repère du modèle (déjà calculée, `WindscreenRain.cs` l. 64-69). Godot : +X droite, +Y haut, −Z avant.
- `O = bounds.Position` ; `ex = (1, 0, 0)` ; `ey = normalize(0, Size.Y, Size.Z)` ; `W = Size.X` ; `H = √(Size.Y² + Size.Z²)` ; `θ = atan2(Size.Y, Size.Z)` (comme aujourd'hui). Point du modèle q → vitre `((q − O)·ex, (q − O)·ey)`.
- Balai i (`VehicleWiper`) : `T = PivotInModel(i)`, `P = vitre(T.Origin)`, `q0 = vitre(T * (0, 0, 1))`, `q1 = vitre(T * (sin 0,1 ; 0 ; cos 0,1))`, `ZeroDirection = normalize(q0 − P)`, `Sense = cross(ZeroDirection, q1 − P) ≥ 0 ? +1 : −1`, `Outer = RadiusMeters(i)`, `Inner = 0,25·Outer`. Angles : `DisplayAnglesRad` tels quels.
- `WindscreenWater(specs, blades, glass, dropSpecs)` ; `Present` appelle la surcharge de `Step` **avec** force spécifique (aujourd'hui l. 141 l'omet).

## Carte de hauteur (rastérisation, pas de compute)

- `SubViewport` `TexW × TexH`, `TexW` = valeur retenue au prompt 01 (1 024 ou 2 048), `TexH = clamp(round(TexW·H/W), 64, 2048)` ; `TransparentBg = true`, `UseHdr2D = true` (RGBA16F), `RenderTargetClearMode = Always`, `RenderTargetUpdateMode = Always` si vitre mouillée, `Disabled` sinon.
- Enfant `MultiMeshInstance2D` ; `MultiMesh` : `TransformFormat = Transform2D`, `UseCustomData = true`, `InstanceCount = Capacity`, `Mesh = QuadMesh` 1 × 1 centré ; `VisibleInstanceCount = Count`.
- Tampon `float[Capacity·12]` préalloué, instance i : `[s, 0, 0, px, 0, s, 0, py, a_mm, 0, 0, 0]`, `s = 2a·TexW/W` (px), `px = x/W·TexW`, `py = (1 − y/H)·TexH`, `a_mm = 1000·a` ; envoi par `RenderingServer.MultimeshSetBuffer` une fois par image. Les gouttes ne se recouvrent pas après coalescence : pas de mélange.
- `src/RacingGame.Client/Vehicle/WindscreenDrops.gdshader` :
```glsl
shader_type canvas_item;
render_mode blend_disabled, unshaded;
uniform float inv_sin_contact = 1.1547005;   // 1/sin(60°)
uniform float cot_contact = 0.5773503;       // cot(60°)
varying float a_mm;
void vertex() { a_mm = INSTANCE_CUSTOM.x; }
void fragment() {
	vec2 d = (UV - 0.5) * 2.0; float r2 = dot(d, d);
	if (r2 > 1.0) { discard; }
	COLOR = vec4((sqrt(inv_sin_contact * inv_sin_contact - r2) - cot_contact) * a_mm, 1.0, 0.0, 1.0);  // R hauteur (mm), G masque
}
```

## Film

`Image` `Format.Rf` `CellsX × CellsY` créée une fois, `ImageTexture` créée une fois ; par image : épaisseur en µm copiée dans un `float[]` préalloué **en inversant les lignes** (ligne d'image 0 = j = CellsY − 1), `Image.SetData` puis `ImageTexture.Update`.

## `src/RacingGame.Client/Vehicle/WindscreenGlass.gdshader` (remplace `WindscreenRain.gdshader`)

- `shader_type spatial; render_mode blend_mix, depth_draw_never, cull_disabled, unshaded, shadows_disabled;` ; `varying vec3 model_pos` et `vertex()` identiques à `WindscreenRain.gdshader` l. 32-36.
- Uniformes : `screen_tex` (`hint_screen_texture, repeat_disable, filter_linear_mipmap`), `model_from_mesh` (mat4), `glass_origin`, `glass_x`, `glass_y` (vec3), `glass_size` (vec2, m), `drop_tex`, `film_tex` (`filter_linear, repeat_disable`), `drop_texel` (vec2, 1/TexW, 1/TexH), `drop_texel_mm` (vec2, 1000·W/TexW, 1000·H/TexH), `refraction = 0.015`, `film_full_um = 40.0`, `film_blur = 2.5`.
- `fragment()` :
```glsl
vec3 q = model_pos - glass_origin;
vec2 uv = vec2(dot(q, glass_x) / glass_size.x, 1.0 - dot(q, glass_y) / glass_size.y);
if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) { ALPHA = 0.0; } else {
	vec2 dm = texture(drop_tex, uv).rg; float mask = dm.g;
	float sx = (texture(drop_tex, uv + vec2(drop_texel.x, 0.0)).r - texture(drop_tex, uv - vec2(drop_texel.x, 0.0)).r) / (2.0 * drop_texel_mm.x);
	float sy = (texture(drop_tex, uv - vec2(0.0, drop_texel.y)).r - texture(drop_tex, uv + vec2(0.0, drop_texel.y)).r) / (2.0 * drop_texel_mm.y);
	vec3 n = normalize(vec3(-sx, -sy, 1.0));
	float f = clamp(texture(film_tex, uv).r / film_full_um, 0.0, 1.0);
	vec3 col = textureLod(screen_tex, SCREEN_UV + n.xy * refraction * mask, film_blur * f * (1.0 - mask)).rgb;
	ALBEDO = col * (1.0 - 0.6 * (1.0 - n.z) * mask);   // bord des gouttes plus sombre (réflexion totale)
	ALPHA = max(mask, 0.6 * f);
}
```

## Vérification (`tools/verify_rain_render.gd`, `VehicleView.Cockpit.DriveWindscreen`)

- `DriveWindscreen` rend en plus `drops` (`Drops.Count`), `instances` (`VisibleInstanceCount`), `film_volume` ; `coherent()` exige `drops == instances` au lieu de l'écart couverture modèle-shader ; `ShaderCoverage`/`ShaderUnswept` supprimés.
- Nouvelle API de vérification `WindscreenRain.SetOverlayForVerification(bool)` ; mesure : `gpu_ms` vitre mouillée (balais arrêtés, 40 s de pluie I 60) avec et sans calque ; échec si l'écart > 1,0 ms ; ligne `INFO  Pare-brise simulé : <n> gouttes, surcoût GPU <x> ms`.
