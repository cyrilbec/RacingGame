# Prompt 04 — Publication du vent et tenue de l'IA

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vent.md](contrat-vent.md), [contrat-publication.md](contrat-publication.md).

- Objectif : publier le vent dans `WeatherView` (les nuages des clients viennent plus tard).
- Fichiers de départ : `Host/FrameView.Camera.cs` (`WeatherView` ~l.57), `Host/FrameView.cs` (`CurrentVersion` ~l.169), `Host/WeatherPublisher.cs` (`Fill`), `Host/GameHost.Tick.cs` (~l.137), `RacingGame.Host.Native/include/rg_frame_view.h` (généré).
- Scénarios : `vent : publié` (axes Godot et Unreal pour azimut 45°, Calm et sans `Wind` nuls, publié avec `ActsOnCar` faux, `WindScrollMeters` figé en pause, 0 allocation) ; `vent : IA par orage` (tour complet d'un adversaire sur Sebring en Storm travers, sans sortie ni abandon ; réutiliser les scénarios IA existants). Si l'IA échoue : `Bloqué (échec : …)` avec les chiffres, sans toucher à ses réglages.
- Scénarios d'itération : `RG_ONLY=vent :|frontière|host :|natif :|architecture`.
- Critère de sortie : verts, en-tête natif à jour. — essai en jeu : la voiture est poussée en Orage.
