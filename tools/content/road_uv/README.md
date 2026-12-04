# road_uv : repères de route et projection

Contrat : `docs/plans/archives/37-rendu-piste/contrat-uv-route.md`.

- Export des repères (JSON : repères, `glbToIso`, 200 contrôles, graine 37) :
  `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --road-frames <id circuit> <sortie.json>`
- `road_projection.py` : `project(points_iso, frames)` (station, décalage, distance ; numpy, float32 comme `RoadAlignment.Project`) et `road_height`.
- Fixture Imola : `fixtures/imola_road_frames.json` (~100 Ko), à régénérer par la commande ci-dessus si la route change.
- Test : `python -I -m unittest discover -s tools/content/road_uv` (200 points à 1 mm près, cas synthétique droit).
