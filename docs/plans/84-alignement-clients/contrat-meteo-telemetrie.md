# Contrat — météo en facteurs et télémétrie tenue par l'hôte

Lu par les prompts 03 et 04.

## Vue (`FrameView.CurrentVersion` 15 → 16, `RG_FRAME_VIEW_VERSION` régénéré)

`WeatherLookView` (`src/RacingGame.Host.Contract/FrameView.Camera.cs` ~47) devient, dans cet ordre, sans unité sauf mention :

| Champ | Valeur (g = nuages lissés, 0..1) |
|---|---|
| `SunFactor` | 1 − 0,8 g |
| `AmbientEnergyFactor` | 1 − 0,12 g |
| `BackgroundFactor` | 1 − 0,45 g |
| `AmbientColorWeight` | 0,55 g |
| `CloudWeight` | g (couleur du brouillard et part du ciel dans le brouillard) |
| `FogDensity` | 1,06 / visibilité, en 1/m (inchangé) |
| `AdjustmentEnabled` (byte) | g > 0,001 (inchangé) |
| `AdjustmentSaturation` | 1 − 0,35 g (inchangé) |
| `OffRoadWetness` | inchangé |

- Constantes dans `PresentationConstants` (`src/RacingGame.Host.Contract/SceneConstants.cs`), exportées en `#define RG_*` : `CloudAmbientColor` (0,62 ; 0,69 ; 0,78 ; 1), `CloudFogColor` (0,50 ; 0,53 ; 0,57 ; 1), `CloudSkyAffect` 0,9. Couleurs linéaires.
- Application par un moteur, base sèche B relevée sur ses propres composants au démarrage : énergie soleil = B × `SunFactor` ; couleur ambiante = lerp(B, `CloudAmbientColor`, `AmbientColorWeight`) ; énergie ambiante = B × `AmbientEnergyFactor` ; fond = B × `BackgroundFactor` ; couleur du brouillard = lerp(B, `CloudFogColor`, `CloudWeight`) ; part du ciel = lerp(B, `CloudSkyAffect`, `CloudWeight`).
- Disparaissent : `WeatherBaseCommand`, `IGameSession.SetWeatherBase`, `rg_host_set_weather_base`, `WeatherLookBase`, `WeatherPublisher.SetBase`. `WeatherLookModel.Compute(in WeatherInputs)` rend les facteurs. Cas de référence : g = 0,5 → `SunFactor` 0,6, `AmbientEnergyFactor` 0,94, `BackgroundFactor` 0,775, `AmbientColorWeight` 0,275, `AdjustmentSaturation` 0,825.

## Télémétrie

- Nouveau champ de `FrameView` (fin du bloc présentation, byte) : `TelemetryPanelVisible`, rempli depuis `GameHost.TelemetryVisible`, que seule la touche `ControlActionKind.Telemetry` bascule.
- Disparaissent : `IHostCommands.SetTelemetryVisible`, `rg_host_set_telemetry_visible`, la bascule locale du panneau sur `HostAction.ToggleTelemetryPanel` dans Godot (`FfbTelemetryHud`) et dans Unreal (`RacingHostSubsystem.cpp` ~263, `bTelemetryPanelVisible`). L'événement reste émis ; aucun client ne s'en sert pour l'affichage.
- Les deux clients montrent le panneau si et seulement si `TelemetryPanelVisible` vaut 1.

## Unreal (prompt 04), correspondance des composants

Soleil `UDirectionalLightComponent::Intensity` ; ambiance `USkyLightComponent` (`Intensity`, `LightColor`) ; fond `USkyAtmosphereComponent::SkyLuminanceFactor` ; brouillard `UExponentialHeightFogComponent` (`FogInscatteringLuminance` pour la couleur, densité inchangée). La part du ciel (`CloudSkyAffect`) n'a pas d'équivalent dans Unreal : `CloudWeight` y règle seulement la couleur du brouillard.
