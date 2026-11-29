# Prompt 10 — Météo : aspect, pluie, état de piste

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : remplir `Weather` ; le client n'appelle plus `WeatherLookModel`, `RainHudStatus`, `RainIntensity` et ne lit plus `Weather`, `Water`, `Conditions`.
  - Tests d'abord : « frontière : équivalence météo » : sur une météo programmée (sec, pluie montante, pluie décroissante) et 20 s simulées, `Weather.Look` égale la sortie lissée de `WeatherLookModel` (`Compute`, `Target`, `Smooth`) avec les mêmes pas, `RainRateMmPerHour` égale `RainIntensity.ToMillimetersPerHour(intensité × 100)`, `HudTrend` égale `RainHudStatus.Trend`, `HudWaterLevel` égale `RainHudStatus.Classify(DepthFromR8(...))` à la position de la voiture (cas en piste et hors piste), `TireCompound` copié.
  - L'hôte appelle ces fonctions dans `Tick` (une fois par image, avec le pas réel pour le lissage) ; le texte du HUD (`MinimalHud.WeatherText`, `RainHudStatus.Arrow` et `Label`) reste côté client à partir de `HudTrend` et `HudWaterLevel`, énumérations jumelles déclarées dans `RacingGame.Host`.
  - Migrer `WeatherLook.cs` (~20-75 : applique `Look`), `RacingGameRoot.Presentation.cs` (~50-76), `RacingGameRoot.cs` (~250, 272), `MinimalHud.cs` (~229).
  - `WeatherMenuSettings.cs`, `WetTrackVerifier.cs` et `VehicleSelectionMenu.cs` restent au cliquet (prompt 16).
- Fichiers de départ : `src/RacingGame.Client/Assembly/WeatherLook.cs`, `RacingGameRoot.Presentation.cs`, `src/RacingGame.Frontend/Weather/WeatherLookModel.cs` (~17), `src/RacingGame.Physics/Weather/RainHudStatus.cs` (~10), `src/RacingGame.Host/GameHost.Tick.cs`.
- Cliquet : retirer les lignes des fichiers migrés.
- Scénarios d'itération : `RG_ONLY=frontière|host|météo` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, empreinte inchangée.
