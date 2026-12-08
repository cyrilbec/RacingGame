# Prompt 05 — Unreal : optique et atmosphère

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-unreal.md](contrat-unreal.md), [contrat-reglages.md](contrat-reglages.md), [contrat-sondes.md](contrat-sondes.md).

- Objectif : côté Unreal, `LensEffects`, `UnrealBloomMethod` (si S3 positive), `DepthOfField`, `VolumetricFogQuality`, `LightShafts`, selon le contrat Unreal.
- Fichiers de départ (dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`) : nouveaux `RacingLookOptics.h`/`.cpp` (`ApplyOptics(int32 Setting, int32 Value, ARacingEnvironment* Env)` ; `UpdateDepthOfField(...)` pour le changement de caméra) ; `RacingRenderSettings.cpp` (un `case` d'une ligne par réglage) ; `RacingEnvironment.cpp` (`Sun` ~44-52, post ~74-116 : `SceneFringeIntensity` ~113, `LensFlareIntensity` ~115 ; ne pas changer les valeurs de base, `ApplyOptics` les surcharge) ; `RacingReplayCameras.cpp` (point où la caméra de ralenti devient active ou inactive : appel de `UpdateDepthOfField`) ; vue intérieure : mode de caméra du pion (`RacingCarPawn.cpp`, rechercher le mode cockpit) ; nouveau `Tests/RenderOpticsTest.cpp` (`RacingGame.Render.Optics`).
- Distance de mise au point en ralenti : position de la voiture suivie lue où `RacingReplayCameras` la lit déjà (aucune nouvelle lecture hors du contrat de frontière).
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Unreal` ; `tools/unreal/check-boundary.ps1`, `build.ps1`, `test.ps1`.
- Critère de sortie : build, G6 et `RacingGame.Render.Optics` verts (chaque choix relu) ; ces réglages absents des manques Unreal du garde-fou.
