# Outillage natif

Depuis la racine du depot, PowerShell 5.1. Sorties dans `artifacts/native/` (hors git).

Prerequis : Visual Studio 2022+ ou Build Tools avec "Developpement Desktop en C++" (`find-msvc.ps1` localise `vcvars64.bat`), SDK .NET, DLL FMOD dans `fmod/`.

- `publish-host.ps1` : publie `RacingGame.Host.Native` en NativeAOT dans `artifacts/native/bin` et controle les 17 exports `rg_*`, puis copie `fmod.dll` et `fmodstudio.dll` (depuis `fmod/`) a cote ; echec si l'une manque.
- `build-bench.ps1` : compile `bench/rg_bench.cpp` en `rg_bench.exe` (`cl`, aucune autre dependance).
- `run-bench.ps1` : compare l'empreinte du solveur JIT (headless) et AOT (`rg_bench --diag`) ; code 0 si egales.
- `rg_bench --drive --content content [--seconds N]` : fenetre Win32, vitesse dans le titre, Echap ferme.
- `bench/rg_win_keys.h` : table `RG_KEY_*` vers code de balayage (position de la touche sur un clavier QWERTY, extension `0xE000`), traduite en code virtuel par la disposition active ; reutilisee par Unreal.

Essai materiel : `./tools/native/run-bench.ps1 -Drive`, volant Moza branche, profil regle dans Godot. Verifier : retour de force, son du moteur, vitesse dans le titre, Echap ferme la fenetre.

