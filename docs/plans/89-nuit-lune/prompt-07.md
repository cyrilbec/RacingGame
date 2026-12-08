# Prompt 07 — Vue, réglages et options de nuit

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-vue-nuit.md](contrat-vue-nuit.md), [contrat-feux-voitures.md](contrat-feux-voitures.md).

- Objectif : champs de nuit de `SkyView`, bloc `LampsView`, version de `FrameView` + 1, en-tête natif régénéré (`dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`), publication dans `SkyPublisher` et un `LampsPublisher` neuf (`IFramePublisher`), réglages de rangs 42 à 44 (contrat), option `car.headlights`, description de séance (feux, `night_lights.json`).
- Fichiers de départ : `src/RacingGame.Host.Contract/FrameView.Sky.cs`, `FrameView.cs` (l.111, l.196, `CurrentVersion` l.168), `HostRenderData.cs` (`HostRenderSetting`) ; stop des adversaires : `OpponentState.BrakeLightOn` (prompt 14) ; `src/RacingGame.Host/SkyPublisher.cs` ; `GameHost.Tick.cs` ; `src/RacingGame.Host/Presentation/SessionInfoBuilder.cs`, `StageSceneDescription.cs` ; `src/RacingGame.Host/Options/OptionCatalog.Render.cs`, `OptionCatalog.Car.cs`.
- Scénarios à ajouter dans `SkyViewScenarios.cs` : mode Date de nuit (soleil −30°) ⇒ phares allumés, `EmissiveScale` < 1 ; adversaires classés par distance (bit 4 sur les N plus proches) ; mode 0 ⇒ valeurs du contrat.
- Frontière : ne pas l'inclure dans `RG_ONLY` ; aucune exception.
- Scénarios d'itération : `RG_ONLY=vue du ciel|ciel :|en-tête|catalogue`.
- Critère de sortie : ces contrôles verts, `--check` vert.
