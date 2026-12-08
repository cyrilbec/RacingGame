# Prompt 10 — Brume, limpidité et air chaud

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-climat.md](contrat-climat.md).

- Objectif : côté hôte seulement (les clients appliquent déjà ces valeurs) : brume matinale dans `WeatherLookModel` (densité × (1 + 9F)), trouble du jour passé à `SkyLightModel`, densité de base du brouillard × √(β/0,08), `heat_haze01` d'après la température et le soleil dans `WeatherFxPublisher.cs` (l.57).
- Fichiers de départ : `src/RacingGame.Frontend/Weather/WeatherLookModel.cs`, `src/RacingGame.Host/WeatherPublisher.cs`, `src/RacingGame.Host/Presentation/WeatherFxPublisher.cs`, `src/RacingGame.Host/SkyPublisher.cs`.
- Température : celle de la chronologie (`WeatherView.AirTemperatureC`, qui porte l'option depuis le prompt 14) ; ne rien lire d'autre.
- Mode 0 (« Actuel ») : valeurs d'aujourd'hui, au bit près (scénarios météo existants inchangés).
- Scénarios à ajouter (`ClimateScenarios.cs`, section neuve) : brume à Sebring le 15 janvier à `hr` avec une graine qui la tire ⇒ densité × 10 ; mode 0 ⇒ inchangé.
- Scénarios d'itération : `RG_ONLY=ciel :|météo`.
- Critère de sortie : contrôles verts.
