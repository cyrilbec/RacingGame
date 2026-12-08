# Prompt 14 — Température saisonnière dans la physique

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-temperature-physique.md](contrat-temperature-physique.md).

- Objectif : la température de l'option `weather.temperature` (prompt 06) atteint la chronologie météo, donc l'évaporation. Effet physique accepté par l'utilisateur.
- Fichiers de départ : `src/RacingGame.Physics/Weather/WeatherPresets.cs` (`Create`, `Key`, `DryAirC`) ; `src/RacingGame.Host/HostConditionsExtensions.cs` (l.12) ; `src/RacingGame.Host/HostSettings.cs` (`Conditions`, l.72) ; `src/RacingGame.Frontend/Settings/WeatherSettings.cs` (`Temperature`, posé au prompt 06).
- Ne pas modifier `SeasonTemperatureScenarios.cs` ni ses attentes ; cas faux = `Bloqué (échec : <cas>)`. Un scénario existant qui compare des conditions enregistrées à `WeatherPresets.Create` (ex. `FrontiereReglagesScenarios.cs`, l.~117) passe la température enregistrée à la surcharge neuve : même équivalence, aucun seuil touché.
- Sans `AirTemperatureC`, chronologies identiques au bit à aujourd'hui (scénarios météo et eau existants inchangés).
- Scénarios d'itération : `RG_ONLY=température saisonnière|eau sur la piste|météo|réglages|frontière` ; fin de prompt : suite headless complète (chemin de session de l'hôte touché). Banc obligatoire (`AGENTS.md`) : `--bench`, `RG_ONLY=eau sur la piste`, un `AVERT` se signale.
- Critère de sortie : tous les contrôles verts ; compte rendu : écart de la partie par défaut (option à 20 °C ; préréglages pluvieux à 20 − 0,06·I au lieu de 18 − 0,06·I, évaporation × 1,149).
