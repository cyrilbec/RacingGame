# Prompt 07 — Nombres par préréglage et coût

Modèle : Haiku, thinking low.

Contrats à lire : [contrat-particules.md](contrat-particules.md) (« Préréglages »).

- Objectif et périmètre : nombres maximaux posés par `RacingRender::ApplyQuality` ; relevé de `gpu_ms` sous la pluie pour les quatre préréglages.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRenderQuality.cpp`, acteurs `ARacingRain`, `ARacingSpray`, `ARacingTireEmissions`.
- Scénarios d'itération : `build.ps1`, `capture-track-render.ps1 -Tag p07-<préréglage> -State pluie -Quality <préréglage>`.
- Critère de sortie : quatre planches ; `gpu_ms` de `depart` par préréglage dans les Acquis ; aucune régression de `noir` ou `brule`.
