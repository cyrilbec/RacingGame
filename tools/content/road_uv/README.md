# road_uv : repères de route et projection

Cuit les coordonnées de route (`TEXCOORD_1` : station, décalage) dans le GLB d'un circuit et classe ses matériaux de route et de vibreur. Les shaders de route lisent ces coordonnées ([Track/README.md](../../../src/clients/RacingGame.Client.Godot/Track/README.md#état-de-route-dans-les-matériaux)).

- Commande unique : `./tools/content/bake-road-uv.ps1 -Stage <id> [-SkipGodot] [-Store]`. Elle compile le banc headless, exporte les repères dans `artifacts/road-uv/<id>/road_frames.json`, lance `bake_road_uv.py`, puis réimporte les ressources dans Godot (`-SkipGodot` saute cette étape). Avec `-Store`, le GLB cuit est aussi rangé dans le magasin de ressources, sans quoi `tools/content/sync-assets.ps1` le signale `DIFFERE`. `import-ac-track.ps1` l'appelle avant son rangement.
- Export des repères (JSON : repères, `glbToIso`, 200 contrôles, graine 37) :
  `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --road-frames <id circuit> <sortie.json>`
- `bake_road_uv.py` : `python -I tools/content/road_uv/bake_road_uv.py --glb <glb> --frames <road_frames.json> --materials <road_materials.json>`. Il ajoute `TEXCOORD_1` au GLB et écrit `road_materials.json` (matériaux `road` ou `kerb`, avec part sur la route et part de faces tournées vers le haut). Code de retour 0 en cas de réussite, 2 si un matériau utilise déjà `TEXCOORD_1`.
- `road_projection.py` : `project(points_iso, frames)` (station, décalage, distance ; numpy, float32 comme `RoadAlignment.Project`) et `road_height`.
- Fixture Sebring : `fixtures/sebring_road_frames.json` (~120 Ko), à régénérer par la commande d'export ci-dessus si la route change.
- Tests : `python -I -m unittest discover -s tools/content/road_uv` (200 points à 1 mm près, cas synthétique droit, cuisson identique à la seconde passe, refus d'un `TEXCOORD_1` existant).
- Détails de bord de piste (plan 58) : `./tools/content/build-trackside.ps1 -Stage <id> [-Restore] [-SkipGodot]` ramène le GLB à son état d'origine (roadUvBake et trackside annulés), applique le lot `tools/content/trackside/lots/<id>.json` (vibreurs à dents), puis appelle ce script pour recuire TEXCOORD_1. Les primitives ajoutées portent `extras.trackside` et sont exclues du classement de `road_materials.json`. Tests : `python -I tools/content/trackside/test_glb_edit.py`.
