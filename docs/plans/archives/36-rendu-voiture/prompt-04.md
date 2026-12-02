# Prompt 04 — AO volumique cuite et ombre de contact

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ao.md](contrat-ao.md), [contrat-carsurface.md](contrat-carsurface.md).

- Objectif : passages de roue, bas de caisse, dessous et habitacle occultés ; voiture ancrée au sol par une ombre douce. Joueur et adversaires.
- Fichiers à créer :
  - `src/RacingGame.Client/Vehicle/VehicleAoBake.cs` et `VehicleAoBaker.cs` ;
  - `tools/bake_vehicle_ao.gd`.
- Fichiers à modifier :
  - `VehicleSurfaceMaterials.cs` : chargement de `ao.res`, paramètres `ao_*` et `Decal` ;
  - `CarSurface.gdshaderinc` : `v_ao` et `AO`, déjà déclarés.
- Repères :
  - chargement du paquet : `VehiclePackageLoader.cs` ligne 8 (`LoadScene`) ;
  - roues : `VehicleView.cs` ligne ~87 (`SetModel`, `WheelNames`) ;
  - rayon : manifeste `visual.importedWheelRadiusMeters`.
- Cuire les 3 voitures, puis commiter `vehicles/<id>/ao.res` (environ 0,3 Mo chacun).
  - Si un `ao.res` dépasse 2 Mo : le compresser (`VRAM_COMPRESS` interdit ; garder R8, réduire la grille à 48 × 24 × 96) et le noter.
  - Durée de cuisson par voiture : dans le compte rendu.
- `ao_strength` : partir de 0,85, puis ajuster sur la planche pour que la carrosserie ne s'assombrisse pas au soleil : seuls les creux foncent.
- Fin : `./tools/capture-car-render.ps1 -Tag 04-ao -Compare 03-reflets`. Lire la planche (Read, une fois) ; vérifier que l'ombre de contact est visible en `34avant` et `profil`, que les passages de roue sont sombres et que les flancs n'ont ni taches ni escaliers de voxels.
- Validation : exception du plan (index).
- Critère de sortie : 3 fichiers `ao.res` présents ; capture sans erreur.
- Acquis à proposer :
  - `ao_strength` retenu ;
  - la grille finale ;
  - la durée de cuisson ;
  - la commande de cuisson.
