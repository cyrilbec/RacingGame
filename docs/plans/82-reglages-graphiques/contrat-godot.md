# Contrat — application des réglages par Godot

Lu par le prompt 04. Valeur lue par `ClientHost.Services.Render.RenderSetting(s)` ; `HostRenderSettingValues.Auto` (-1) = ne rien changer au préréglage. Une valeur inconnue = `Auto`.

## Forme exigée par le garde-fou

Un fichier `Assembly/RenderSettingsApply.cs`, classe `internal static class RenderSettingsApply`, une instruction `switch` avec un `case HostRenderSetting.<Nom>:` par réglage commun ou préfixé `Godot` appliqué par les clients (aucun `case` pour un réglage `Unreal*` ni pour un réglage appliqué par l'hôte : `ParticleDensity`, `SprayRange`, `EmitterCapacity`, `ParticleLighting`). Appelée à la fin de `RenderQualitySettings.Apply`, après `StageLook.Apply`. Une ligne `GD.Print("RG_RENDER_SETTINGS " + "<Nom>=<valeur|auto> …")` pour les réglages du `switch`.

## Correspondances

| Réglage | Application (valeur `v`) |
|---|---|
| `ResolutionScale` | `viewport.Scaling3DScale = v / 100f` |
| `ShadowQuality` | `RenderingServer.DirectionalShadowAtlasSetSize([2048, 4096, 8192, 8192][v], false)` ; `RenderingServer.DirectionalSoftShadowFilterSetQuality([SoftVeryLow, SoftLow, SoftMedium, SoftHigh][v])` (`RenderingServer.ShadowQuality`) |
| `GlobalIllumination` | `env.SdfgiEnabled = v > 0 && Has(RenderFeature.Sdfgi)` ; `v > 0` : `env.SdfgiCascades = [_, 4, 6, 8][v]` |
| `ReflectionQuality` | `env.SsrMaxSteps = [16, 32, 64, 128][v]` (l'interrupteur `Ssr` garde la main sur `SsrEnabled`) |
| `VegetationDistance` | `VegetationLodDistances` : chaque distance finie × `v / 100f` |
| `GrassDensity` | `GrassBlades.Refresh` : `limit = MathF.Min(1f, density * 1.08f * v / 100f)` (`v = 100` si `Auto`) |
| `ParticleCollision` | champ de hauteur `SoilLanding` des grains et mottes (plan 81, `Vehicle/VehicleTireEmissions.cs`) : 0 aucun, 1 résolution 256, 2 résolution 512 |
| `ParticleSoftFade` | `ProximityFadeEnabled = v == 1` sur les matériaux des particules du plan 81 (`Vehicle/VehicleTireEmissions.cs`, `Gameplay/SprayView.cs`) |
| `FrameRateLimit` | `Engine.MaxFps = v` (0 = aucune) |
| `VerticalSync` | `DisplayServer.WindowSetVsyncMode(v == 1 ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled)` |
| `GodotShadowDistance` | `look.Sun.DirectionalShadowMaxDistance = v` |
| `GodotUpscaler` | `viewport.Scaling3DMode = [Bilinear, Fsr, Fsr2][v]` (`Viewport.Scaling3DModeEnum`) |
| `GodotAntiAliasing` | d'abord `Msaa3D = Disabled`, `ScreenSpaceAA = Disabled`, `UseTaa = false` ; puis 1 `ScreenSpaceAA = Fxaa`, 2 `Smaa`, 3 `Msaa3D = Msaa2X`, 4 `Msaa4X`, 5 `UseTaa = true` |

`GrassDensity` et `VegetationDistance` sont lus là où la valeur sert (`GrassBlades`, `RenderQualitySettings.VegetationLodDistances`), par un accesseur de `RenderSettingsApply` (`Percent(HostRenderSetting)` : `v` ou 100 si `Auto`) ; le `case` du `switch` les journalise seulement.
