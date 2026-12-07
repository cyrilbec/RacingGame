# Contrat — application Godot du plan 85

Lu par les prompts 04, 06, 07. Réglages sans préfixe seulement. `v` = valeur effective (`RenderSettingsApply`, plan 82 ; préréglage Godot = même colonne B / M / H / U que `contrat-reglages.md`, index du préréglage Godot courant). Fichiers dans `src/clients/RacingGame.Client.Godot/`.

| Réglage | Fichier (prompt) | Application |
|---|---|---|
| `ColorLut` | `Look/LookGrade.cs` (04) | 0 : `env.AdjustmentColorCorrection = null` ; 1, 2 : `env.AdjustmentEnabled = true`, `env.AdjustmentColorCorrection` = `Texture3D` chargée de `res://look/luts/diffusion.png` ou `film.png` (import `Texture3D`, 16 tranches horizontales, 1 verticale) ; les réglages existants de `adjustment_*` sont conservés |
| `LensEffects` | `Look/LensEffects.cs` + `Look/lens_effects.gdshader` (06) | `ColorRect` plein écran dans un `CanvasLayer` placé sous l'interface (couche inférieure à celle du HUD), shader `canvas_item` lisant `hint_screen_texture` : aberration chromatique radiale, décalage des canaux rouge et bleu de ±`a` × r² (r = distance au centre, 0 à 1), `a` = [0, 0.0015, 0.003][v] ; 0 = nœud caché |
| `DepthOfField` | `Look/DepthOfFieldView.cs` (06) | `CameraAttributesPractical` de la caméra active : ralenti et `v` ≥ 1 : `DofBlurFarEnabled` vrai, `DofBlurFarDistance` = distance caméra → voiture suivie + 5 m, `DofBlurFarTransition` 20 m, `DofBlurAmount` 0.08 ; vue intérieure et `v` = 2 : `DofBlurNearEnabled` vrai, `DofBlurNearDistance` 0.9 m, `DofBlurNearTransition` 0.4 m, `DofBlurAmount` 0.05 ; sinon les deux faux |
| `VolumetricFogQuality` | `Look/FogQuality.cs` (06) | `RenderingServer.EnvironmentSetVolumetricFogVolumeSize(size, depth)` avec size [64, 96, 128, 160][v], depth [64, 96, 128, 160][v] ; l'interrupteur `VolumetricFog` garde la main sur `env.VolumetricFogEnabled` |
| `LightShafts` | `Look/FogQuality.cs` (06) | soleil (`DirectionalLight3D` du look) : `LightVolumetricFogEnergy` = [0, 1.6][v] ; `env.VolumetricFogAnisotropy` = 0.6 si `v` = 1 (diffusion vers l'avant), sinon valeur actuelle |
| `ExhaustHaze` | `Vehicle/ExhaustHaze.cs` + `Vehicle/exhaust_haze.gdshader` (07) | voir prompt 07 |

Contrôle : `tools/godot/verify_render_look.gd` (nouveau, `--headless`) : pour chaque réglage et chaque choix, applique et relit les propriétés du tableau ; sortie `PASS`/`FAIL` par ligne, code de retour non nul en cas d'échec. Chaque prompt Godot y ajoute ses lignes.
