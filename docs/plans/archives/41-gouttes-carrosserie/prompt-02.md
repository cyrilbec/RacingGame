# Prompt 02 — Injection : accélération dérivée et uniforms du joueur

Modèle : Haiku, thinking medium (plomberie guidée par le contrat : calcul lissé et envoi d'uniforms).

Contrats à lire : [contrat-film.md](contrat-film.md).

- Objectif et périmètre : brancher `WaterFilm` sur la voiture du joueur. Calculer l'accélération lissée dans `VehicleSurfaceState`, appeler `WaterFilm.Step` chaque image, et envoyer `water_film` et `water_film_active = true` à la carrosserie du joueur. Les adversaires gardent `water_film_active = false`.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleSurfaceState.cs` (ligne ~51, `view.Dynamics.SpeedMps`) ; `src/RacingGame.Client/Vehicle/VehicleSurfaceMaterials.cs` (méthode `ApplySurfaceState`, l.~267-276, dictionnaire des uniforms `UniformSpeed`, `UniformWet`). Ajouter les uniforms `water_film` et `water_film_active` à `src/RacingGame.Client/Vehicle/CarSurfaceCommon.gdshaderinc` (l.11-12, à côté de `speed_mps`), sans toucher à la logique des gouttes.
- Scénarios d'itération : aucun `RG_ONLY`. Contrôle : `dotnet build src/RacingGame.Client -c Debug` sans erreur.
- Critère de sortie : `AccelFromSpeed` existe avec la signature du contrat ; la vitesse précédente est gardée par voiture ; `WaterFilm` est créé pour le joueur seulement ; build vert. Ne pas lire `Physics`, `Session`, `Frontend` ni `Controls`.
