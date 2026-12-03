# Contrat — lien jeu ↔ launcher et pause

Lu par les prompts 02, 04, 08, 13, 19, 21, 22. Fichiers : `src/RacingGame.Host/Link/*.cs`, `src/RacingGame.Controls.DirectInput/WindowFocus.cs`. Écrit une fois dans `Host` : Godot (C#) et Unreal (DLL) l'utilisent sans code propre.

## Tube

- Serveur : le launcher, un tube par partie, `NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous)`, nom `RacingGame.Link.<pid du launcher>.<compteur>`, créé avant `Process.Start`.
- Client : l'hôte du jeu, `NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous)`, connexion dans `GameHost.Start` (délai 5 s). Échec ou `HostOptions.LinkName` nul : **mode autonome**, journal `Warning` si un nom était donné.
- Messages : UTF-8, un objet JSON par ligne (`\n`), contexte JSON source-generated de `Host`, champ `type` en tête.

| Sens | `type` | Champs |
|---|---|---|
| jeu → launcher | `hello` | `version` (1), `engine` (`godot`, `unreal`), `pid` |
| launcher → jeu | `welcome` | `version` (1), `pid` |
| jeu → launcher | `paused` | `page` (`session` ou `ffb`) |
| jeu → launcher | `resumed` | — |
| jeu → launcher | `ended` | `reason` (`quit`) |
| launcher → jeu | `resume`, `restart`, `quit` | — |

Version différente → lien fermé, mode autonome, journal `Warning`.

## Types

```csharp
namespace RacingGame.Host;
public enum HostPauseState : byte { Running = 0, PausedStandalone = 1, PausedInLauncher = 2 }
public sealed class LauncherLink : IDisposable          // côté launcher
{   public static LauncherLink Create(HostEngine engine);   // nom unique, serveur en attente
    public string Name { get; }
    public bool IsConnected { get; }
    public int GamePid { get; }                              // 0 avant hello
    public bool TryRead(out LinkMessage message);            // thread de l'interface, sans blocage
    public void Send(LinkMessageType type);                  // resume, restart, quit
    public void AllowGameForeground(); }                     // WindowFocus.Allow(GamePid)
public enum LinkMessageType : byte { Hello, Welcome, Paused, Resumed, Ended, Resume, Restart, Quit }
public readonly record struct LinkMessage(LinkMessageType Type, string? Page, string? Reason, int Pid, int Version);
```

Côté jeu, `GameLink` est `internal` à `Host` (lecture sur une tâche de fond, messages remis au thread principal par file sans verrou, lus dans `GameHost.Tick` ; aucune allocation par `Tick` sans message).

## Premier plan (`WindowFocus`, `Controls.DirectInput`)

```csharp
public static class WindowFocus
{   public static bool Allow(int processId);        // AllowSetForegroundWindow
    public static bool BringToFront(nint window);    // ShowWindow(SW_RESTORE) si iconifiée, puis SetForegroundWindow
    public static bool IsForeground(nint window); }  // GetForegroundWindow() == window (logique de WindowsWheelPlatform ~19, mutualisée)
```

`LibraryImport` de `user32.dll` ; `Controls.DirectInput` reste dans `NativeCallers`. `Host` expose `HostWindow.Allow(int)` et `HostWindow.BringToFront(nint)` (façade publique sans type de `Controls.DirectInput`) pour le launcher.

## Pause dans l'hôte (`GameHost`)

- `HostOptions.LinkName` (`string?`, nouveau) ; `HostEventKind.QuitRequested = 4` (valeur ajoutée à `HostEvents.cs` ~38).
- `GameHost.PauseState` (`HostPauseState`) ; publié dans `FrameView` (champ `PauseState`, octet, procédure « Ajouter un champ à FrameView » du README de `Host`, en-tête `rg_frame_view.h` régénéré).
- Pause : `RealtimePhysicsLoop.SetPaused(true)` (~127) puis arrêt de la force (`StopForce`, chemin existant de `ForceFeedbackRuntime`), entrées tenues relâchées.
- Échap (code Godot 4194305, lu par l'hôte, contrat-entrees.md) et action `FfbSettings` :
  - lien connecté, `Running` : pause, `ReleaseOwnership()` du catalogue et des commandes, `WindowFocus.Allow(pid du launcher)`, envoi `paused` (`page` = `session` pour Échap, `ffb` pour `FfbSettings`), état `PausedInLauncher` ;
  - mode autonome : Échap bascule `Running` ↔ `PausedStandalone` ; Maj+Échap émet `HostEventKind.QuitRequested` ; `FfbSettings` ignorée (journal `Info`).
- `resume` reçu : `TryTakeOwnership()` (contrat-session.md), `Options.Reload()`, `Options.ApplyImmediate()`, profil de commandes relu, `WindowFocus.BringToFront(WindowHandle)`, `SetPaused(false)`, envoi `resumed`, état `Running`.
- `restart` : comme `resume`, puis nouvel essai par le chemin existant de l'action `Reset` (relevé au prompt 02). `quit` : `HostEventKind.QuitRequested`, puis `ended` à `Dispose`.
- Tube rompu en `PausedInLauncher` : état `PausedStandalone`, `TryTakeOwnership()` ; Échap reprend.
- Le client applique seulement : `QuitRequested` → fermeture du jeu ; `PauseState` → bandeau du HUD en `PausedStandalone` (« Pause — Échap : reprendre, Maj+Échap : quitter »).

## Scénarios (préfixe « lien : »)

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `protocole` | 08 | aller-retour JSON de chaque message ; ligne inconnue ignorée ; version 2 → lien fermé |
| `dialogue` | 08 | `LauncherLink` et `GameLink` dans le même processus : hello/welcome, `paused` puis `resume` dans l'ordre, `GamePid` = pid courant |
| `pause` | 08 | hôte headless (modèle `GameHostScenarios`) : pause → couple FFB nul et boucle en pause ; `resume` → `Running` ; 0 octet par `Tick` sans message |
| `verrou à la pause` | 08 | à `paused`, le verrou est libre ; après `resume`, tenu par le jeu ; valeur écrite par le launcher pendant la pause relue |
| `rupture` | 08 | launcher détruit en pause → `PausedStandalone`, verrou repris |
| `autonome` | 08 | sans lien : Échap bascule la pause, Maj+Échap → `QuitRequested` |
