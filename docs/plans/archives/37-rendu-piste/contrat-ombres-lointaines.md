# Contrat — ombres lointaines par champ de hauteur

Lu par les prompts 20 et 21. Le GLB est lu, jamais modifié. Repère moteur Godot (Y haut), mètres.

## Fichier `stages/<id>/far_height.bin` (prompt 20)

En-tête little-endian de 32 octets, puis les hauteurs :

| Octets | Type | Champ |
|---|---|---|
| 0-3 | ASCII | `RGFH` |
| 4-7 | int32 | version = 1 |
| 8-11, 12-15 | int32 | largeur W (X), hauteur H (Z) |
| 16-19, 20-23 | float32 | `originX`, `originZ` : coin des cellules (0, 0) |
| 24-27 | float32 | `cell` (m) |
| 28-31 | float32 | `baseY` |

- Données : W × H valeurs half-float (format `Image.Format.Rh`), ligne par ligne selon Z puis X. Valeur = hauteur max − `baseY`. Cellule vide = −30 000 ; un shader teste `h < −1000`.
- `baseY` = minimum des hauteurs non vides.
- Emprise : AABB des sommets retenus, plus 50 m de marge. `cell = max(1, max(étendue X, étendue Z) / 4096)`.
- Versionnement : même règle que `rubber.bin` du même dossier (versionné pour Imola, sinon synchronisé comme lui).

## Cuisson (prompt 20)

- `Track/FarHeightBaker.cs` : rastérisation CPU des triangles, vus du dessus, sur la scène de jeu chargée (positions monde = `GlobalTransform` × sommets de `Mesh.SurfaceGetArrays`). Godot est lancé **avec affichage**, car le serveur factice du mode headless ne garde pas les tableaux de maillage.
- Pour chaque triangle : boîte englobante en cellules, test barycentrique au centre de la cellule, `h = max(h, y interpolé)`. Un triangle plus petit qu'une cellule écrit ses trois sommets.
- Instances exclues :
  - `CastShadow == Off` ;
  - pas de bit 1 dans `Layers` (voitures, brins d'herbe) ;
  - matériau en `Transparency == Alpha` (mélange ; scissor et haché sont gardés) ;
  - AABB monde plus haute que 150 m, ou plus large que 2 500 m sur X ou Z (dômes de ciel, décors de fond).
- Journal : `FARHEIGHT <id> W=<w> H=<h> cell=<c> triangles=<n> exclues=<k> duree=<s>`.
- Contrôle visuel : `artifacts/far-height/<id>.png` (gris, normalisé entre min et max).
- Outils : `tools/bake_far_height.gd` (lancement de la scène comme `tools/capture_track_render.gd`, option `--bake-far-height <id>`) et `tools/bake-far-height.ps1 -Stage <id>`.
- `import-ac-track.ps1` : étape « Hauteurs » après l'import Godot, seulement avec `-ImportGodot`. Sinon, la commande imprime la ligne `bake-far-height.ps1` à lancer.

## Lecture et ombre (prompt 21)

- `Track/FarHeightField.cs` : lit le fichier par `FileAccess` (dossier du package, comme `materials.json`), puis crée `Image.CreateFromData(W, H, false, Rh, données)` → `ImageTexture`. Le RID RD vient de `RenderingServer.TextureGetRdTexture`. Fichier absent : aucun effet.
- Le terme est ajouté **dans `CloudShadowEffect`** (prompt 11), sans nouvel effet. Une seule reconstruction de position, et pas de double assombrissement.
- Pour chaque pixel hors ciel, `P` monde et `d = |P − caméra|` :
  - `D` = `DirectionalShadowMaxDistance` courant ;
  - `w = clamp((d − 0,8·D) / (0,2·D), 0, 1)`, complément du fondu des cascades de Godot (`DirectionalShadowFadeStart` 0,8, à vérifier) ;
  - `L` vers le soleil ; sans effet si `L.y < 0,02` ou `w = 0`.
- Marche : N pas (`RenderQualitySettings.FarShadowSteps` : 24 en Haut, 48 en Ultra) :
  - `t_i = 400 × ((i + 1 + j) / N)²`, avec `j` le bruit de gradient entrelacé, dans [0, 1) ;
  - `Q = P + L·t_i` ;
  - `h` = lecture bilinéaire de la carte en `(Q.xz − origin) / cell` (+ `baseY`) ;
  - `occ = max(occ, smoothstep(0, 2, h − Q.y − (0,5 + 0,02·t_i)))`.
- Combinaison dans `CloudShadowEffect` : `ombre_totale = max(0,65 × ombre_nuage, k × occ × w)`, puis `couleur ×= 1 − ombre_totale × part_soleil`.
- `k` initial 0,9. Réglage une seule fois sur la vue `ligne`, pour que le raccord à `D` ne se voie pas ; valeur notée dans les acquis.
- Budget : le surcoût de `CloudShadowEffect` ne dépasse pas 0,4 ms en Haut, 1080p.

## Réalisé (prompt 21)

- Push constants : 96 octets (6 vec4 : soleil + part de soleil, nuages, k et pas, champ, D et début du fondu, diagnostic) ; `FarHeightField.Current` est chargé par `StageCatalog.LoadVisual` quand `FarShadows` est actif ; `D` et le début du fondu sont lus sur le soleil à chaque image.
- Écart au contrat : le fondu `w` utilise la profondeur de vue (`-view.z`) et non `|P - caméra|`, comme les cascades de Godot (sinon double assombrissement sur les bords de l'image).
- `-Debug lointain` : `occ × w` en gris, ciel noir.
