# Prompt 01 — Contrats, catalogue, nettoyage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-types.md](contrat-types.md), [contrat-catalogue.md](contrat-catalogue.md).

Objectif : poser les contrats et supprimer l'ancienne voie hors piste. La physique reste provisoire (frottement du catalogue via le modèle à brosses existant, sans enfoncement) mais tout compile et toutes les assertions sur l'asphalte passent.

1. Appliquer les énumérations et la correspondance des matériaux des contrats figés (`ITrackQuery.cs`, `FlatBvhTrackQuery.cs`, `ImportedTrack.cs`). `Roughness(...)` lit le catalogue.
2. Créer `Surfaces/OffTrackSurfaceSpec.cs`, `Surfaces/SurfaceCatalog.cs`, `surfaces.json` et son schéma, avec les valeurs initiales.
3. `VehicleSimulator.ConfigureSurfaceProfiles` : les profils hors piste sont construits depuis le catalogue (μ, pics, glisse), plus depuis `vehicle.json`. **Supprimer le repli sur `TireLongitudinalGrip`/`TireLateralGrip`** pour les surfaces hors piste.
4. Nettoyage :
   - `SurfaceType.Mud`, `Snow`, `Ice` et tous leurs usages, y compris les scénarios. L'importeur AC remplace `SNOW`/`ICE` par `DIRT`.
   - `VehicleSpecs` : `GravelProfile`, `DirtProfile`, `MudProfile`, `SnowProfile`, `IceProfile` et leurs cas dans `GetSurfaceProfile` et la validation.
   - `VehicleConfigLoader.SurfaceSetConfiguration` : ne garder que `TarmacDry` et `TarmacWet`. Un manifeste qui contient encore `gravel`, `dirt`, `mud`, `snow` ou `ice` est refusé avec un message qui renvoie vers `surfaces.json`.
   - `vehicle.schema.json` : retirer ces profils.
   - `SurfacePhysicsProfile` : retirer `LongitudinalDiggingStart/Peak`, `LateralPlowDrag`, `SurfaceRoughness` et `RoughnessLoadAmplitude` si plus rien ne les lit après le branchement du prompt 02. Sinon, laisser un `// TODO prompt 02` et les retirer dans prompt 02.
   - Scénarios : `DynamicsScenarios.cs` (l. 150 à 152), `FfbPhysicsScenarios.cs` (l. 281), `SyntheticStage.cs` et les scénarios `Stage*` qui utilisent `Gravel`/`Mud` : les adapter au catalogue (`SurfaceType.Grass` remplace `Mud`).
5. Télémétrie et consommateurs (`PhysicsTelemetry.cs`, `VehicleSimulator.Contract.cs`, `AudioContracts.cs`, `AudioRuntime.cs`, `DriverObservation.cs`, `VehicleView.cs`) : adapter au nouvel ordre des poids par surface sans changer de comportement audio ou visuel (correspondance provisoire : herbe → ancien `Mud`, sable → ancien `Gravel`, vibreur → ancien sec).
6. `Curb` : dans ce prompt, le profil d'un vibreur est provisoirement identique à `TarmacDry` (ou `TarmacWet` s'il est mouillé). Les assertions de `KerbScenarios` restent vertes. `VehicleSimulator.Chassis.cs` (l. 182) continue de tester `MaterialId == Curb`. Vérifier que l'appel `GripFactor` de gomme-piste reçoit le bon `wetness` sur un vibreur.
7. Scénario `SurfaceCatalogScenarios.cs` : le catalogue se charge, rejette une valeur hors bornes, la correspondance des matériaux est correcte (y compris `Curb → Curb` et `Snow → Dirt`), et un véhicule qui contient encore un profil `gravel` est refusé.
8. Plan 13 (`fumee-pneus`) : si `TireEmissionModel` existe, adapter sa table de surfaces à la nouvelle énumération (lignes « plan 03 » de `docs/plans/13-fumee-pneus/contrat-modele.md`, Mud → Grass, Snow et Ice retirés) ; ses scénarios « émissions : » restent verts.
9. Doc : `src/RacingGame.Client/vehicles/README.md` (ligne `surfaces`), `src/RacingGame.Physics/README.md`, `docs/PHYSICS.md` (nouvelle section « Surfaces hors piste »), `docs/tire-model.md` et le README de `tools/assetto_corsa/` (remplacement de `SNOW`/`ICE`).
