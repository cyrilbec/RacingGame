# Prompt 04 — Résolution dynamique

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-module.md](contrat-module.md).

- Dans `RacingPerf::Apply` : `T = IsOffline() ? 0 : DynamicTargetFps(PresetTargetFps)`.
  - `T == 0` : `r.DynamicRes.OperationMode` = 0.
  - Sinon : `r.DynamicRes.FrameTimeBudget` = `1000 / T` (ms) ; `r.DynamicRes.MaxScreenPercentage` = `r.ScreenPercentage` courant (préréglage ou réglage « Échelle de rendu », jamais dépassé) ; `r.DynamicRes.MinScreenPercentage` = `min(50, max)` ; `r.DynamicRes.OperationMode` = 2.
- Vérifier chaque nom de variable dans le moteur (`SetCVar` renvoie faux si absent) et, si l'activation par variable ne suffit pas, passer aussi par `UGameUserSettings::SetDynamicResolutionEnabled`. DLSS et TSR restent le suréchantillonneur.
- Fichiers de départ : `RacingPerf.*`, `RacingRender.h` (`SetCVar`, `GetCVar`), `RacingRenderQuality.cpp` ~74-85, `RacingReplayRenderer.cpp` ~55-60. Moteur : `C:\Users\Cyril\Epic Games\UE_5.8\Engine\Source\Runtime\Engine\Public\DynamicResolutionState.h`.
- Scénarios d'itération : aucun.
- Critère de sortie : `./tools/unreal/build.ps1` en code 0 ; le compte rendu dit quelles variables ont été confirmées et comment.
