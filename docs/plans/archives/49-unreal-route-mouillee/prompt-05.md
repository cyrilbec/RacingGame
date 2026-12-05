# Prompt 05 — Textures de gomme et d'eau

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-route.md](contrat-route.md) (sections « Textures » et « Paramètres »).

- Objectif et périmètre : `FRacingRoadTextures`, `RacingRoad::RgbToBgra` et son test ; instances dynamiques `MID_Color`, `MID_Surface`, `MID_Normal` créées par `ARacingRoadSurface`, d'abord sur `M_RgRoadDebug` ; paramètres écrits à chaque image ; journal `RG_ROAD textures`.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRoadSurface.h/.cpp` (prompt 04), `RacingHostSubsystem.h` (`CopyRoadTexture`, `GetLastView`).
- Scénarios d'itération : `build.ps1`, `test.ps1` (`RacingGame.Road.Bgra`), `capture-track-render.ps1 -Tag p05 -State route -RoadDebug 1`.
- Critère de sortie : test vert ; journal : `rev_gomme` > 0 pour les trois états, `rev_eau` > 0 pour `humide` et `mouille`, tailles `gomme=9881x192` sur Imola (repli d'un seul bloc).
