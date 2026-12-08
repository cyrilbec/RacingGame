# Contrat — réglage « Performances graphiques »

Lu par les prompts 01, 02, 03. Un prompt peut ajouter, pas renommer.

- Contrat hôte : nouvelle valeur `HostRenderSetting.PerfOverlay = 45 (42 pris par HeadlightShadows sur main)` (`src/RacingGame.Host.Contract/HostRenderData.cs`, à la suite de `GrassVariation = 41`). Aucun nouveau membre d'interface : les clients lisent la valeur par `IHostRenderSettings.RenderSetting` (`rg_host_render_setting`), déjà exportée.
- Constante C générée : `RG_HOST_RENDER_SETTING_PERF_OVERLAY 45` dans `src/RacingGame.Host.Native/include/rg_frame_view.h`, par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write` (jamais à la main).
- Catalogue : identifiant `render.set.perf_overlay` (dérivé par `RenderSettingTable.OptionId`), groupe `render-image` (page Graphismes du lanceur), libellé « Performances graphiques », choix `0` « Masquées », `1` « Affichées ». Le catalogue ajoute de lui-même `auto` « Préréglage ».
- Valeurs lues par le client : `1` → overlay affiché ; `0` ou `Auto` (`-1`) → rien n'est créé, aucune mesure activée. Défaut d'un `render-settings.json` neuf : `Auto`, donc masqué.
- Application : `OptionApply.NextStart` (comme tous les `render.set.*`) ; pas de raccourci en jeu.
- Pas d'entrée dans `RenderSettingTable.AppliedByHost` ni dans `RenderSettingTable.Effective` : le réglage est traité par les deux clients.
