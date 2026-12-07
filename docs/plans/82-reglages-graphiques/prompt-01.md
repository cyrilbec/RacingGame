# Prompt 01 — Contrat, magasin et API C des réglages fins

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Préalable : le plan 81 doit être fusionné dans `campagne/clients-68-72` (`git log --oneline campagne/clients-68-72 | Select-String "plan 81"`) ; sinon `Bloqué (attente : plan 81 non fusionné)`. Puis `git merge --no-edit campagne/clients-68-72` (conflit : `Bloqué`).
- Objectif : sections « Contrat », « Réglages », « Effets réservés à Godot », « Hôte » et « API C » du contrat ; `RenderSettingTable` ajoute `string OptionId(HostRenderSetting)` (`render.set.<snake>`). Catalogue et launcher : prompt 03.
- Fichiers de départ :
  - `src/RacingGame.Host.Contract/HostRenderData.cs` (`IHostRenderSettings`, ~19) ;
  - `src/RacingGame.Host/RenderSettingsFile.cs` (`DisabledEffects`, `HostJsonContext`) ; `src/RacingGame.Host/HostSettings.cs` (~98-134, modèle `SetRenderEffect`) ; nouveau `src/RacingGame.Host/Options/RenderSettingTable.cs` ;
  - `src/RacingGame.Host.Native/Exports.cs` (`RenderEffects`, ~238 : même forme ; rang hors `Enum.IsDefined` ou poignée invalide → -2) ; `src/RacingGame.Host.Native/include/rg_host.h` (~15 `RG_API_VERSION`, ~479) ;
  - `src/RacingGame.HeaderGenerator/NativeHeaderWriter.cs` (~43-62, ~103-109) : ajouter explicitement `HostRenderSetting` et `HostRenderEffect` aux `#define` générés, puis `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write` ;
  - exports : `tools/native/publish-host.ps1` (~15), `tools/reference_client/besoins.json` (~1111) et `rg_reference_client.py` (~206, le lire) ; `src/clients/RacingGame.Client.Probe/ProbeClient.cs` (`ReadSettings` ~99 : + somme des `RenderSetting`) ;
  - `RG_API_VERSION` 21 (plan 81) → 22, et `Exports.ApiVersionValue` (~13) ; sinon `Bloqué` : `rg_host.h`, `NativeHostScenarios.Api2.cs` (~594), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/Tests/RoadApiTest.cpp` (~13), ligne ajoutée au tableau de `src/RacingGame.Host/README.md` (« Historique des versions »).
- Scénarios : étendre `NativeHostScenarios.Api2.cs` (~513-544, `rg_host_render_effects`) : `rg_host_render_setting` rend -2 pour une poignée nulle et pour le rang 999, -1 sans fichier, 85 après `SetRenderSetting(ResolutionScale, 85)`. Nouveau `OptionsScenarios.ReglagesGraphiques` inscrit dans `Program.cs` (~342) : « options : réglages graphiques (magasin, préréglage, valeur périmée) » : `SetRenderSetting` 85 relu ; `Auto` retire la clé du JSON ; 33 écrit à la main dans `settings` relu `Auto` ; `SetRenderSetting(ResolutionScale, 33)` rend faux ; un nom inconnu dans `settings` est ignoré ; `Effective(ParticleDensity, Low, Auto)` 25, `Effective(EmitterCapacity, Ultra, Auto)` 200, `Effective(SprayRange, High, 40)` 40.
- Scénarios d'itération : `RG_ONLY=options : réglages graphiques|API C|native|frontière|garde-fous|client de référence`.
- Critère de sortie : builds sans `RG1003`, `RG1004`, `RG0004` ; scénarios ci-dessus et suite headless complète verts.
