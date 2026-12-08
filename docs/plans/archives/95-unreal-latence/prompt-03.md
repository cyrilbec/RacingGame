# Prompt 03 — Reflex indépendant de la génération d'images

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-module.md](contrat-module.md).

- Retirer de `RacingRenderQuality.cpp` (~93) la ligne qui règle `t.Streamline.Reflex.Enable` sur `bFrameGen`.
- Dans `RacingPerf::Apply` : `R = IsOffline() ? 0 : Reflex()` ; si `r.Streamline.DLSSG.Enable` vaut 1 (`RacingRender::GetCVar`), `R = max(R, 1)` (la génération d'images exige Reflex). Puis `SetCVarOptional` : `t.Streamline.Reflex.Enable` = `R > 0 ? 1 : 0` ; `t.Streamline.Reflex.Mode` = `R` (0 coupé, 1 faible latence, 2 avec boost).
- Journaliser dans `RG_PERF` la valeur appliquée (après le forçage), pas la valeur demandée.
- Fichiers de départ : `RacingPerf.*`, `RacingRenderQuality.cpp` ~74-93. Le sous-agent ne cherche rien d'autre.
- Scénarios d'itération : aucun.
- Critère de sortie : `./tools/unreal/build.ps1` en code 0.
