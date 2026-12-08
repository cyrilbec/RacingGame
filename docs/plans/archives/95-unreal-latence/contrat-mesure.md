# Contrat — journal `RG_PERF`

Lu par le prompt 02.

- Une ligne toutes les 5 s de conduite, catégorie `LogRacingRender`, rien si `RacingPerf::IsOffline()` :
  `RG_PERF images=N image_ms=M p99_ms=P gpu_ms=G ecran_pct=S latence_ms=L jeu_ms=J rendu_ms=R reflex=r dynres=t megalights=m hdr=h`
- `image_ms` : moyenne des `DeltaSeconds` ; `p99_ms` : valeur triée au rang `ceil(0,99 × N) - 1` ; `gpu_ms` : moyenne de `FPlatformTime::ToMilliseconds(RHIGetGPUFrameCycles())` (comme `RacingCapture.cpp` ~385).
- `ecran_pct` : `GEngine->GetDynamicResolutionCurrentStateInfos(Infos)` puis `Infos.ResolutionFractionApproximations[GDynamicPrimaryResolutionFraction] * 100` quand la résolution dynamique est active (`DynamicResolutionState.h`), sinon `r.ScreenPercentage`.
- Latence : `IModularFeatures::Get().GetModularFeatureImplementations<ILatencyMarkerModule>(ILatencyMarkerModule::GetModularFeatureName())` ; `SetEnabled(true)` au premier échantillon ; première implémentation avec `GetTotalLatencyInMs() > 0` : `latence_ms` = total, `jeu_ms` = `GetGameLatencyInMs()`, `rendu_ms` = `GetRenderLatencyInMs()` ; aucune : `n/d`. En-têtes `Performance/LatencyMarkerModule.h`, `Features/IModularFeatures.h`.
- `r t m h` : `Reflex()`, `DynamicTargetFps(cible du préréglage)`, `MegaLights(qualité)`, `HdrNits()` ; qualité et cible mémorisées par `Apply`.
