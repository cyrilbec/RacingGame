# Prompt 05 — Client Godot : valeurs décidées par l'hôte

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-reglages.md](contrat-reglages.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : Godot applique les valeurs décidées par l'hôte (échelle, mode de mise à l'échelle, plafond, résolution des rétroviseurs, cascades et distance des ombres du soleil) ; plus aucun préréglage de ces réglages dans le client.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Assembly/RenderSettingsApply.cs` (`Value`, `Effective`, `Percent`, `Apply`), `src/clients/RacingGame.Client.Godot/Assembly/RenderQualitySettings.cs` (`Apply`), `src/clients/RacingGame.Client.Godot/Vehicle/VehicleMirrors.cs` (`_resolutionPercent`), `src/clients/RacingGame.Client.Godot/Assembly/WorldEnvironmentBuilder.cs` (soleil), `src/clients/RacingGame.Client.Godot/Assembly/SkyDriver.cs` (lune), `tests/godot/verify_render_look.gd`, `src/clients/RacingGame.Client.Godot/README.md`.
- `RenderSettingsApply.Decided(HostRenderSetting)` : lit `ClientHost.Services.Render.EffectiveRenderSetting`, une fois, avec cache (modèle : `Value`). `Value` et `Effective` des autres réglages ne changent pas.
- Appliquer par une méthode pure `ApplyDecided(Viewport viewport, DirectionalLight3D sun, int scale, int upscaler, int maxFps, int cascades, int distance, bool applyFrameLimit)` appelée par `Apply` avec `Decided(…)` et `applyFrameLimit` vrai hors `DisplayServer.GetName() == "headless"` ; correspondances de `contrat-reglages.md` (mode : `Pick` existant ; cascades : 1 `Orthogonal`, 2 `Parallel2Splits`, 4 `Parallel4Splits` ; la distance vient de `Decided(SunShadowDistance)`, priorité de `GodotShadowDistance` décidée par l'hôte). La lune de `SkyDriver` doit suivre la distance du soleil.
- Les `case` de `MirrorContent`, `MirrorShadows`, `StaticShadows`, `SunShadowCascades`, `SunShadowDistance` (ajoutés neutres au prompt 03) deviennent définitifs : les trois premiers `break` avec « lu par … plan 130 ou 131 », les deux autres appliqués par `ApplyDecided`. `case ResolutionScale`, `GodotUpscaler`, `FrameRateLimit` : appliquer toujours (plus de `if (!auto)`).
- Supprimer de `RenderQualitySettings.Apply` les lignes `Scaling3DMode`, `Scaling3DScale` et `DirectionalShadowMaxDistance` (et le commentaire d'atlas devenu faux) ; `VehicleMirrors` lit `Decided(GodotMirrorResolution)` à la place de `Percent`.
- Test N5 : étendre `tests/godot/verify_render_look.gd` : `ApplyDecided` (67, 2, 120, 2, 150) donne échelle 0,67, FSR 2, `Engine.MaxFps` 120, `Parallel2Splits`, 150 ; (50, 1, 60, 1, 80) donne 0,5, FSR 1, 60, `Orthogonal`, 80 ; `applyFrameLimit` faux laisse `Engine.MaxFps` inchangé ; remettre 0 à la fin.
- Une phrase dans le README du client Godot (valeurs décidées par l'hôte, `Decided`).
- Contrôle : `./tools/test.ps1 -Palier unit,architecture`, puis `./tools/test.ps1 -Palier godot -Only render_look` (une seule instance Godot). Preuves 3, 6, 7, 8. Ne pas toucher aux seuils des autres tests.
