# Prompt 02 — Liaison Unreal de l'API version 3

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-api.md](contrat-api.md) (section « Liaison Unreal »).

- Objectif et périmètre : trois pointeurs dans `FRacingHostApi`, `GetRoadOverlay`, `CopyRoadTexture`, `PendingSkidPoints` et `TakeSkidPoints` dans `URacingHostSubsystem`. Test `RacingGame.Road.Api` : `sizeof(rg_road_overlay_info)` = 104, `sizeof(rg_skid_point)` = 36, `RG_API_VERSION` = 3.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostApi.h` (l.11-45), `RacingHostApi.cpp` (`Load` l.6-77), `RacingHostSubsystem.h` (l.30, l.41), `RacingHostSubsystem.cpp` (`TickHost` l.173-182, `RoadFrame` l.229-237), `Tests/` (modèle : `EnvironmentTest.cpp`).
- Scénarios d'itération : aucun headless ; `tools/native/publish-host.ps1`, `tools/unreal/build.ps1`, `tools/unreal/test.ps1`.
- Critère de sortie : build réussi ; `test.ps1` vert, nouveau test compris ; un lancement `-game` sur Imola (`capture-track-render.ps1 -Tag p02 -State sec`) ne journalise aucune erreur de version de l'API.
