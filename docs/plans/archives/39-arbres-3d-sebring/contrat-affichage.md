# Contrat — affichage Godot de la végétation

Lu par les prompts 06, 07 et 08. Le prompt 08 ne change que les valeurs de la table.

## `src/RacingGame.Client/Track/VegetationField.cs`

- `public static VegetationField? TryAttach(Node3D visual, string packageDirectory)`, appelé dans `StageCatalog.LoadVisual` (`src/RacingGame.Client/Track/StageCatalog.cs` l.~28-33) après `StageMaterials.Apply`. Sans `vegetation.json` : `null` et aucun effet.
- Masquage :
  - pour chaque `MeshInstance3D` du visuel dont **toutes** les surfaces utilisent un matériau listé dans `replacesMaterials` : `Visible = false` ;
  - si seule une partie de ses surfaces l'utilise : nouvel `ArrayMesh` sans ces surfaces ;
  - journal `VEGETATION masque <noeud> surfaces=<n>`.
- Modèles : `ResourceLoader.Load<PackedScene>($"{library}/{id}/{id}_v{n}.glb")`, puis lecture des maillages `LOD0..2` et des `extras` (`heightM`, `crownRadiusM`, `impostorSizeM`).
- Échelle par arbre : `s = clamp(min(heightM_arbre / heightM_modèle, rMaxM / crownRadiusM), 0,5, 1,5)`. Transformation : `Basis(Y, yaw) · s`, posée au pied.
- Nœud enfant du visuel, `VegetationField : Node3D`. Il porte une `MultiMeshInstance3D` par (essence, variante, niveau) avec `LOD0`, `LOD1`, `LOD2` et `IMP` : au plus 5 × 3 × 4 = 60 nœuds.
- `MultiMesh` : `TransformFormat = Transform3D`, `UseCustomData = true` (x = fondu), `InstanceCount` = nombre d'arbres de la variante, `VisibleInstanceCount` réécrit à chaque mise à jour.
- Ces nœuds sont exclus du calque des rétroviseurs, comme `GrassBlades`.

## Choix du niveau (CPU)

- Mise à jour à 10 Hz, ou dès que la caméra a bougé de plus de 4 m. Distance horizontale caméra → pied, en m.
- Niveau voulu : le premier `i` tel que `d < D[i] · (1 + h)`, avec `h = +0,05` si `i` est le niveau courant et 0 sinon (hystérésis). Au-delà de `D[IMP]` : arbre caché.
- Changement de niveau : l'arbre figure 0,3 s dans les deux tampons, avec un fondu croissant dans le nouveau niveau et décroissant dans l'ancien. Le tramage est complémentaire (seuil Bayer et `1 − seuil`) pour éviter tout trou.
- Aucune allocation par mise à jour : tableaux préalloués, réécrits par `MultiMesh.Buffer` (`float[]`, 12 + 4 floats par instance).

## Shaders

- `Vegetation.gdshader`, surfaces `Leaves`/`Moss` :
  - `cull_disabled`, albédo × `COLOR.rgb` ;
  - alpha haché si `RenderFeature.AlphaHash`, sinon seuil 0,5 ;
  - revers : `if (!FRONT_FACING) NORMAL = -NORMAL;`, à vérifier en capture : le revers ne doit pas être plus sombre ;
  - vent et `BACKLIGHT` repris de `Foliage.gdshader` (plan 37, prompt 19) si `RenderFeature.FoliageWind`. Ancrage `a = clamp(VERTEX.y / heightM, 0, 1)²` en repère modèle, `heightM` passé en uniforme par essence ;
  - fondu tramé par `INSTANCE_CUSTOM.x`.
- `Bark` : même shader en mode opaque (albédo `bark.png`, normale `bark_n.png`, × `COLOR.rgb`, fondu tramé).
- Imposteurs : [contrat-imposteurs.md](contrat-imposteurs.md).

## Table (ajoutée à `RenderQualitySettings`, accesseur `VegetationLodDistances` → `float[4]`, plus `VegetationShadowLod`)

| Réglage | Bas | Moyen | Haut | Ultra |
|---|---|---|---|---|
| `D[LOD0]` (m) | 0 | 25 | 40 | 60 |
| `D[LOD1]` (m) | 60 | 90 | 110 | 160 |
| `D[LOD2]` (m) | 150 | 200 | 250 | 350 |
| `D[IMP]` (m) | 800 | 1200 | 1500 | 2500 |
| Ombres jusqu'au niveau | LOD1 | LOD2 | LOD2 | LOD2 |

## Contrôles

- `tools/verify_vegetation.gd`, lancé par `tools/verify.ps1` (`New-GodotJob 'vegetation' 'verify_vegetation.gd' @('--vegetation')`, à côté de `stage-materials-test` l.~341) :
  - charge Sebring et attend 3 images ;
  - affiche `VEGETATION arbres=<n> lod0=<a> lod1=<b> lod2=<c> imp=<d> caches=<e>` ;
  - échoue si `arbres` diffère du nombre dans `vegetation.json`, si une surface de `replacesMaterials` reste visible, ou si une couronne (rayon `crownRadiusM · s`) coupe le couloir de l'axe (`d < H`).
- Vues de capture ajoutées à `tools/capture_track_views.json` pour Sebring par le prompt 01 : `arbres` (vue pilote à l'abscisse où le plus d'arbres sont à 15-60 m de l'axe) et `arbres-loin` (même endroit, `lookAhead` 400, hauteur 3 m).
