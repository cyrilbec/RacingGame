# Contrat — gomme et eau sur la route

## Textures (`Source/RacingGame/RacingRoadTextures.h/.cpp`)

```cpp
namespace RacingRoad
{
	// RGB8 -> B8G8R8A8 : B = rgb[2], G = rgb[1], R = rgb[0], A = 255.
	void RgbToBgra(const uint8* Rgb, int32 Pixels, uint8* Bgra);
}

class FRacingRoadTextures
{
public:
	// Appelé à chaque image après TickHost ; envoie une texture quand sa révision change et qu'au moins 0,25 s (temps réel) a passé depuis son dernier envoi.
	void Update(URacingHostSubsystem& Host, const rg_frame_view& View, const rg_road_overlay_info& Info, float RealDt);
	UTexture2D* Rubber = nullptr;   // PF_B8G8R8A8, W x H de l'info
	UTexture2D* Water = nullptr;    // PF_G8
	bool bHasRubber = false, bHasWater = false;
};
```

- Création : `UTexture2D::CreateTransient(W, H, Format)`, `SRGB = false`, `Filter = TF_Nearest`, `AddressX = AddressY = TA_Clamp`, `NeverStream = true`, `UpdateResource()`. Envoi : `UpdateTextureRegions(0, 1, Région entière, Pas = W·4 (gomme) ou W (eau), Octets par pixel = 4 ou 1, Données, Libération)`, avec une copie sur le tas libérée dans le rappel.
- Révision 0, ou info absente (`*_station_cells` = 0) : `bHas* = false`, aucune création.
- Test `RacingGame.Road.Bgra` : `[10, 20, 30, 1, 2, 3]` → `[30, 20, 10, 255, 3, 2, 1, 255]`.
- Textures tenues par `UPROPERTY` dans `ARacingRoadSurface` (pas de ramasse-miettes).

## Paramètres des matériaux (instances dynamiques de `ARacingRoadSurface`)

