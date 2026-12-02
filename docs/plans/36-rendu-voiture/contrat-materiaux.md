# Contrat — rôles des matériaux et conversion

## Manifeste : `visual.materials` (facultatif)

Objet dans `vehicle.json`, rôle → liste de noms exacts de matériaux (`Material.ResourceName`, c'est-à-dire le nom glTF). Il suit la même chaîne que `visual.damageZoneNames` : grep `DamageZoneNames` pour le schéma (`vehicles/vehicle.schema.json`), le chargeur et `_info.Visual`. Le bloc est purement visuel : la physique n'en dépend pas.

| Rôle | Traitement (prompt) |
|---|---|
| `paint` | `CarSurface`, peinture complète (02) |
| `carbon` | `CarSurface`, vernis, sans paillettes (02) |
| `metal` | `CarSurface`, métal brut, ni vernis ni paillettes (02) |
| `rim` | `CarSurface` métal + anisotropie et flou de rotation (06) |
| `brakeDisc` | `CarSurface` + incandescence par roue (05) |
| `glass` | `CarGlass.gdshader` (06), hors nœud `visual.nodes.windshield` |
| `lampLens` | `CarGlass.gdshader`, réglage « lentille » (06) |
| `trim` | `CarSurface` sans vernis (plastiques, intérieur) : AO, salissure |

Bloc facultatif `visual.paint` :

| Clé | Défaut | Sens |
|---|---|---|
| `flakeAmount` | 0,6 | 0 = peinture unie |
| `flipColor` | `[1,1,1]` | couleur à l'angle rasant |
| `flipAmount` | 0 | 0 = sans effet nacré |
| `clearcoat` | 1 | 0 à 1 |

Un matériau non listé reste inchangé. Ne sont jamais convertis :
- un matériau qui n'est pas un `StandardMaterial3D` ;
- un matériau dont `Transparency` n'est pas `Disabled` (sauf rôles `glass` et `lampLens`) ;
- le matériau `BrakeLamps` ;
- les surfaces déjà traitées par `VehicleTireDeformation`, `WindscreenRain`, `VehicleHarness` ou `VehicleWindowNet`.

## Conversion : `Vehicle/VehicleSurfaceMaterials.cs`

- `static VehicleSurfaceMaterials? Create(Node3D model, VehicleMaterialRoles roles, VehiclePaintSettings paint)`. Renvoie null si aucun rôle ne correspond.
- Parcourt les `MeshInstance3D` du modèle, surface par surface (`GetActiveMaterial`), comme `VehicleTireDeformation.cs` lignes ~137-206.
- Crée un `ShaderMaterial` **par voiture**, une fois par matériau source (cache par nom), pose `SetSurfaceOverrideMaterial` et recopie les paramètres source (`contrat-carsurface.md`, « Recopie »).
- Choix du shader : `CullMode == Disabled` → `CarSurfaceDouble.gdshader`, sinon `CarSurface.gdshader`.
- Exposé : `IReadOnlyList<ShaderMaterial> Materials`, `IReadOnlyList<ShaderMaterial> Get(string role)`, `Aabb ModelBounds`.
- Implémente `IVehicleVisualExtension`. `Present` pose chaque image `car_world_to_local` (inverse de `model.GlobalTransform`) sur tous les matériaux, sans allocation.
- Joueur : enregistré dans `VehicleView.cs` près de la ligne ~253 (`Register(...)`).
- Adversaires : `OpponentVehicleView.cs` ligne ~40, après `Instantiate`. Sa mise à jour se fait dans son propre `_Process` ou dans sa méthode de présentation.
