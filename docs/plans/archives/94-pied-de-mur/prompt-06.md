# Prompt 06 — Réglage « Pied de mur »

Modèle : Haiku, thinking medium

- Objectif et périmètre : réglage graphique commun `WallFoot` (rang 45 de `HostRenderSetting`), « Coupé » ou « Activé », Auto = activé à tous les préréglages, appliqué au lancement suivant. Coupé : aucune bande `WallFoot` ni `WallBase` visible dans les deux clients.
- Fichiers de départ : `src/RacingGame.Host.Contract/HostRenderData.cs` ~19-32 (suivre `GrassVariation`) ; `src/RacingGame.Host.Native/include/rg_frame_view.h` ~51 ; `src/RacingGame.Host/Options/RenderSettingTable.cs` ~53-57 ; Godot `Assembly/RenderSettingsApply.cs` et `Track/RoadRibbons.cs` ; Unreal `RacingRenderSettings.cpp` (~82, switch ~106-128), `RacingRibbons.cpp`, `Tests/RenderSettingsTest.cpp`.
- Unreal : `ParticleSoftFade` borne la boucle des réglages ; traiter le nouveau rang comme `GrassVariation`.
- Scénarios d'itération : `RG_ONLY="rendu : |options"`.
- Critère de sortie : garde-fou « rendu : réglages traités par les deux clients » vert, build des deux clients.
