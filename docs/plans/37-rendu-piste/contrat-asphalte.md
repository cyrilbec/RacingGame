# Contrat — détail d'asphalte

Lu par les prompts 07 et 08.

## Textures

- Source : Poly Haven, licence CC0. API `https://api.polyhaven.com/files/<id>`, résolution 2k, cartes `Diffuse`, `nor_gl` et `Rough`, en PNG ou JPG.
- Choix : `asphalt_02`, sinon le premier `asphalt_*` disponible. Le nom est noté dans `ATTRIBUTION.md`.
- Dossier `src/RacingGame.Client/assets/textures/asphalt/`, versionné dans git (choix de l'utilisateur), avec `ATTRIBUTION.md` (id, URL, CC0, date).
- Téléchargement impossible : prompt `Bloqué (textures : déposer <id> 2k dans assets/textures/asphalt/)`.

## Fichier d'inclusion `Track/AsphaltDetail.gdshaderinc`

- `void asphalt_detail(vec3 world_pos, vec3 base_albedo, inout vec3 albedo, inout float roughness, inout vec3 normal_ts_out, float kind)` ; `kind` vaut 0 pour une route, 1 pour un vibreur (détail atténué à 30 %).
- Coordonnées : `world_pos.xz × 0,5` (une tuile = 2 m).
- **Pavage hexagonal** : Mikkelsen, « Practical Real-Time Hex-Tiling », JCGT 11(2), 2022.
  - grille triangulaire `TriangleGrid(uv × 2√3)` qui donne trois sommets et les poids `w1`, `w2`, `w3` ;
  - pour chaque sommet, rotation aléatoire (dans [0, 2π)) et décalage aléatoire (hash du sommet), puis lecture avec les dérivées d'origine (`textureGrad`) ;
  - poids accentués par la luminance : `w_i ← w_i^7 × (1 + 0,6·lum_i)`, puis normalisés ;
  - normales tournées avec leur lecture.
- **Mélange avec la base AC** : la base garde les basses fréquences (marquages, raccords, traces), le scan porte le grain :
  - `base_lf = textureLod(base, uv, lod_base + 3)` ;
  - `albedo = base_albedo × (detail / moyenne(detail)) ^ 0,8`, le rapport étant limité à [0,6 ; 1,5] ;
  - les marquages (luminance de la base > 0,55) gardent la base à 80 %.
- **Variations larges** :
  - bruit de valeur sur 2 octaves (périodes 140 m et 37 m) : luminosité ±6 %, rugosité ±0,05 ;
  - réparations : Voronoï de 9 m, 12 % des cellules en surface plus sombre (−10 %) et plus lisse (−0,08), bord adouci de 0,4 m.
- **Anti-crénelage spéculaire** (Kaplanyan et Hoffman, 2016) : `σ² = 2·(|dFdx(n)|² + |dFdy(n)|²)`, `roughness = sqrt(min(roughness² + σ², 1))`, avec `σ²` limité à 0,18.
- **Fondu au loin** : le détail tend vers sa moyenne quand `length(fwidth(uv)) > 0,6` (en lissant de 0,3 à 0,6), pour supprimer le moiré.
- Ordre dans `RoadSurface` et `AcMultilayer` (`road_state`) : base, puis `asphalt_detail`, puis `road_state_apply`. La gomme et l'eau recouvrent donc le grain.
