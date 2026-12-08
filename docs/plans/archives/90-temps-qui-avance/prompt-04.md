# Prompt 04 — Heure locale dans la vue et au HUD

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-vue-temps.md](contrat-vue-temps.md).

- Objectif : champs d'heure locale de `SkyView`, version + 1, en-tête natif régénéré (`dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`), option `time.rate` et `TimeSettings.Rate`, réglage F+21, heure au HUD des deux clients.
- Fichiers de départ : `src/RacingGame.Host.Contract/FrameView.Sky.cs`, `src/RacingGame.Host/SkyPublisher.cs`, `src/RacingGame.Host/Options/OptionCatalog.Time.cs`, `OptionCatalog.Render.cs`, puis les deux fichiers de HUD du contrat.
- Scénarios d'itération : `RG_ONLY=vue du ciel|en-tête|catalogue|frontière`.
- Critère de sortie : contrôles verts, compilation des deux clients (Unreal présent ; sinon `AVERT` signalé).
