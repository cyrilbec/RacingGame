# Contrat — familles de matériaux hors route

Lu par le prompt 18. Le GLB n'est jamais modifié : tout passe par des matériaux de remplacement au chargement.

## Fichier `stages/<id>/materials_look.json` (écrit à la main, versionné)

```json
{ "version": 1, "families": [ { "family": "beton", "match": "(?i)concrete|beton|wall|barrier|kerbstone" } ] }
```

- Ordre significatif : la première famille dont `match` (regex .NET) trouve le nom du matériau l'emporte.
- Jamais écrit ni écrasé par `import-ac-track.ps1` ; absent = aucune famille, comportement actuel.
- Noms des matériaux : lus dans le chunk JSON du GLB (`materials[].name`), en lecture seule, par un script jetable du prompt (non versionné).

## Familles (définies dans le code, `Track/SurfaceFamilies.cs`)

| Famille | Textures CC0 (`assets/textures/<famille>/`) | Échelle (m par tuile) | Force du détail | Rugosité de base | Porosité |
|---|---|---|---|---|---|
| `beton` | Poly Haven, premier `concrete_wall*`, sinon `concrete*` | 2,0 | 0,7 | `clamp(0,95 − 0,35·lum, 0,55, 0,95)` | 1,0 |
| `metal` | Poly Haven, premier `painted_metal*`, sinon `metal_plate*` | 1,5 | 0,5 | `clamp(0,75 − 0,3·lum, 0,35, 0,75)` | 0,2 |
| `pneus` | aucune (bruit procédural) | 0,6 | 0,4 | 0,85 | 0,4 |

- Téléchargement : comme `contrat-asphalte.md` (API, 2k, `Diffuse`, `nor_gl`, `Rough`, `ATTRIBUTION.md`). Échec = `Bloqué (textures : déposer <id> 2k dans assets/textures/<famille>/)`.
- `lum` = luminance Rec. 709 de l'albedo de base (texture × couleur).

## Remplacement (`StageMaterials.ApplyFamilies(Node3D visual, string packageDirectory)`)

- Appelé dans `StageCatalog.LoadVisual` après `ApplyRoad` (prompt 06), seulement si `RenderQualitySettings.Has(RenderFeature.SurfaceFamilies)`.
- Surfaces visées : `GetSurfaceOverrideMaterial(s) ?? SurfaceGetMaterial(s)` est un `BaseMaterial3D` **opaque** (`Transparency == Disabled`), non remplacé par une étape antérieure.
- Remplacé par `Track/TrackSurface.gdshader`, avec les uniformes repris du `StandardMaterial3D`, comme `RoadSurface` (`contrat-etat-route.md`) : `albedo_tex`, `albedo_color`, `uv1_scale`, `uv1_offset`, `normal_tex`, `normal_scale`, `use_normal`, `roughness_tex`, `roughness_value`, `metallic_value`. S'y ajoutent `family` (0 béton, 1 métal, 2 pneus) et les trois textures de la famille.
- Un `ShaderMaterial` par couple (matériau source, famille), mis en cache.

## Shader (`Track/SurfaceDetail.gdshaderinc`)

- **Projection biplanaire** (Quilez, 2020) sur la position et la normale monde : les deux axes dominants de `abs(n)`, mélange `w = pow(abs(n), 8)` normalisé. Pas de pavage hexagonal (trop coûteux ×2).
- Albedo : `base × clamp((detail / moyenne(detail)) ^ 0,6, 0,7, 1,4)`, mélangé selon la force. Les zones claires de la base (lum > 0,7 : marquages, publicités) gardent la base à 80 %.
- Normale : normale de détail en « whiteout », × force.
- Rugosité : formule du tableau, × (rugosité de la texture de détail / 0,5), limitée à [0,05 ; 1].
- Anti-crénelage spéculaire et fondu au loin : mêmes formules que `contrat-asphalte.md` (fonctions déplacées dans cette inclusion, `AsphaltDetail.gdshaderinc` les inclut).
- Variations larges : bruit de valeur de période 23 m, luminosité ±5 %.
- Mouillé (`rg_offroad_wetness` = `w`, `up = clamp(n.y, 0, 1)`) :
  - `albedo ×= mix(1, 0,6, w × porosité)` ;
  - `roughness = mix(roughness, 0,12, w × (0,5 + 0,5·up) × 0,85)`.
- `pneus` : bruit procédural de valeur, période 0,08 m, sur la normale (force 0,4), albedo inchangé.
