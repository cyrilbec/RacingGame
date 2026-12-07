# Prompt 06 — Vue, options et proposition météo

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-vue-saisons.md](contrat-vue-saisons.md), [contrat-climat.md](contrat-climat.md).

- Objectif : bloc `SeasonView` (fin de `FrameView`, version + 1, en-tête natif régénéré par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`), `SeasonPublisher` (`IFramePublisher`), options `time.season`, `weather.temperature`, `weather.climate`, `weather.propose`, réglage F+22.
- Fichiers de départ : `src/RacingGame.Host.Contract/FrameView.cs` (tableaux en ligne : `OpponentViews`) ; `src/RacingGame.Host/SkyPublisher.cs` ; `src/RacingGame.Host/Options/OptionCatalog.Time.cs`, `OptionCatalog.Weather.cs`, `OptionCatalog.Render.cs` ; `src/RacingGame.Host/WeatherPublisher.cs` (l.72-75, température par défaut).
- Scénarios à ajouter (`SkyViewScenarios.cs`) : mode 0 ⇒ valeurs du contrat ; Road Atlanta 15 janvier ⇒ `Leaf` du tulipier 0, `GrassGreen01` < 0,3 ; 15 octobre ⇒ `Autumn` du liquidambar > 0.
- Frontière : champs non encore lus par les clients ; ne pas l'inclure dans `RG_ONLY`, aucune exception.
- Scénarios d'itération : `RG_ONLY=vue du ciel|ciel :|en-tête|catalogue`.
- Critère de sortie : contrôles verts, `--check` vert.
