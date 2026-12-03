# Prompt 09 — Clavier et focus lus par l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : `WindowsKeyTable` (port fidèle de `tools/native/bench/rg_win_keys.h`), `KeyboardPoller`, branchement dans `GameHost.Tick` (fronts → `NotifyKeyPress`, Échap → `HandleEscape`, focus → `SetFocused`), composition par l'hôte des éléments clavier (libellés de `NativeKeys` déplacés dans `Host`) et du clavier par défaut (valeurs de `DefaultKeyboardKeys`), retrait de `KeyboardElements`, `DefaultKeyboard`, `IsKeyDown`, `EscapeKeyCode` de la surface de `HostOptions`.
  - Client Godot dans le même prompt (sinon il ne compile plus) : suppression de `Controls/DefaultKeyboardKeys.cs` et de sa ligne de `frontiere-acces.txt` ; `ControlsHost.cs` ne transmet plus ni touches ni focus (`_Input` ~91-95, `IsKeyDown` ~64, focus ~74-75, ~99-100) ; `ControlsScreen` s'ouvre par F1 (provisoire, retiré au prompt 20).
  - Hôte natif : `is_key_down`, `rg_host_notify_key`, `rg_host_set_focused` ignorés (sans effet, retirés au prompt 21).
  - Résultat attendu : en jeu, clavier et volant répondent comme avant, uniquement quand la fenêtre a le focus ; Échap met en pause.
- Fichiers de départ : `tools/native/bench/rg_win_keys.h`, `src/RacingGame.Host.Native/NativeKeys.cs` (~8-10), `src/RacingGame.Host/HostOptions.cs` (~55-97), `ControlsService.cs` (~189-212, ~287, ~474), `GameHost.Tick.cs`, `src/RacingGame.Client/Controls/ControlsHost.cs`, `Controls/DefaultKeyboardKeys.cs`.
- Ne pas modifier les fichiers de scénarios ni leurs valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=entrées|lien|natif|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client, `tools/verify_controls_ui.gd` une fois.
- Critère de sortie : « entrées : » verts ; essai clavier dans Godot décrit dans le compte rendu.
