# Prompt 04 — Repères de route exportés et projection Python

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-uv-route.md](contrat-uv-route.md) (sections 1 et 2).

- Objectif :
  - `--road-frames` dans `RacingGame.Physics.Headless` ;
  - `tools/road_uv/road_projection.py` et son test ;
  - accord à 1 mm près avec `RoadAlignment.Project`.
  - Aucun changement de rendu.
- Fichiers de départ :
  - `src/RacingGame.Physics.Headless/HeadlessOptions.cs` (~12, `--build-rubber-map`) et `RubberBaselineTool.cs` (chargement d'un circuit) ;
  - `src/RacingGame.Physics/Track/RoadAlignment.cs` (`Frames`, `RoadFrame`, `Project` ~62-107) ;
  - `src/RacingGame.Host/SessionInfoBuilder.cs` (~37-49, conversion vers le repère moteur) ;
  - `src/RacingGame.Client/Track/StageCatalog.cs` (`LoadVisual` ~17) et `src/RacingGame.Client/CoordinateConverter.cs`.
- `glbToIso` : vérifier par lecture du code si `LoadVisual` pose une transformation (position, rotation, échelle, ou paramètre de `stage.json`). L'écrire dans le compte rendu.
- Python : `numpy` seulement, lancé par `python -I`. Fixture : `tools/road_uv/fixtures/imola_road_frames.json`, produite par la commande. Si elle dépasse 2 Mio, signaler la taille et la garder quand même.
- Tests : `python -I -m unittest discover -s tools/road_uv` doit passer (200 points à 1 mm près). Ajouter aussi un cas synthétique écrit à la main : route droite de 100 m le long de X ISO ; le point (50, 2) donne la station 50 et le décalage +2 (gauche), le point (50, −3) donne −3.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie :
  - tests verts ;
  - commande C# documentée dans `tools/road_uv/README.md` (10 lignes au plus) ;
  - Sebring : si le circuit est présent, lancer aussi la commande et la projection des `checks`, et donner l'écart maximal.
- Acquis à proposer : nombre de repères Imola ; `glbToIso` (identité ou non) ; durée de projection sur les `checks`.
