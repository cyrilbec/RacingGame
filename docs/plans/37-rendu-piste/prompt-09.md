# Prompt 09 — Nuages et température de l'air dans FrameView

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-nuages.md](contrat-nuages.md) (section « Frontière »).

- Objectif : publier `CloudCover01` et `AirTemperatureC` dans `FrameView.Weather` (frontière, plan 22) pour le ciel, les ombres de nuages et le mirage. Aucun changement de rendu.
- Fichiers de départ :
  - `src/RacingGame.Host/FrameView.Camera.cs` (`WeatherView` ~58-68) ;
  - `src/RacingGame.Host/WeatherPublisher.cs` (`Fill` ~49-61) ;
  - `src/RacingGame.Physics/Weather/WeatherTimeline.cs` (`WeatherSample` ~4-6) ;
  - modèle de scénario : `src/RacingGame.Physics.Headless/FrontiereMeteoScenarios.cs` (~50, ~104-114) ;
  - `src/RacingGame.Physics.Headless/ProbeClient.cs` (~64, ajouter les deux champs au `Checksum`).
- Tests d'abord : écrire le scénario `meteo publiee` (valeurs du contrat) dans `FrontiereMeteoScenarios.cs`. Il échoue, puis passe une fois les champs ajoutés. Ne pas modifier ses seuils après coup ; un seuil faux donne `Bloqué (échec : …)`.
- Documentation : `docs/ARCHITECTURE.md`, section « Frontière client », une ligne ; la documentation XML de `WeatherView`.
- Scénarios d'itération : `RG_ONLY="meteo publiee|architecture|frontiere"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : scénario vert ; aucune allocation ajoutée dans `Fill` ; scénario « architecture » vert.
- Acquis à proposer : noms exacts des champs et du scénario.
