# Prompt 13 — Scénarios physiques de la température saisonnière

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-temperature-physique.md](contrat-temperature-physique.md).

- Objectif : tests d'abord. `src/RacingGame.Physics.Headless/SeasonTemperatureScenarios.cs`, contrôle « eau sur la piste : température saisonnière (évaporation, chronologie) » enregistré dans `Program.cs` à côté des contrôles « eau sur la piste » (l.~310) ; une ligne dans `src/RacingGame.Physics.Headless/README.md`. Chaque ligne des deux tableaux du contrat et le cas du film sont une assertion.
- Signatures seules : surcharge `WeatherPresets.Create(..., float dryAirC)` avec `throw new NotImplementedException()` ; propriété `HostConditions.AirTemperatureC` (`src/RacingGame.Host.Contract/HostSettingsData.cs`, l.~21, comme `Wind`), sans lecture. Rien d'autre dans le code du jeu.
- Fichiers de départ : `src/RacingGame.Physics.Headless/TrackWaterScenarios.cs` (`StraightRoad`, `Advance`, `Dt`, `Drying` l.~146 ; `Create` est privé : en reprendre le corps), `src/RacingGame.Host/HostConditionsExtensions.cs`.
- En-tête natif : si `HostConditions` y figure, le régénérer (`dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`).
- Scénarios d'itération : `RG_ONLY=température saisonnière|en-tête` ; attendu : compilation verte, contrôle en échec sur les seuls cas qui passent par `Create(..., dryAirC)` ou `AirTemperatureC` ; le tableau d'évaporation et le film passent déjà (le code lit déjà la température). Un cas d'évaporation en échec : vérifier le calcul du contrat, le signaler, ne pas l'ajuster au résultat.
- Critère de sortie : cas écrits, valeurs du contrat inchangées, contrôles « eau sur la piste » existants verts.
