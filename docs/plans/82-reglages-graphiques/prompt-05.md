# Prompt 05 — Unreal applique les réglages fins

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-unreal.md](contrat-unreal.md).

- Objectif : tout le contrat Unreal, collision et fondu des particules du plan 81 et plafonds hérités compris (les réglages appliqués par l'hôte sont au prompt 06). Ne pas modifier `RenduReglagesScenarios.cs` ni ses attentes ; une attente fausse = `Bloqué (échec : …)`.
- Fichiers de départ (dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`) :
  - nouveaux `RacingRenderSettings.h`, `RacingRenderSettings.cpp` (première inclusion `RacingGameStrict.h`, garde-fou G6) et `Tests/RenderSettingsTest.cpp` ;
  - `RacingRenderQuality.h` (`EEffect` supprimé) et `.cpp` (`ApplyQuality` ~63-126 : `FrameGen` ~76-77, `ApplySettings(Env)` en dernier ; `GrassDensity` ~55 × `Percent`) ;
  - remplacement des `RacingRender::Fx*` par `RG_HOST_RENDER_EFFECT_*` : `RacingEnvironment.cpp` (~277-291), `RacingVegetation.cpp` (~26-27), `RacingRenderQuality.cpp` ;
  - `RacingHostApi.h`/`.cpp` (`RenderEffects`, ~65 et ~108) : pointeur `RenderSetting` résolu sur `rg_host_render_setting` ;
  - `RacingHostSubsystem.cpp` (~441-445) : lecture de chaque rang (`RG_HOST_RENDER_SETTING_*`) par `SetSetting`, avant `ApplyQuality`.
  - particules (état du plan 81, noms dans les acquis de son index) : alimentation de `NS_RgParticles` (`RacingTireEmissions.cpp`, `RacingSpray.cpp`), générateur `tools/unreal/rg_particles.py` ;
  - `src/clients/RacingGame.Client.Unreal/README.md` : paragraphe « Effets graphiques » (~50) complété par les réglages fins et la priorité de la génération d'images.
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Unreal|frontière : champs consommés|garde-fous` ; `tools/unreal/check-boundary.ps1` puis `tools/unreal/build.ps1` ; test d'automatisation `RacingGame.Render.Settings` par le moyen que donnent `tools/unreal/` et `./tools/verify-quick.ps1 -Client unreal` (Unreal absent : le signaler, sans échec).
- Critère de sortie : « rendu : réglages traités par les deux clients » vert si le prompt 04 est fait (sinon seules des lignes Godot restent) ; build Unreal et G6 verts ; test d'automatisation vert ou non lancé et signalé.
