# Prompt 05 — Unreal : clavier, souris, pause et sortie

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : fin de la section « Client Unreal » : le client transmet et affiche, il ne décide rien.
  - `RacingKeyboard.cpp` : table du prompt 03 (`rg_win_vk_at`, `rg_win_vk_from_key`) ; codes virtuels calculés une fois puis recalculés quand la disposition change (`WM_INPUTLANGCHANGE` ou comparaison de `GetKeyboardLayout(0)` une fois par seconde) ; aucune allocation par image.
  - Souris : dans `ARacingCarPawn::Tick`, à côté du clavier (~370-377), seulement si la fenêtre a le focus : entrées du contrat vers `URacingHostSubsystem::NotifyPointer`.
  - `TickHost` (~120-124) : `RG_EVENT_QUIT_REQUESTED` et `RG_EVENT_NOTICE` du contrat ; les autres événements restent journalisés.
  - `ARacingHud` : notice, bandeau de pause et décompte, d'après `pause_state` et `resume_countdown` de la dernière `rg_frame_view` (accesseur du sous-système).
  - Arrière-plan : le jeu doit continuer d'appeler `rg_host_tick` quand le launcher est devant (lecture de `resume`) ; si l'essai montre le contraire, couper `bThrottleCPUWhenNotForeground` (`DefaultEditorSettings.ini` ou `UEditorPerformanceSettings`) et le dire dans le compte rendu.
  - Résultat attendu : dans Unreal, mêmes touches physiques que Godot, Échap met en pause, la reprise passe par le décompte, Maj+Échap quitte, les réglages FFB au volant s'affichent.
  - Comportements touchés : lecture du clavier et du focus (`RacingCarPawn.cpp` ~132-150, ~370-377), boucle d'événements.
- Fichiers de départ : `src/RacingGame.Unreal/Source/RacingGame/RacingKeyboard.h` et `.cpp`, `RacingCarPawn.cpp` (~132-150, ~370-377), `RacingHostSubsystem.h` et `.cpp` (~106-140), `RacingHud.h` et `.cpp`, `tools/native/bench/rg_win_keys.h`.
- Scénarios d'itération : `./tools/unreal/build.ps1` ; fin de prompt : `./tools/unreal/test.ps1`.
- Porte d'essai (règle commune), clavier AZERTY, Moza R12, Porsche 911 GT3 Cup, Imola, dossier `%APPDATA%\RacingGame\unreal` supprimé avant l'essai, Godot fermé :
  - `UnrealEditor.exe "<racine>\src\RacingGame.Unreal\RacingGame.uproject" -game` : volant déjà lié et calibré (commandes copiées de Godot), couple présent ;
  - une action liée au clavier dans Godot répond à la même touche physique ;
  - bouton « Réglage FFB + » du volant : notice à l'écran ; Échap : bandeau de pause, couple nul ; Échap : décompte puis reprise ; Maj+Échap : sortie sans erreur ;
  - plein écran sans bordure, Alt+Entrée et F11 sans effet.
- Critère de sortie : build et tests Unreal verts, essai confirmé.
