# Prompt 01 — Réglage hôte, lanceur et branchement des deux clients

Modèle : Haiku, thinking medium (plomberie sur plusieurs fichiers, chaque point d'insertion donné).

Contrats à lire : [contrat-reglage.md](contrat-reglage.md).

- Objectif : le réglage existe de bout en bout (contrat, catalogue, en-tête C, page Graphismes du lanceur) et chaque client sait le lire ; aucun overlay encore.
- Test d'abord : dans `src/RacingGame.Physics.Headless/RenduReglagesScenarios.cs`, ajouter `public static void VerifyPerfOverlay()` : dans un dossier temporaire (même motif que `VerifyCatalog`, lignes ~17-36), pour Godot et Unreal, `OptionCatalog.Open(content)` ; le descripteur `render.set.perf_overlay` existe, groupe `render-image`, `Visible` vrai ; `HostSettings.Open(dir).RenderSetting(HostRenderSetting.PerfOverlay) == HostRenderSettingValues.Auto` sur un dossier neuf ; `Set("1")` puis relu `1` ; `Set("0")` relu `0`. L'enregistrer dans `Program.cs` juste après la ligne ~483 : `Run("rendu : performances graphiques masquées par défaut, réglables (render.set.perf_overlay)", RenduReglagesScenarios.VerifyPerfOverlay);`.
- Fichiers à modifier :
  - `src/RacingGame.Host.Contract/HostRenderData.cs` ligne ~31 : `PerfOverlay = 45 (42 pris par HeadlightShadows sur main)` après `GrassVariation = 41`.
  - `src/RacingGame.Host/Options/RenderSettingTable.cs` lignes ~53-58 (tableau épars) : `(HostRenderSetting.PerfOverlay, new(Image, "Performances graphiques", Levels("Masquées", "Affichées")))`.
  - En-tête : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write` (commiter `rg_frame_view.h` régénéré).
  - Godot `src/clients/RacingGame.Client.Godot/Assembly/RenderSettingsApply.cs` : dans le `switch` de `Apply` (ligne ~89, près de `GrassVariation`) `case HostRenderSetting.PerfOverlay: break; // lu par PerfOverlay à la création (RacingGameRoot)` ; propriété `internal static bool PerfOverlay => Value(HostRenderSetting.PerfOverlay) == 1;` à côté de `SoftFade` (ligne ~41).
  - Unreal `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRenderSettings.cpp` : table des noms ligne ~82 `{ RG_HOST_RENDER_SETTING_PERF_OVERLAY, TEXT("PERF_OVERLAY") },` ; `switch` ligne ~125 `case RG_HOST_RENDER_SETTING_PERF_OVERLAY: break;   // lu par ARacingHud::DrawHUD`.
  - Unreal `RacingHostSubsystem.cpp` ligne ~633 : ajouter `(int32)RG_HOST_RENDER_SETTING_PERF_OVERLAY` à la liste des rangs lus après `GRASS_VARIATION`.
- Rien à changer dans le lanceur : la page Graphismes affiche `render-image` (`MainWindow.axaml.cs` ligne ~104).
- Scénarios d'itération : `RG_ONLY="performances graphiques|rendu : catalogue|réglages traités par les deux clients|en-tête à jour"` ; `dotnet build src/RacingGame.Launcher`.
- Critère de sortie : les quatre scénarios passent (le nouveau échouait avant le code), le lanceur et le client Godot compilent (`dotnet build src/clients/RacingGame.Client.Godot`).
