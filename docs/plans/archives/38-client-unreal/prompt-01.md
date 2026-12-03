# Prompt 01 — Projet natif et composition

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-composition-native.md](contrat-composition-native.md).

- Objectif : créer `RacingGame.Host.Native` avec `NativeHostOptions`, `NativeHost` et `NativeKeys`, sans export ni publication native (prompts 02 et 05). Comportement de Godot inchangé.
- Fichiers de départ :
  - `src/RacingGame.Client/RacingGameRoot.cs` (`Prepare` ~l.69-100 : `HostOptions` du client Godot) ;
  - `src/RacingGame.Client/Controls/ControlsHost.cs` (`Keys` ~l.17, `_Ready` ~l.52-78, `_Input` ~l.91, `_Process` ~l.97) : à imiter, sans le modifier ;
  - `src/RacingGame.Host/ControlsService.cs` (`ControlsServiceOptions` l.16-27), `src/RacingGame.Host/HostOptions.cs`, `src/RacingGame.Host/HostContent.cs` (`DirectoryHostContent` ~l.55) ;
  - `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (`Graph` ~l.15-31, `NativeCallers` ~l.34, règles AOT ~l.232-249) ;
  - `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (~l.62-70 : `GameHostScenarios.FindClientRoot`, hôte de test) ;
  - `tools/rg-only-map.txt` (règles par motif ; la première qui correspond gagne).
- Valeurs `NativeKeys` : vérifier chaque code sur la page Godot 4 « @GlobalScope », énumération `Key`. Écart : corriger le contrat et le code, et le signaler au compte rendu.
- `InternalsVisibleTo("RacingGame.Physics.Headless")` dans le nouveau projet (seule cible permise).
- `tools/rg-only-map.txt` : `src/RacingGame.Host.Native/**` → `natif :|architecture`, placé avant `**/*.csproj` s'il le faut pour que le code C# donne ce fragment.
- Scénarios à écrire (`src/RacingGame.Physics.Headless/NativeHostScenarios.cs`, enregistrés comme les autres scénarios `Frontiere*`) :
  - « natif : composition » :
    - `NativeHost.Create` avec Porsche 992 Cup (`porsche_992_gt3_cup`), Imola (`imola_2024`), contenu `FindClientRoot()`, dossier utilisateur temporaire et `Audio = false` ;
    - `Start`, puis 240 `Tick(1/120)` séparés de 8 ms : `FrameView.Tick` final > 0 ;
    - `Dispose` deux fois sans exception ;
    - `VehicleId = "inconnu"` lève une exception et ne laisse aucun thread (le nombre de threads du processus revient à sa valeur ±1 en 2 s) ;
  - « natif : touches » : 62 éléments clavier (26 lettres, 10 chiffres, F1–F12, Space, Escape, Tab, Backspace, Enter, quatre flèches, Shift, Ctrl, Alt, KpAdd, KpSubtract), codes de la table ; `DefaultKeyboard` égal, champ par champ, aux codes de `DefaultKeyboardKeys.Keys` (Left, Right, Up, Down, Space, R, C, F7, F8, I, V, KpAdd, KpSubtract, F9, F10).
- Scénarios d'itération : `RG_ONLY="natif :|architecture"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : les deux scénarios et « architecture » passent ; aucun fichier de `src/RacingGame.Client` modifié (hors `.sln` si la solution y vit) ; empreintes inchangées.
- Acquis à proposer : noms des scénarios ; nombre d'éléments clavier ; emplacement de la `.sln` modifiée.
