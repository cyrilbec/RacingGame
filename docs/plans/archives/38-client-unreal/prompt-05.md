# Prompt 05 — Publication NativeAOT

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-banc.md](contrat-banc.md).

- Objectif : `tools/native/find-msvc.ps1` et `tools/native/publish-host.ps1` ; `RacingGame.Host.Native.dll` publiée en NativeAOT avec ses 13 exports.
- **D'abord** `./tools/native/find-msvc.ps1` (à écrire en premier). Échec : écrire tout de même les deux scripts et la configuration du `.csproj`, ne rien commiter et rendre `Bloqué (outillage : installer Visual Studio 2022 ou Build Tools 2022, charge « Développement Desktop en C++ », puis relancer le prompt 05)`. L'utilisateur l'installe à ce moment-là.
- Fichiers de départ :
  - `src/RacingGame.Host.Native/RacingGame.Host.Native.csproj` (prompt 01) ;
  - `src/RacingGame.Audio.Fmod/FmodCoreAudioBackend.cs` (résolveur de bibliothèque ~l.53 et ~l.353 : noms et dossier des DLL FMOD) ;
  - `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (règle sur les paquets ~l.80, règles AOT ~l.232-249) si une propriété ajoutée la contredit.
- Propriétés AOT : si `RuntimeIdentifier` dans le `.csproj` change la build du headless (sortie dans un sous-dossier `win-x64`), le passer seulement en ligne de commande. La build Debug du client Godot et la build Release du headless doivent rester identiques.
- Avertissements à la publication :
  - `Marshal.GetFunctionPointerForDelegate` (`src/RacingGame.Controls.DirectInput/DirectInputDevices.cs` ~l.39, ~l.192) signalé : le remplacer par une méthode `[UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]` et `&Methode`, sans changer le comportement ;
  - autre avertissement : `Bloqué (AOT : <code> <fichier>)` si sa correction demande plus qu'un changement local.
- Scénarios d'itération : après une correction de code, `./tools/rg-only-from-diff.ps1` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie :
  - `./tools/native/publish-host.ps1` rend 0 ;
  - `artifacts/native/bin` contient la DLL et les DLL FMOD ;
  - les 13 exports sont listés ;
  - taille de la DLL et durée de publication notées.
- Acquis à proposer : chemin de `vcvars64.bat` trouvé ; taille de la DLL ; corrections AOT faites (ou « aucune »).
