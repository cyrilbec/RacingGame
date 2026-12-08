# Contrat — tables d'étalonnage (LUT) communes

Lu par le prompt 04.

## Définition : `content/look/grading.json`

`{ "version": 1, "luts": { "diffusion": {…}, "film": {…} } }`, chaque entrée avec les paramètres ci-dessous (valeurs initiales) :

| Paramètre | diffusion | film | Sens |
|---|---|---|---|
| `contrast` | 1.08 | 1.12 | autour du pivot 0.435 (gris moyen après tonemap) |
| `saturation` | 1.10 | 0.92 | mélange avec la luminance Rec.709 |
| `lift` (r, g, b) | (0, 0.005, 0.015) | (0.01, 0.005, 0) | ajouté, pondéré par (1 − x) |
| `gain` (r, g, b) | (1.0, 1.0, 0.98) | (1.03, 1.0, 0.95) | multiplié |
| `green_boost` | 0.06 | 0.0 | +saturation des teintes 70°-170° (herbe), fenêtre lisse |

## Calcul (par entrée `c` = (r, g, b) ∈ [0,1], dans l'ordre)

1. `c = c * gain + lift * (1 - c)`
2. `c = pivot + (c - pivot) * contrast`, pivot 0.435
3. `l = dot(c, (0.2126, 0.7152, 0.0722))` ; `h` = teinte HSV de `c` en degrés (0 si max = min) ; `w(h) = 0.5 * (1 + cos(π (h − 120) / 50))` si 70 ≤ h ≤ 170, sinon 0 ; `s = saturation + green_boost * w(h)` ; `c = l + (c - l) * s`
4. bornage [0, 1].

Cas de référence (« diffusion », à 1e-3 près, tests du générateur) : (0.5, 0.5, 0.5) → (0.505, 0.508, 0.502) ; (0, 0, 0) → (0, 0, 0) ; (1, 1, 1) → (1, 1, 1).

## Sortie

- `tools/look/build_luts.py` (Python 3 standard + `zlib`/`struct`, sans dépendance) : écrit `content/look/luts/<nom>.png`, bande 256×16, RGB 8 bits, sRGB : tranche `b` (0-15) en colonnes `16b`…`16b+15`, `r` en x dans la tranche, `g` en y (convention LUT d'Unreal, la même lue par Godot en `Texture3D` 16 tranches horizontales). Une entrée identité (`--identity`) sert au test : sa sortie relue doit être l'identité à 1/255 près.
- Les PNG sont versionnés (petits) ; vérifier que `.gitignore` ne les exclut pas (`/content/stages/*` seulement aujourd'hui).
- Unreal : import par `tools/unreal/rg_lut_import.py` (appelé par `build-materials.ps1`) vers `/Game/Generated/Look/T_RgLut_<Nom>` : groupe `TEXTUREGROUP_ColorLookupTable`, sans mips, sans compression (`TC_VectorDisplacementmap` ou `TC_HDR` selon la 5.8), sRGB vrai.
