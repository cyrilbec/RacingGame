# Prompt 15 — Revue du diff physique

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-temperature-physique.md](contrat-temperature-physique.md).

- Objectif : relire `git diff main...HEAD -- src/RacingGame.Physics src/RacingGame.Session src/RacingGame.Host src/RacingGame.Host.Contract src/RacingGame.Frontend/Settings` : unités (°C, mm/h, m), chemin de la température de l'option à `TrackWaterState` sans autre lecteur physique, identité au bit sans `AirTemperatureC`, replays, aucune allocation dans le pas, frontière client respectée.
- Corriger une erreur de signe, d'unité ou de chemin ; signaler le reste dans le compte rendu.
- Ne pas modifier `SeasonTemperatureScenarios.cs`, `ClimateScenarios.cs`, `SeasonScenarios.cs` ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=température saisonnière|eau sur la piste|météo|ciel :` si un fichier est corrigé ; sinon aucun.
- Critère de sortie : liste des constats (corrigés ou ouverts).
