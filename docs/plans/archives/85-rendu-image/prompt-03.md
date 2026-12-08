# Prompt 03 — Unreal : reflets et débruitage

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-unreal.md](contrat-unreal.md), [contrat-reglages.md](contrat-reglages.md), [contrat-sondes.md](contrat-sondes.md).

- Objectif : `UnrealRayReconstruction`, `UnrealReflectionLighting`, `UnrealReflectionBounces`, `UnrealTranslucentReflections` (ceux déclarés au prompt 02), selon les lignes du contrat Unreal et les noms exacts des sondes S1 et S4.
- Fichiers de départ (dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`) : nouveaux `RacingLookLight.h`/`.cpp` (namespace `RacingRender`, `void ApplyLight(int32 Setting, int32 Value, ARacingEnvironment* Env)`) ; `RacingRenderSettings.cpp` (`ApplySettings`, plan 82 : un `case` d'une ligne par réglage) ; `RacingRenderQuality.cpp` (`Rows` ~40-45, `RayMode`, `ReflectionBounces`, `FrontLayer` : le préréglage du contrat remplace ces colonnes pour Haut et Ultra ; les colonnes restent la source du préréglage, mises aux valeurs B / M / H / U du contrat) ; nouveau `Tests/RenderLightTest.cpp` (`RacingGame.Render.Light`).
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Unreal` (la ligne Godot du garde-fou « deux clients » reste rouge, attendu) ; `tools/unreal/check-boundary.ps1`, `tools/unreal/build.ps1`, `tools/unreal/test.ps1`.
- Critère de sortie : build et G6 verts, `RacingGame.Render.Light` vert, aucune ligne Unreal de ces quatre réglages dans les manques du garde-fou.
