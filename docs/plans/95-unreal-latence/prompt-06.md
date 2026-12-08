# Prompt 06 — Sortie HDR

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-module.md](contrat-module.md).

- `Config/DefaultEngine.ini`, `[/Script/Engine.RendererSettings]` : `r.AllowHDR=1`.
- Dans `RacingPerf::Apply` : `N = IsOffline() ? 0 : HdrNits()` ; `UGameUserSettings* U = GEngine->GetGameUserSettings()` ; si `N > 0 && U->SupportsHDRDisplayOutput()` : `U->EnableHDRDisplayOutput(true, N)`, sinon `U->EnableHDRDisplayOutput(false)`. `N > 0` sans écran HDR : un avertissement au journal, image SDR.
- HDR actif seulement : pas de LUT d'étalonnage (`Env->Post->Settings.ColorGradingIntensity = 0`, les LUT sont faites en SDR) et HUD composé à part (`r.HDR.UI.CompositeMode` = 1, `r.HDR.UI.Level` = 1 ; vérifier les noms). HDR coupé : rien ne change par rapport à aujourd'hui.
- `RG_PERF` : `hdr=` donne les nits réellement actifs (0 si refusé).
- Fichiers de départ : `RacingPerf.*`, `RacingLookGrade.cpp` ~9-30, `RacingHostSubsystem.cpp` ~630-660 (`ApplySettings` des réglages utilisateur, avant `ApplyQuality`). Le sous-agent ne cherche rien d'autre.
- Tableau de bord, rétroviseurs : ne pas les retoucher ; ils sont jugés à l'essai.
- Scénarios d'itération : aucun.
- Critère de sortie : `./tools/unreal/build.ps1` en code 0.
