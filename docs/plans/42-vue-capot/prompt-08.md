# Prompt 08 — Insectes et gomme sur l'avant

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-salissures-avant.md](contrat-salissures-avant.md).

- Objectif : des insectes et des points de gomme s'accumulent au fil des kilomètres sur les surfaces tournées vers l'avant, visibles en vue capot.
- Fichiers de départ :
  - `src/RacingGame.Client/Vehicle/VehicleSurfaceState.cs` (intégration de la saleté, compteur hors-piste ~l.95) ;
  - `src/RacingGame.Client/Vehicle/VehicleSurfaceMaterials.cs` (~l.263-280) ;
  - shaders `src/RacingGame.Client/Vehicle/CarSurfaceCommon.gdshaderinc` (~l.8-10, ~l.49-98) et `CarSurface.gdshaderinc` (~l.97-103).
- Scénario : chercher `VehicleSurfaceState` dans `src/RacingGame.Physics.Headless`. S'il y est testé, y ajouter le cas de référence du contrat (6 km à 50 m/s). Sinon, vérifier la loi par un test du même calcul extrait dans une méthode statique pure, appelée par l'état.
- Capture : l'état `sale` de `tools/capture-car-render.ps1` / `capture_car_render.gd` règle aussi `bugs = 0,6` et `rubber_specks = 0,4`. Capturer la vue `capot` et la vue `34avant` de la 911 Cup en `propre` et en `sale`, puis regarder les images : les taches doivent rester discrètes, à l'échelle du millimètre, sans motif répété visible.
- Scénarios d'itération : `RG_ONLY=surface|salissure` (ou le fragment des scénarios trouvés).
- Essai en jeu restant : 10 tours de Sebring ; les insectes apparaissent sur le bord avant du capot.
- Critère de sortie : loi vérifiée, captures regardées et chemins donnés dans le compte rendu.
