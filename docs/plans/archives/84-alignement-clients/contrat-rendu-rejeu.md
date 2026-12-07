# Contrat — rendu d'un rejeu en images dans Godot

Lu par le prompt 07.

- Même tâche et même sortie que Unreal (`tools/unreal/render-replay.ps1`, `RacingReplayRenderer.cpp` ~80-117) : paramètres `-Replay` (obligatoire), `-Out` (défaut `captures/rejeu/<nom>-godot`), `-Fps` 1-240 (défaut 60), `-Duration`, `-Start`, `-Width`, `-Height` ; images `frame_%06d.png`, puis `video.mp4` par ffmpeg (`RACINGGAME_FFMPEG` ou PATH, libx264 crf 16 yuv420p), sinon PNG seuls. Pas de mode `pathtracer`.
- Script `tools/godot/render-replay.ps1`, qui lance la console Godot par défaut (`Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe`, ou `RACINGGAME_GODOT`) avec le Movie Maker : `--write-movie <out>/frame.png --fixed-fps <fps> --quit-after <round(duration × fps)> --resolution <w>x<h>`, puis les arguments utilisateur `-- --replay <fichier> --offline-step --replay-cams`. Renommer les images produites selon `frame_%06d.png` si leur nom diffère.
- `RacingGameRoot.cs` (~73-79) : `OfflineStep = OS.GetCmdlineUserArgs().Contains("--offline-step")` (aujourd'hui `false` en dur), sur le modèle de `--replay-cams`. L'hôte refuse `OfflineStep` sans rejeu (`GameHost.cs` ~141) : le client ne vérifie rien de plus.
- Doc : `docs/replay.md`, section « Rejeu dans le client », sous-section « Rendu en images » commune aux deux moteurs.
