# Contrat — application des réglages par Godot

Lu par les prompts 04 et 06. Valeur lue par `ClientHost.Services.Render.RenderSetting(s)` ; `HostRenderSettingValues.Auto` (-1) = ne rien changer au préréglage. Une valeur inconnue = `Auto`.

## Forme exigée par le garde-fou

Un fichier `Assembly/RenderSettingsApply.cs`, classe `internal static class RenderSettingsApply`, une instruction `switch` avec un `case HostRenderSetting.<Nom>:` par réglage commun ou préfixé `Godot` (aucun `case` pour un réglage `Unreal*`). Appelée à la fin de `RenderQualitySettings.Apply`, après `StageLook.Apply`. Une ligne `GD.Print("RG_RENDER_SETTINGS " + "<Nom>=<valeur|auto> …")` pour tous les réglages Godot.

## Correspondances

| Réglage | Application (valeur `v`) |
|---|---|
| `ResolutionScale` | `viewport.Scaling3DScale = v / 100f` |
| `ShadowQuality` | `RenderingServer.DirectionalShadowAtlasSetSize([2048, 4096, 8192, 8192][v], false)` ; `RenderingServer.DirectionalSoftShadowFilterSetQuality([SoftVeryLow, SoftLow, SoftMedium, SoftHigh][v])` (`RenderingServer.ShadowQuality`) |
| `GlobalIllumination` | `env.SdfgiEnabled = v > 0 && Has(RenderFeature.Sdfgi)` ; `v > 0` : `env.SdfgiCascades = [_, 4, 6, 8][v]` |
| `ReflectionQuality` | `env.SsrMaxSteps = [16, 32, 64, 128][v]` (l'interrupteur `Ssr` garde la main sur `SsrEnabled`) |
| `VegetationDistance` | `VegetationLodDistances` : chaque distance finie × `v / 100f` |
| `GrassDensity` | `GrassBlades.Refresh` : `limit = MathF.Min(1f, density * 1.08f * v / 100f)` (`v = 100` si `Auto`) |
| `ParticleDensity` | prompt 06 : budgets de particules (voir les acquis du plan 81) × `v / 100f`, arrondis, au moins 1 si le budget du préréglage l'est |
| `FrameRateLimit` | `Engine.MaxFps = v` (0 = aucune) |
| `VerticalSync` | `DisplayServer.WindowSetVsyncMode(v == 1 ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled)` |
| `GodotShadowDistance` | `look.Sun.DirectionalShadowMaxDistance = v` |
| `GodotUpscaler` | `viewport.Scaling3DMode = [Bilinear, Fsr, Fsr2][v]` (`Viewport.Scaling3DModeEnum`) |
| `GodotAntiAliasing` | d'abord `Msaa3D = Disabled`, `ScreenSpaceAA = Disabled`, `UseTaa = false` ; puis 1 `ScreenSpaceAA = Fxaa`, 2 `Smaa`, 3 `Msaa3D = Msaa2X`, 4 `Msaa4X`, 5 `UseTaa = true` |

`GrassDensity` et `VegetationDistance` sont lus là où la valeur sert (`GrassBlades`, `RenderQualitySettings.VegetationLodDistances`), par un accesseur de `RenderSettingsApply` (`Percent(HostRenderSetting)` : `v` ou 100 si `Auto`) ; le `case` du `switch` les journalise seulement.
