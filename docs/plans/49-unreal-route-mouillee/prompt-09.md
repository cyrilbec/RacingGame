# Prompt 09 — Reflets de l'eau stagnante

Modèle : Sonnet, thinking low.

Contrats à lire : [contrat-pluie.md](contrat-pluie.md) (section « Reflets »).

- Objectif et périmètre : relever `r.Lumen.Reflections.MaxRoughnessToTrace` (`-ListCVars`) ; réflexions d'écran en Bas ; planche de comparaison Haut contre Ultra. Pas de nouvel effet de pluie.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRenderQuality.cpp` (`ApplyQuality`), `RacingRender.cpp` (`SetCVarOptional`), `tools/unreal/capture-track-render.ps1` (`-ListCVars`).
- Scénarios d'itération : `build.ps1`, `capture-track-render.ps1 -Tag p09-<préréglage> -State mouille -Quality <Bas|Haut|Ultra>`.
- Critère de sortie : contrôle à l'œil sur `depart` et `rasant` : ciel et décor reflétés dans les flaques en Haut et en Ultra, et reflets d'écran en Bas ; `gpu_ms` des trois préréglages dans les Acquis.
