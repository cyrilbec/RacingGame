# Contrat — entrées transmises, pause, rejeu et caméra libre

Lu par les prompts 02, 07, 08, 09, 15. Règle : **le moteur transmet, l'hôte décide**. Un client ne connaît le sens d'aucune touche ni d'aucun geste de souris ; il les remet à l'hôte tels quels et affiche ce que l'hôte publie.

## Ce que le client transmet (seules entrées de la frontière)

| Entrée | Membre de `Host` | État |
|---|---|---|
| Poignée de fenêtre | `HostOptions.WindowHandle` (~62) | existe |
| Touche tenue | `HostOptions.IsKeyDown` (`Func<int, bool>`, ~98) | existe |
| Appui de touche | `GameHost.NotifyKeyPress(int code, long timestamp)` (`GameHost.cs` ~250) | existe |
| Focus de la fenêtre | `GameHost.SetFocused(bool)` (~252) | existe |
| Souris | `GameHost.NotifyPointer(HostPointerEvent kind, float x, float y)` | à créer (prompt 09) |

```csharp
public enum HostPointerEvent : byte { Move = 0, Wheel = 1, SecondaryDown = 2, SecondaryUp = 3, MiddleDown = 4, MiddleUp = 5 }
// Move : déplacement relatif en pixels (x, y) ; Wheel : y = crans (positif vers le haut) ; boutons : x, y ignorés
```

- Godot : un seul fichier transmet (`Controls/ControlsHost.cs`) : `_Input` → `GameHost.NotifyKeyPress` et `NotifyPointer`, focus → `GameHost.SetFocused`, `Input.IsPhysicalKeyPressed` dans `IsKeyDown`. Plus aucun appel direct à `ControlsService` pour les touches et le focus (~91-100). Les scripts de vérification continuent d'injecter par `Input.parse_input_event`.
- Hôte natif : `rg_host_notify_key`, `rg_host_set_focused`, `is_key_down` inchangés (API 1).

## Espace des codes (`HostKeys`, prompt 07)

- Les codes sont ceux de Godot 4 (`Key`), lus comme des **positions physiques** (`PhysicalKeycode` : nom de la touche sur un clavier QWERTY américain). C'est l'espace des profils (`DigitalBinding.Code`) et de `rg_keys.h` : aucune migration.
- `public static class HostKeys` (`src/RacingGame.Host/HostKeys.cs`) : constantes des 62 touches de `NativeKeys.cs` (~6-41, déplacées), plus `PageUp` 4194323, `PageDown` 4194324, `Home` 4194317, `End` 4194318 (valeurs de `Godot.Key`, à vérifier dans GodotSharp) ; `Escape` = 4194305 remplace `HostOptions.GodotEscapeKeyCode` (~56).
- L'hôte compose lui-même, en interne : éléments du clavier (libellés de `NativeKeys.Elements`, étendus aux touches que `ControlsHost.Keys` ~17-20 propose aujourd'hui) et clavier par défaut (valeurs de `Client/Controls/DefaultKeyboardKeys.cs` ~9-11, identiques à `NativeKeys.DefaultKeyboard` ~14-15).
- Membres retirés de la surface publique de `HostOptions` : `KeyboardElements` (~80), `DefaultKeyboard` (~96), `EscapeKeyCode` (~99), `GodotEscapeKeyCode`. `GameHost.Compose` (~28-44) et `NativeHost.Create` (~27-36) n'en passent plus. Fichiers supprimés : `Client/Controls/DefaultKeyboardKeys.cs` (et sa ligne de `frontiere-acces.txt`), `Host.Native/NativeKeys.cs`.

## Pause (prompt 08)

```csharp
public enum HostPauseState : byte { Running = 0, Paused = 1, Resuming = 2 }   // le plan 43 ajoute PausedInLauncher = 3
```

- **Un seul appelant de `RealtimePhysicsLoop.SetPaused`** (~127) : `PauseArbiter` (interne, `src/RacingGame.Host/PauseArbiter.cs`), qui met la boucle en pause tant qu'au moins une raison est levée.

| Raison | Levée par | Aujourd'hui |
|---|---|---|
| `Editing` | `ControlsService.BeginEditing` / `EndEditing` | `SetPaused` direct (~262, ~277) |
| `Replay` | `ReplayDirector` : pause de l'utilisateur ou fin du rejeu (`IsPaused` ~47) | `SetPaused(wanted)` à chaque image (~85) |
| `User` | Échap | n'existe pas |
| `Countdown` | décompte de reprise | n'existe pas |

