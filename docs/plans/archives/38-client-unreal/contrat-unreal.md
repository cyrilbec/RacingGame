# Contrat — projet Unreal

Lu par les prompts 07, 08, 09. Le dépôt ne garde que du texte ; tout contenu binaire est produit par outil et ignoré par git.

## Moteur : `tools/unreal/find-unreal.ps1`

- `$env:RACINGGAME_UNREAL` s'il est défini, sinon le plus récent `C:\Program Files\Epic Games\UE_5.*` (tri par version). Doit contenir `Engine\Binaries\Win64\UnrealEditor-Cmd.exe` et `Engine\Build\BatchFiles\Build.bat`.
- Rend le dossier racine du moteur (une ligne). Absent : code 1 et le message « Installer Unreal Engine 5 (Epic Games Launcher) ou définir RACINGGAME_UNREAL. » Version minimale : 5.5.

## Arborescence `src/RacingGame.Unreal/`

- `RacingGame.uproject` : module `RacingGame` (Runtime, Default) ; greffons activés : `PythonScriptPlugin`, `EditorScriptingUtilities`, `Interchange`, `GLTFImporter` s'il existe dans la version installée.
- `Source/RacingGame.Target.cs`, `Source/RacingGameEditor.Target.cs`, `Source/RacingGame/RacingGame.Build.cs` (chemin d'inclusion `../../../RacingGame.Host.Native/include` et `../../../../tools/native/bench` ; aucune bibliothèque liée : la DLL est chargée à l'exécution).
- `Config/DefaultEngine.ini` : `GameDefaultMap` et `EditorStartupMap` = `/Game/Maps/Imola`, `GlobalDefaultGameMode=/Script/RacingGame.RacingGameMode`.
- `Config/DefaultGame.ini`, section `[/Script/RacingGame.RacingHostSettings]` : `HostDll=../../artifacts/native/bin/RacingGame.Host.Native.dll`, `ContentRoot=../RacingGame.Client`, `VehicleId=porsche_992_gt3_cup`, `StageId=imola_2024` (chemins relatifs au dossier du `.uproject`).
- `.gitignore` local : `Binaries/`, `Intermediate/`, `Saved/`, `DerivedDataCache/`, `Content/`, `*.sln`, `.vs/`.

## Import : `tools/unreal/import-content.ps1` et `tools/unreal/import_content.py`

- `UnrealEditor-Cmd.exe <uproject> -run=pythonscript -script="<chemin absolu de import_content.py> <arguments>" -unattended -nosplash -nullrhi`, code de retour transmis.
- Piste : GLB désigné par `visual` dans `src/RacingGame.Client/stages/<stage>/stage.json`, importé (Interchange) sous `/Game/Imported/Stages/<stage>/`, puis carte `/Game/Maps/<Stage>` (`Imola` pour `imola_2024`) qui contient les acteurs de la piste, une `DirectionalLight`, `SkyAtmosphere`, `SkyLight` (capture réelle), `ExponentialHeightFog`. Collision : maillages de la piste en « complex as simple » (le test d'alignement trace dessus).
- Voiture : GLB référencé par l'`ext_resource` `.glb` du `.tscn` de `visual.scene` dans `vehicle.json`, importé sous `/Game/Imported/Vehicles/<id>/`, puis manifeste `Content/Imported/Vehicles/<id>/nodes.json` : `{ "nodes": [ { "name", "parent" (nom ou null), "translation" [x,y,z], "rotation" [x,y,z,w], "scale" [x,y,z], "mesh" (chemin d'objet Unreal ou null) } ] }`, transformations locales dans le repère Unreal.
- Repère : un point glTF `(xg, yg, zg)` en mètres doit finir dans Unreal en `100 · (−zg, xg, yg)` cm, le repère où l'hôte publie avec `engine = 1`. Si l'import d'Interchange donne autre chose, le script applique la rotation ou l'échelle correctrice à la racine importée et l'écrit dans `Content/Imported/import-report.json` (`"stageRootTransform"`, `"vehicleRootTransform"`).

## Classes C++ (`Source/RacingGame/`)

| Classe | Rôle |
|---|---|
| `URacingHostSettings` (`UDeveloperSettings`, `Config=Game`) | les clés de `DefaultGame.ini` |
| `FRacingHostApi` | `LoadLibrary` et `GetProcAddress` des exports ; contrôle `rg_api_version`, `rg_frame_view_size` |
| `URacingHostSubsystem` (`UGameInstanceSubsystem`) | `CreateHost(void* Hwnd)`, `StartHost()`, `TickHost(float Dt)` → `const rg_frame_view&`, `GetSessionInfo()`, `NotifyKey`, `SetFocused`, `DestroyHost()` (aussi dans `Deinitialize`) ; journal hôte → `UE_LOG(LogRacingHost, …)` ; événements vidés à chaque tick et journalisés |
| `ARacingGameMode` | `StartPlay` : crée l'hôte avec le HWND de `GEngine->GameViewport->GetWindow()->GetNativeWindow()->GetOSWindowHandle()` (nul en `-nullrhi`), fait apparaître `ARacingCarPawn`, démarre l'hôte |
| `ARacingCarPawn` | construit la voiture depuis `nodes.json` (un `UStaticMeshComponent` par nœud maillé, hiérarchie conservée) ; chaque image : `TickHost`, pose de caisse, roues, caméra, touches |
| `ARacingHud` (`AHUD`) | `DrawText` : vitesse en km/h et `tick` |

- Touches : `RacingKeyboard` (`RacingKeyboard.cpp`) lit les touches de `rg_win_keys.h` par `GetAsyncKeyState` ; `URacingHostSubsystem` le passe en `is_key_down` (seulement avec fenêtre et focus) et `ARacingCarPawn` transmet chaque front montant par `NotifyKey`. Focus : `FSlateApplication::Get().OnApplicationActivationStateChanged()`.
- Champs de `rg_frame_view` utilisés (pose de caisse, roues, caméra, vitesse) : noms lus dans `rg_frame_view.h` et notés au compte rendu du prompt 09 ; repère déjà Unreal (cm), aucune conversion écrite à la main.

## Construction et tests : `tools/unreal/build.ps1`, `tools/unreal/test.ps1`

- `Build.bat RacingGameEditor Win64 Development -Project=<uproject> -WaitMutex`.
- Tests d'automatisation : `UnrealEditor-Cmd.exe <uproject> -ExecCmds="Automation RunTests RacingGame; Quit" -unattended -nullrhi -nosplash -log` ; le script rend 0 seulement si chaque test `RacingGame.*` est « Success » dans le journal.
- `RacingGame.Host.Lifecycle` (prompt 08) : hôte créé sans HWND, `audio = 0`, démarré, 240 ticks de 1/120 s, `tick` final > 0, détruit, aucune erreur.
- `RacingGame.Host.Alignment` (prompt 09) : carte Imola chargée, hôte sans entrée, 2 s ; pour chaque roue, trace verticale sous son centre : `|centre_z − rayon − impact_z| ≤ 10 cm`.
