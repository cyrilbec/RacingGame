# Contrat — publication native et banc C++

Lu par les prompts 05 et 06. Scripts PowerShell 5.1 dans `tools/native/`, lancés depuis la racine. Sorties dans `artifacts/native/` (hors git).

## Outillage : `tools/native/find-msvc.ps1`

- `vswhere.exe` (`${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe`), `-latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`.
- Rend (sortie standard, une ligne) le chemin de `VC\Auxiliary\Build\vcvars64.bat`. Absent : code 1 et le message « Installer Visual Studio 2022 ou Build Tools 2022 avec la charge « Développement Desktop en C++ ». »

## Publication : `tools/native/publish-host.ps1`

- `RacingGame.Host.Native.csproj` gagne `<PublishAot>true</PublishAot>`, `<NativeLib>Shared</NativeLib>`, `<IlcInstructionSet>native</IlcInstructionSet>`, `<RuntimeIdentifier>win-x64</RuntimeIdentifier>` (ce dernier seulement si la build headless reste inchangée ; sinon, passé en ligne de commande).
- `dotnet publish src/RacingGame.Host.Native -c Release -r win-x64 -o artifacts/native/bin`, dans un environnement où `vcvars64.bat` a été appliqué (`cmd /c "call <vcvars> && dotnet publish …"`).
- Copie dans `artifacts/native/bin` les DLL FMOD que charge `FmodCoreAudioBackend` (chemins tirés de son résolveur, `src/RacingGame.Audio.Fmod/FmodCoreAudioBackend.cs` ~l.53 et ~l.353).
- Contrôle : `dumpbin /exports` sur `RacingGame.Host.Native.dll` liste exactement les 13 exports de [contrat-api-c.md](contrat-api-c.md) ; un manque ou un surplus fait échouer le script.
- Tout avertissement IL ou AOT (`IL2xxx`, `IL3xxx`) fait échouer la publication (`WarningsAsErrors` existant).

## Banc : `tools/native/bench/rg_bench.cpp`, `tools/native/build-bench.ps1`, `tools/native/run-bench.ps1`

- Compilation : `cl /nologo /std:c++20 /EHsc /O2 /W4 /I src/RacingGame.Host.Native/include rg_bench.cpp user32.lib /Fe:artifacts/native/bin/rg_bench.exe` sous `vcvars64`. Aucune autre dépendance (ni CMake ni bibliothèque tierce).
- Chargement : `LoadLibraryW` de `RacingGame.Host.Native.dll` à côté de l'exécutable, `GetProcAddress` pour chaque export ; `rg_api_version() == RG_API_VERSION` et `rg_frame_view_size() == sizeof(rg_frame_view)`, sinon code 2.
- `rg_bench --diag --content <dossier> [--steps 20000]` : imprime `solver_hash=<16 hex>` (`rg_diag_solver_hash`, Porsche 992 Cup, Imola) ; code 0.
- `rg_bench --drive --content <dossier> [--vehicle porsche_992_gt3_cup] [--stage imola_2024] [--seconds 0]` :
  - fenêtre Win32 800 × 200 (`CreateWindowExW`, classe `rg_bench`), passée comme `window_handle` ; `engine = 1`, `audio = 1`, `focused = 1` ;
  - `is_key_down` : `GetAsyncKeyState` sur la touche Windows de la table ci-dessous ; `WM_KEYDOWN` sans répétition → `rg_host_notify_key` ; `WM_ACTIVATE` → `rg_host_set_focused` ;
  - boucle : messages (`PeekMessageW`), puis `rg_host_tick` avec le temps écoulé (`QueryPerformanceCounter`), environ 120 fois par seconde (`Sleep(1)` entre deux) ; événements vidés et imprimés ;
  - titre de la fenêtre mis à jour 4 fois par seconde : vitesse en km/h (champ de vitesse de `rg_frame_view`, nommé au compte rendu) et `tick` ;
  - fin : fenêtre fermée, ou `--seconds` écoulées (0 = sans limite) ; `rg_host_destroy` ; code 0. Toute erreur : `rg_last_error` imprimé, code 1.
- Table touche Windows → `RG_KEY_*` : `'A'`…`'Z'`, `'0'`…`'9'`, `VK_SPACE`, `VK_ESCAPE`, `VK_TAB`, `VK_BACK`, `VK_RETURN`, `VK_LEFT`, `VK_UP`, `VK_RIGHT`, `VK_DOWN`, `VK_SHIFT`, `VK_CONTROL`, `VK_MENU`, `VK_F1`…`VK_F12`, `VK_SUBTRACT` → `RG_KEY_KP_SUBTRACT`, `VK_ADD` → `RG_KEY_KP_ADD`. Fichier `tools/native/bench/rg_win_keys.h`, réutilisé par Unreal (prompt 08).
- `run-bench.ps1` : construit au besoin, lance le scénario headless « natif : empreinte du solveur » avec `RG_NATIVE_HASH_OUT=artifacts/native/expected-hash.txt`, puis `rg_bench --diag` ; imprime `empreinte JIT=<x> AOT=<y>` et rend 0 seulement si elles sont égales. `-Drive` lance ensuite `rg_bench --drive --seconds 30`.