- `GameHost.PauseState` : `Paused` si `User` ; `Resuming` si `Countdown` ; sinon `Running` (les raisons `Editing` et `Replay` ne changent pas cet état : elles ont leur propre affichage).
- Échap (`HostKeys.Escape`) est traité dans `GameHost.NotifyKeyPress` **avant** la remise à `ControlsService`, et ne lui est jamais remis (il reste non affectable : `ControlsService.cs` ~287, ~474) :
  - raison `Editing` levée (un écran d'édition est ouvert et consomme la touche) : ignoré par l'hôte ;
  - Maj tenue (`IsKeyDown(HostKeys.Shift)`) : événement `HostEventKind.QuitRequested = 4` (ajouté à `HostEvents.cs` ~38) ;
  - `Running` → `Paused` ; `Resuming` → `Paused` ;
  - `Paused` → rejeu en cours : `Running` ; conduite : `Resuming` pendant `ResumeCountdownSeconds` = 3 (constante de `Host`), puis `Running`.
- Le décompte avance avec le `deltaSeconds` de `GameHost.Tick`. Aucun appel au retour de force : la boucle en pause donne un couple nul (`TryReadSteeringTorque` faux, ~154-159) et le gain repart de zéro puis remonte en `GainRampSeconds` (`ForceFeedbackProcessor.Update` ~101-112, existant).
- `FrameView` (procédure « Ajouter un champ à FrameView » du README de `Host`, `rg_frame_view.h` régénéré par `--write-native-header`) : `PauseState` (octet), `ResumeCountdown` (`float`, secondes restantes, 0 hors `Resuming`).
- Le client applique seulement : `QuitRequested` → fermeture du jeu ; bandeau du HUD : `Paused` → « Pause — Échap : reprendre · Maj+Échap : quitter », `Resuming` → « Reprise dans N » (N = partie entière supérieure de `ResumeCountdown`). Bandeau de défaut (`MinimalHud.Fault.cs` ~8-38) : « Simulation arrêtée — Maj+Échap : quitter ».
- Jusqu'au prompt 21, `ControlsScreen` de Godot s'ouvre par F1 (provisoire) au lieu d'Échap (`RacingGameRoot._UnhandledKeyInput` ~232-240).

## Rejeu et caméra libre (prompt 09)

Les décisions passent du client à l'hôte (`src/RacingGame.Host/InputRouter.cs`, interne), à partir des entrées transmises.

| Entrée | Condition | Effet (chemin existant) |
|---|---|---|
| Espace | rejeu actif | `ReplayCommandKind.TogglePause` (fin du rejeu : `Restart`) |
| `PageUp` / `PageDown` | rejeu actif | `SpeedUp` / `SpeedDown` |
| Retour arrière | rejeu actif | `Restart` |
| W, S, A, D, E, Q tenues | caméra libre en vol | `FreeCameraCommand.FlyAxes` (avant, côté, vertical) |
| Maj, Alt tenues | caméra libre | `Fast`, `Slow` |
| Tab, `End`, `Home` | caméra libre | `ToggleMode`, `ToggleCarFrame`, `Reset` |
| bouton secondaire tenu + `Move` | caméra libre | regard (`Look`) |
| bouton du milieu tenu + `Move` | caméra libre, hors vol | panoramique (`Pan`) |
| `Wheel` | caméra libre | zoom ; Ctrl tenue : champ de vision ; pendant un regard en vol : vitesse de vol |

- Chemins conservés : `GameHost.ApplyReplay` (`GameHost.Commands.cs` ~53-62), `ApplyFreeCamera` (~19-40), `CameraRig` (`Frontend/Camera/CameraRig.cs`). Seule la lecture des entrées change de côté ; gains et sensibilités de `ChaseCamera.Free.cs` (~58-113) repris à l'identique.
- Client Godot : `Gameplay/ReplayController.cs` ne lit plus de touche (il garde son bandeau, corrigé : « Retour arrière : début ») ; `Gameplay/ChaseCamera.Free.cs` ne lit plus ni touche ni souris (il garde l'affichage et `DebugFreePresent` ~172). `HostCommands.SetFreeCamera` et `HostCommands.Replay` deviennent internes si plus aucun client ne les appelle (les scripts de vérification passent par les entrées injectées).

## Scénarios

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `frontière : clavier de l'hôte` | 07 | hôte créé sans élément de clavier : mêmes 62 éléments et même profil par défaut qu'avant (valeurs de « natif : touches ») ; `HostOptions` n'expose plus `KeyboardElements`, `DefaultKeyboard`, `EscapeKeyCode` (réflexion) |
| `pause : arbitre` | 08 | raisons `Editing`, `Replay`, `User` levées et baissées dans tous les ordres : boucle en pause tant qu'une raison reste ; en rejeu, Échap met en pause et `ReplayDirector` ne la lève pas |
| `pause : échap` | 08 | Échap bascule `Running` ↔ `Paused` ; Maj+Échap → `QuitRequested` ; Échap n'atteint jamais les liaisons |
| `pause : reprise` | 08 | conduite : `Paused` → `Resuming`, boucle en pause pendant 3 s de `Tick`, `ResumeCountdown` décroît, puis `Running` ; Échap pendant le décompte → `Paused` ; rejeu : reprise immédiate |
| `pause : couple` | 08 | couple nul en `Paused` et `Resuming` ; à la reprise le gain appliqué repart de 0 ; 0 octet par `Tick` |
| `frontière : rejeu` | 09 | rejeu headless : Espace → pause du rejeu ; `PageUp` → vitesse supérieure ; hors rejeu, Espace reste une touche de liaison |
| `frontière : caméra libre` | 09 | caméra libre active : W tenue → la pose avance ; Tab change de mode ; `SecondaryDown` + `Move` → orientation changée ; hors caméra libre, aucun effet |
