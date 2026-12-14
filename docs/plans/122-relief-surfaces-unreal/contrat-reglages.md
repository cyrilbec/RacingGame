# Contrat — réglages, jumeaux et rapport d'import

Lu par les prompts 04, 05, 06, 08. Un prompt peut ajouter, pas renommer.

## Réglages (`HostRenderSetting`, `src/RacingGame.Host.Contract/HostRenderData.cs`)

| Rang | Nom | Libellé | Choix | Auto Bas / Moyen / Haut / Ultra |
|---|---|---|---|---|
| 37 | `UnrealSurfaceRelief` | Relief des surfaces | 0 Coupé, 1 Actif | 0 / 0 / 1 / 1 |
| 38 | `UnrealKerbGeometry` | Vibreurs en relief | 0 Coupé, 1 Actif | 0 / 1 / 1 / 1 |

Même groupe que `UnrealScannedSurfaces`. Le commentaire « réservés » de `HostRenderData.cs` disparaît. Valeurs Auto identiques dans `RenderSettingTable.UnrealPreset` et `RacingRenderQuality.cpp` (lignes `Rows`).

## Côté Unreal

- Publication des rangs 37 et 38 dans `URacingHostSubsystem::Apply`.
- Forçage : `-rgrelief=<0|1>` et `-rgkerbs=<0|1>` (lus par `FParse::Value` comme `-rgfg=`) priment sur le réglage.
- Accès : `RacingRender::SurfaceReliefActive()` et `RacingRender::KerbGeometryActive()` (forçage > réglage hors Auto > préréglage).
- Journal : `RG_RENDER_SETTINGS` porte `relief=<0|1> vibreurs=<0|1>`.

## Jumeaux de vibreurs

- Pour un maillage de circuit `<SM>` dont des triangles portent un matériau vibreur (`rg_scene.road_names(scene, ("kerb",))`) : jumeau `<SM>_Kerb` dans le même dossier, mêmes emplacements de matériaux, Nanite.
- Au chargement, si `KerbGeometryActive()` : chaque `UStaticMeshComponent` dont le maillage a un jumeau `_Kerb` le prend (`RacingRender::ApplyKerbGeometry`, `RacingGroundLook.cpp`, à côté de `ChooseGroundMaterial`). Journal `RG_KERBS remplaces=<n>`.

## Rapport d'import (`import-report.json`, bloc `stageRender`)

- `kerbs` : `{ "meshes": n, "triangles": n, "vertices": n, "displaced": n, "maxHeightMeters": x, "aligned01": x }` ; `aligned01` = part des sommets de vibreur à hauteur > 0 (≥ 0,6 attendu sur une spéciale à `kerbs.json`, sinon les maillages ne sont pas sur les bandes). Échec d'import si `maxHeightMeters` > 0,05.
- `displacement` : `{ "<classe>": amplitude en m }` pour gravel, dirt, grass_ground, wall ; échec si une amplitude dépasse sa constante de [contrat-coeur.md](contrat-coeur.md).
