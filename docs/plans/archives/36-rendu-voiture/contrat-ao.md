# Contrat — AO volumique et ombre de contact (prompt 04)

## Ressource `Vehicle/VehicleAoBake.cs`

`[GlobalClass] partial class VehicleAoBake : Resource`, avec les exports suivants :
- `ImageTexture3D Volume` (format R8) ;
- `Vector3 BoundsMin`, `Vector3 BoundsSize` ;
- `ImageTexture Ground` (format R8) ;
- `Vector2 GroundSize` (m, X × Z) ;
- `Vector3 GroundCenter` (repère modèle, y = sol).

Elle est enregistrée dans `vehicles/<id>/ao.res` (`ResourceSaver`) et chargée par `ResourceLoader` si le fichier existe. En son absence, l'AO est neutre.

## Outil `tools/bake_vehicle_ao.gd` + `Vehicle/VehicleAoBaker.cs`

- Lancé avec affichage : `--path src/RacingGame.Client --script <racine>/tools/bake_vehicle_ao.gd -- --vehicle <id>`, à exécuter pour les 3 véhicules.
- Le modèle est instancié seul (scène vide) via `VehiclePackageLoader.LoadScene`, roues à leur place d'origine.
- **Bornes** : AABB de tous les `MeshInstance3D`, agrandie de 0,10 m.
- **Grille** : 64 (X) × 32 (Y) × 128 (Z) voxels.
- **Sol** : un plan de 20 × 20 m à `y = min(centre des roues.y - rayon de roue)` (`importedWheelRadiusMeters`), présent seulement pendant la cuisson du volume.
- **Directions** : 128, réparties en spirale de Fibonacci sur la sphère : `y_k = 1 - 2(k+0.5)/128`, angle `k * 2,39996`.
- **Rendu d'une direction `d`** :
  - `SubViewport` 512 × 512 (`use_hdr_2d = true`) ;
  - `Camera3D` orthographique placée en `centre + d * 15`, regard `-d`, taille = diagonale des bornes ;
  - `material_override` non éclairé sur toutes les géométries, qui écrit la distance à la caméra (m) dans `ALBEDO.r` ;
  - `get_image()` après `RenderingServer.frame_post_draw` ;
  - format `RGBAH` (ou `RGBAF`) : vérifier la précision sur le premier rendu.
- **Accumulation** (C#, `VehicleAoBaker`) : pour chaque voxel, `p` = son centre. On projette `p` dans la carte de `d` et on lit la distance `s` au texel. Le voxel est visible dans la direction `d` si `distance(p) < s + 0.02`. Visibilité `V = (nombre de visibles) / 128`. Les voxels intérieurs à la géométrie (`V < 0.02`) prennent la moyenne de leurs 6 voisins non nuls (une passe), pour éviter les fuites noires à la surface.
- **Ombre de contact** :
  - une vue de dessus (`d = (0,1,0)`), sans le sol, en 256 × 512 sur l'emprise des bornes + 0,4 m ;
  - masque = 1 là où une géométrie se trouve à moins de 0,6 m au-dessus du sol, pondéré par `1 - hauteur/0.6` ;
  - flou gaussien de rayon 0,25 m, puis texture R8.

## Application (dans `VehicleSurfaceMaterials`)

- Paramètres de shader : `ao_volume`, `ao_min`, `ao_size`, `ao_strength = 0.85` (à ajuster sur capture, valeur retenue dans « Acquis »).
- **Ombre de contact** : un nœud `Decal` enfant du modèle, au `GroundCenter`.
  - `Size = (GroundSize.x, 0.8, GroundSize.y)`, centré 0,1 m au-dessus du sol ;
  - `TextureAlbedo` : image RGBA noire, alpha = masque × 0,75 ;
  - `UpperFade = 0.3`, `LowerFade = 0.3` ;
  - `CullMask` sans les calques des voitures (prompt 03).
- Le joueur comme les adversaires en reçoivent un.
