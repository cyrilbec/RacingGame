# Prompt 01 — Outil de capture, inventaire et rôles des matériaux

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-capture.md](contrat-capture.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif :
  1. créer l'outil de capture du contrat (`tools/capture_car_render.gd`, `tools/capture-car-render.ps1`, `captures/` dans `.gitignore`) ;
  2. inventorier les matériaux des 3 voitures ;
  3. déclarer leurs rôles dans le manifeste (`visual.materials`). Ce bloc n'est encore lu par aucun rendu.
- Fichiers de départ :
  - capture : `tools/verify_rain_render.gd` (démarrage, `capture`, `gpu_ms`), `tools/verify_vehicle.gd` (`parse`, `REFERENCE`), `tools/verify.ps1` lignes 1-70, `src/RacingGame.Client/Gameplay/ChaseCamera.cs` (`ViewIndex`, `ToggleView`) et `ChaseCamera.Free.cs` (`Debug*`) ;
  - rôles : `src/RacingGame.Client/vehicles/vehicle.schema.json` (bloc `visual`), chaîne de `DamageZoneNames` (grep), `vehicles/<id>/vehicle.json`.
- **Inventaire** : `tools/dump_vehicle_materials.gd` instancie chaque modèle via le `model.tscn` du paquet, avec affichage ou en headless. Il écrit `captures/rendu-voiture/materiaux-<id>.txt` : par nom de matériau, la classe, le nombre de surfaces, les chemins de nœuds (3 au plus), `AlbedoColor`, les textures présentes, `Metallic`, `Roughness`, `Transparency`, `CullMode` et la taille de l'AABB cumulée.
- **Attribution des rôles** : d'après les noms, couleurs, métal et AABB (carrosserie = grande AABB, couleur de livrée ; jantes près des roues…). Matériau en atlas (carrosserie et autres pièces mêlées) : le classer `paint` et le signaler dans le compte rendu. Valeurs `visual.paint` laissées par défaut.
- **Captures de référence**, état `propre`, pour les 3 voitures :
  - `-Tag 00-reference` pour la Porsche par défaut ;
  - `-Tag 00-reference-<id>` pour les deux autres (`mercedes_amg_gt3`, `porsche_992_gt3_cup`) ;
  - `-Tag 00-reference-pluie -State pluie` pour la Porsche.
  Contrôler une capture en la lisant (Read, une seule image), et vérifier le cadrage des vues.
- Validation : exception du plan (index). `dotnet build` du client sans erreur, et des captures sans erreur.
- Critère de sortie : `captures/rendu-voiture/00-reference/` contient les 6 vues et `gpu.txt`, et les 3 manifestes ont `visual.materials`.
- Acquis à proposer :
  - les noms des matériaux `paint` par voiture et les atlas éventuels ;
  - le temps GPU de référence ;
  - la méthode de caméra libre réellement utilisée.
