# Contrat — module `RacingPerf`

Lu par les prompts 01 à 06. Fichiers `RacingPerf.h` et `RacingPerf.cpp` dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`.

```cpp
class ARacingEnvironment;
namespace RacingPerf
{
	int32 Reflex();                                  // 0 coupé, 1 actif, 2 boost ; Auto -> 1
	int32 DynamicTargetFps(int32 PresetTargetFps);   // 0 = coupée ; Auto -> PresetTargetFps
	int32 MegaLights(int32 Quality);                 // 0 ou 1 ; Auto -> Quality >= 2 ? 1 : 0
	int32 HdrNits();                                 // 0 = SDR ; Auto -> 0
	bool IsOffline();                                // RacingCapture::IsRequested() || RacingReplayRender::IsRequested()
	void Apply(int32 Quality, int32 PresetTargetFps, ARacingEnvironment* Env);   // Env peut être nul
}
```

- Chaque accesseur lit `RacingRender::Setting(RG_HOST_RENDER_SETTING_UNREAL_…)` ; -1 = Auto.
- `Apply` est appelée à la fin de `RacingRender::ApplyQuality` (`RacingRenderQuality.cpp`), après `ApplySettings(Env)`, avec `GQuality` et `R.TargetFps`.
- `IsOffline()` vrai : Reflex, résolution dynamique et HDR coupés (MegaLights suit son réglage).
- Variables console : `RacingRender::SetCVar` (moteur) ou `SetCVarOptional` (plugin facultatif).
- Aucune dépendance de module vers les plugins NVIDIA.
