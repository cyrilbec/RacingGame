# Prompt 04 — Réglages 37 et 38, forçage et accès côté Unreal

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : déclarer les deux réglages de bout en bout, sans effet visuel encore (les prompts 05 et 06 les lisent).
- Fichiers de départ (modèle à suivre : le réglage `UnrealScannedSurfaces` partout où il apparaît) :
  - `src/RacingGame.Host.Contract/HostRenderData.cs` (`HostRenderSetting`, commentaire des rangs réservés) ;
  - `src/RacingGame.Host/Options/RenderSettingTable.cs` (`Rows`, `UnrealPreset`) ;
  - `src/RacingGame.Launcher/OptionHelp.cs` (clés `render.set.*`) ;
  - `src/RacingGame.HeaderGenerator` (`--write` régénère `rg_frame_view.h`, puis `--check`) ;
  - côté Unreal (`src/clients/RacingGame.Client.Unreal/Source/RacingGame/`) : `URacingHostSubsystem::Apply` (liste des rangs publiés), `RacingRenderQuality.cpp` (`Rows`, lecture de `-rgfg=` comme modèle du forçage), `RacingRenderSettings.cpp` (`RacingRender::ApplySettings`, journal `RG_RENDER_SETTINGS`), `RacingRenderSettings.h`, `Tests/RenderSettingsTest.cpp`.
- Code : rangs 37 et 38 (noms, libellés, choix, Auto), textes d'aide, en-tête régénéré, publication, accès `SurfaceReliefActive()` / `KerbGeometryActive()` avec forçage `-rgrelief=` / `-rgkerbs=`, champs du journal.
- Test Unreal : dans `RenderSettingsTest.cpp`, Auto de chaque préréglage pour les deux rangs, puis forçage prioritaire.
- Scénarios d'itération : `RG_ONLY=frontière|natif : rôles, valeurs et vocabulaire` ; `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1`.
- Critère de sortie : contrôles verts ; `check-boundary.ps1 -DossierUnreal` (lancé par `build.ps1`) sans écart.
- Acquis à proposer : noms des membres d'énumération, des accès C++ et des clés d'aide.