| Paramètre | Type | Valeur |
|---|---|---|
| `RubberTex`, `WaterTex` | objet texture | textures ci-dessus (texture noire 1×1 tant qu'absentes) |
| `RoadLength` | scalaire | `road_length_m` |
| `RubberGrid` | vecteur | (`rubber_station_cells`, `rubber_lateral_cells`, `rubber_width`, `rubber_half_width_m`) |
| `WaterGrid` | vecteur | (`water_station_cells`, `water_lateral_cells`, `water_width`, `water_half_width_m`) |
| `WaterLook` | vecteur | (`water_wetness_reference_m`, `Wetness`, `RainDensity`, 0) |
| `Flags` | vecteur | (`bHasRubber`, `bHasWater`, `DebugMode`, `RippleQuality`) |

- `Wetness` = `clamp(View.weather.look.off_road_wetness, 0, 1)`. `RainDensity` = `clamp(View.weather.hud_intensity_percent / 100, 0, 1)`. Valeurs écrites à chaque image.
- `RippleQuality` : contrat-pluie.md, table des préréglages.

## Shader `src/clients/RacingGame.Client.Unreal/Shaders/RgRoad.ush`

Portage, ligne à ligne, de `src/clients/RacingGame.Client.Godot/Track/RoadState.gdshaderinc` l.15-124 (`road_noise`, `road_rubber_cell`, `road_water_cell`, `road_rubber`, `road_water_depth`, `road_ripple_gradient`, et les calculs de `road_rubber_apply` et `road_water_apply`). Correspondances : `vec` → `float`, `mix` → `lerp`, `fract` → `frac`, `mod(a, b)` → `a - b * floor(a / b)`, `texelFetch(t, p, 0)` → `T.Load(int3(p, 0))`. Uniformes Godot → paramètres : `rg_road_grid` = (`RubberGrid.x`, `RubberGrid.y`, `RubberGrid.z`, `RoadLength`) ; `rg_road_grid_b` = (`RubberGrid.w`, `WaterGrid.x`, `WaterGrid.y`, `WaterGrid.z`) ; `rg_road_water_look` = (`WaterGrid.w`, `WaterLook.y`, `WaterLook.x`, `WaterLook.z`) ; `rg_road_flags` = `Flags`. `kind` = 0 partout (la superposition ne distingue pas les vibreurs). Coordonnées `so` = (`BaseStation + TexCoord0.x`, `TexCoord0.y`).

Le fichier se lit par le même mécanisme que `RgCloud.ush` et `RgHeatHaze.ush` (plan 46, `build_materials.py`) : corps de fonction recopié dans un nœud Custom, ou inclusion `/Project/RgRoad.ush` si elle a été confirmée.

### Composition exacte en trois décalques

Une chaîne `x1 = lerp(x0, c1, a1)`, `x2 = lerp(x1, c2, a2)`, … sur une base inconnue `x0` vaut `x0·(1 − O) + C`, avec `O = 1 − Π(1 − ai)` et `C = Σ ci·ai·Π_{j>i}(1 − aj)`. Le décalque écrit la valeur `C / O` avec l'opacité `O` (`O` < 1e-4 → opacité 0).

Termes calculés comme dans Godot : `base_color`, `base_alpha`, `base_roughness` (gomme, `road_rubber_apply`) ; `w = 1 − exp(−h / H0)`, `standing = smoothstep(0,0005 ; 0,0015 ; h)`, `water_alpha = lerp(0,35·w ; 0,72 ; standing)` (eau, `road_water_apply`). Sans gomme, `base_alpha` = 0 ; sans eau, `w` = `standing` = `water_alpha` = 0.

| Décalque | Opacité | Valeur |
|---|---|---|
| `M_RgRoadColor` (couleur de base seule) | `Oc = 1 − (1 − base_alpha)(1 − water_alpha)` | `(base_color·base_alpha·(1 − water_alpha) + (0,012 ; 0,016 ; 0,02)·water_alpha) / Oc` |
| `M_RgRoadSurface` (rugosité, spéculaire) | `Os = 1 − (1 − base_alpha)(1 − w)(1 − standing)` | rugosité `(base_roughness·base_alpha·(1 − w)(1 − standing) + 0,05·w·(1 − standing) + 0,02·standing) / Os` ; spéculaire `0,5 + 0,15·standing / Os` (base supposée 0,5) |
| `M_RgRoadNormal` (normale seule, espace monde) | `On` (contrat-pluie.md) | `normalize(N_sommet + G / On)` |

Seules les broches de leur groupe sont reliées : un décalque DBuffer n'écrit que les attributs reliés. Avant le prompt 07, `M_RgRoadNormal` a une opacité de 0.

## Cas numériques (test `RacingGame.Road.Composite`, fonctions pures `RacingRoad::ComposeColor/ComposeSurface` en C++ miroir de la formule)

- `base_alpha` = 0,5, `base_color` = 0,05, `water_alpha` = 0 → `Oc` = 0,5, valeur 0,05.
- `base_alpha` = 0, `water_alpha` = 0,72 → `Oc` = 0,72, valeur (0,012 ; 0,016 ; 0,02).
- `base_alpha` = 0,5, `base_roughness` = 0,62, `w` = 1, `standing` = 1 → `Os` = 1, rugosité 0,02, spéculaire 0,65.
- `base_alpha` = 0, `w` = 0,5, `standing` = 0 → `Os` = 0,5, rugosité 0,05, spéculaire 0,5.
- Contrôle de la composition : base 0,7, `base_alpha` 0,3, `base_roughness` 0,62, `w` 0,4, `standing` 0,2 → chaîne directe `lerp(lerp(lerp(0,7 ; 0,62 ; 0,3) ; 0,05 ; 0,4) ; 0,02 ; 0,2)` = `0,7·(1 − Os) + Os·valeur` à 1e-5 près.
