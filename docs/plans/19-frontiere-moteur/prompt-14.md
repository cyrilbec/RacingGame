# Prompt 14 — Guide de portage et contrat des shaders

Modèle : Haiku, thinking medium

- Objectif et périmètre : écrire `docs/portage-moteur.md`, lié depuis `docs/ARCHITECTURE.md` (« Points d'extension », « Autre client ») et `README.md` (section documentation, si elle existe). Pas de code.
- Sections :
  1. **Ce qui se réutilise tel quel** : cœur, `RacingGame.Frontend`, `RacingGame.Host`, données (`vehicle.json`, `stage.json`, `terrain.bin`, `rubber.bin`, `water.bin`, rejeux, profils et réglages JSON).
  2. **Contrat de rendu** : un tableau par shader (`src/RacingGame.Client/Track/AcMultilayer.gdshader`, `RubberOverlay.gdshader`, `SkidMark.gdshader`, `TerrainSurface.gdshader`, `src/RacingGame.Client/Vehicle/TireDeformation.gdshader`, `WindscreenRain.gdshader`) et pour les shaders en ligne de `VehicleMirrors.cs`, `VehicleHarness.cs`, `VehicleDashboardDisplay.cs`. Colonnes : uniforme, type, unité, source (champ de `FrameView`/`HostBuffers`, donnée de package ou constante), rôle en quelques mots. Lire chaque fichier ; ne rien inventer : source inconnue = « à identifier ».
  2 bis. **Dégâts visuels** : pièces détachables et formes de déformation du GLB (noms dans `docs/degats.md`, section rendu), avec leur source dans `FrameView.Damage`. Un moteur doit retrouver ces noms à l'import.
  3. **Intégration Unreal (cible prévue)** : `RacingGame.Host` compilé en NativeAOT (`PublishAot`, `NativeLib=Shared`). API C exportée par `[UnmanagedCallersOnly]` : `rg_host_create(options)`, `rg_host_start`, `rg_host_tick(dt, FrameView*)`, `rg_host_send_action`, `rg_host_stop`. Appel par un `UGameInstanceSubsystem` C++. La DLL garde ses threads (simulation, FFB, DirectInput). Le HWND vient de `GameViewport->GetWindow()->GetNativeWindow()->GetOSWindowHandle()`. Préréglage `EngineAxes.Unreal` (cm). Données variables en pointeur + longueur, valables jusqu'au tick suivant. Shaders en Materials (déformation des pneus par World Position Offset), HUD en UMG. Audio : plugin FMOD Unreal piloté par les paramètres, ou FMOD .NET de la DLL (une seule instance FMOD par processus).
  4. **Unity** : même DLL par P/Invoke, préréglage `EngineAxes.Unity`.
  5. **Points ouverts** : publication NativeAOT et règle « aucun paquet NuGet » (le compilateur ILCompiler est un pack du SDK) ; DirectInput hébergé dans une DLL (à essayer) ; processus séparé avec mémoire partagée, `FrameView` comme format.
- Scénarios d'itération : aucun ; fin de prompt : `python -I tools/check_plans.py` et headless complet seulement si un fichier `.cs` a changé (aucun attendu).
- Critère de sortie : chaque uniforme des 6 shaders figure dans le tableau (grep `uniform` = nombre de lignes du tableau correspondant).
