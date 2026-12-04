# Contrat — lien jeu ↔ launcher, pause et options à distance

Lu par les prompts 01 à 07. Préalable : plan 25 fusionné (`IOptionCatalog`, `GameHost.Options`, `EngineSession`, `HostPauseState`, `PauseArbiter`, décompte de reprise, `FfbTuner`). Fichiers : `src/RacingGame.Host/Link/*.cs`, `Session/EngineSession.cs`, `src/RacingGame.Controls.DirectInput/WindowFocus.cs`. Écrit une fois dans `Host` : Godot (C#) et Unreal (DLL, plan 44) l'utilisent sans code propre.

## Principe

Le jeu reste seul propriétaire de ses réglages et de son volant pendant la pause (verrou jamais passé, plan 25). Le launcher passe devant et **télécommande** : il affiche l'état que le jeu lui envoie et lui demande « régler telle option » ; le jeu l'applique par son propre catalogue (`GameHost.Options.Set`), donc par le chemin des touches cockpit. Liaisons, profils, calibration et test d'effet restent hors partie.

## Tube

- Serveur : `EngineSession` (launcher), un tube par partie, `NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous)`, nom `RacingGame.Link.<pid du launcher>.<compteur>`, créé avant le démarrage du processus.
- Client : l'hôte du jeu, `NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous)`, connexion dans `GameHost.Start` (délai 5 s). Échec ou `HostOptions.LinkName` nul : **mode autonome** (comportement du plan 25), journal `Warning` si un nom était donné.
- Messages : UTF-8, un objet JSON par ligne (`\n`), contexte JSON source-generated de `Host`, champ `type` en tête. Lecture sur une tâche de fond, messages remis au thread principal par une file sans verrou, lus dans `GameHost.Tick` (jeu) et `EngineSession.Update` (launcher) ; aucune allocation par `Tick` sans message.

| Sens | `type` | Champs |
|---|---|---|
| jeu → launcher | `hello` | `version` (1), `engine` (`godot`, `unreal`), `pid`, `window` (poignée de la fenêtre du jeu, `HostOptions.WindowHandle`, 0 sans fenêtre) |
| launcher → jeu | `welcome` | `version` (1), `pid`, `window` (poignée de la fenêtre du launcher, `EngineSession.WindowHandle`, 0 sans fenêtre) |
| jeu → launcher | `state` | `revision`, `options` : liste de `{ id, n, c, v, e, choices }` (valeur numérique, choix, visible, actif, choix `{ id, label }` pour un `Choice`) |
| launcher → jeu | `set` | `seq`, `id`, `n`, `c` |
| jeu → launcher | `setResult` | `seq`, `status` (`OptionSetStatus`) |
| jeu → launcher | `paused` | `page` (`session` ou `ffb`) |
| jeu → launcher | `resumed` | — |
| jeu → launcher | `ended` | `reason` (`quit`) |
| launcher → jeu | `resume`, `restart`, `quit` | — |

- Version différente → lien fermé, mode autonome, journal `Warning`. Ligne inconnue ignorée.
- `state` : envoyé après `welcome`, après chaque `set` traité, et chaque fois que `GameHost.Options.Revision` a changé (réglage au volant, touche cockpit) ; instantané complet de toutes les options.

## Types (`namespace RacingGame.Host`)

```csharp
// publics
public enum HostPauseState : byte { Running = 0, Paused = 1, Resuming = 2, PausedInLauncher = 3 }   // valeur 3 ajoutée
public enum EngineSessionState : byte { Ready = 0, Running = 1, Paused = 2 }                          // valeur 2 ajoutée
// HostOptions.LinkName (string?, nouveau)
// EngineLaunch.Build(EngineLaunchSettings s, string sessionPath, string linkName)  : surcharge, remplace aussi {link}
public sealed partial class EngineSession
{   public bool IsLinked { get; }
    public IOptionCatalog Options { get; }   // Ready : data.Options ; lié : catalogue à distance
    public string? PausedPage { get; }       // "session" ou "ffb" quand State == Paused
    public nint WindowHandle { get; set; }   // posée par la fenêtre du launcher (poignée de plateforme), envoyée dans welcome
    public void Resume(); public void Restart(); public void Quit(); public void NewSession(); }
// internes (scénarios par InternalsVisibleTo vers Physics.Headless)
internal sealed class LauncherLink : IDisposable   // serveur : Create, Name, IsConnected, GamePid, GameWindow, TryRead, Send
internal sealed class GameLink : IDisposable       // client : LauncherWindow
internal sealed class RemoteOptionCatalog : IOptionCatalog
```

- `RemoteOptionCatalog` : `Descriptors` et `Groups` = table statique du catalogue (même assembly) ; `GetState` = dernier `state` reçu ; `Set` envoie `set` et rend `Pending` avec la valeur demandée ; `Revision` + 1 à chaque `state` ; `IsReadOnly` faux tant que le lien est connecté.
- `EngineSession.Options` : partie lancée hors launcher ou lien rompu → `data.Options` en lecture seule (verrou tenu).
- Le launcher n'utilise que `EngineSession` : aucun type du lien dans `src/RacingGame.Launcher`.

## Premier plan (`WindowFocus`, `Controls.DirectInput`)

```csharp
public static class WindowFocus
{   public static bool BringToFront(nint window);    // ShowWindowAsync(SW_RESTORE) si iconifiée, puis SetForegroundWindow ; poignée nulle : false
    public static bool IsForeground(nint window); }  // logique de WindowsWheelPlatform (~19), mutualisée
```

**Passage direct** (variante retenue à l'essai du prompt 01) : le processus qui tient le premier plan y met lui-même la fenêtre de l'autre, dans l'appel qui traite l'entrée, avant d'envoyer son message. Jamais `AllowSetForegroundWindow` suivi d'une activation par l'autre processus : Windows retire la permission à l'entrée suivante (relâchement d'Échap), et le premier Échap échoue. Ni `Topmost`, ni `Activate()`, ni `AttachThreadInput`, ni réduction de fenêtre.

`LibraryImport` de `user32.dll` ; `Controls.DirectInput` reste dans `NativeCallers`. Appelé par `Host` seulement (jeu : `GameHost` ; launcher : `EngineSession`).

## Pause liée (`GameHost`)

- Échap, lien connecté, `Running` : raison `User` levée (`PauseArbiter`), `WindowFocus.BringToFront(fenêtre du launcher)`, envoi `paused` (`page` = `session`), état `PausedInLauncher`.
- Action `FfbSettings`, lien connecté : même chose avec `page` = `ffb`, au lieu de la notice du plan 25. Les actions de réglage au volant restent des notices.
- `resume` reçu, ou Échap dans la fenêtre du jeu en `PausedInLauncher` : envoi `resumed` (le launcher a déjà remis le jeu devant, aucun appel de premier plan ici), puis reprise du plan 25 (`Resuming` pendant `ResumeCountdownSeconds`, puis `Running`).
- `restart` : `_loop.QueueReset()` (chemin de `HostAction.ResetAttempt`, `GameHost.cs` ~237), puis comme `resume`.
- `quit` : `HostEventKind.QuitRequested` ; `ended` envoyé dans `Dispose`.
- Tube rompu en `PausedInLauncher` : état `Paused` (autonome) ; Échap reprend.
- Client : rien de plus que le plan 25, sauf le bandeau en `PausedInLauncher` : « Pause — réglages dans le launcher ».

## Côté launcher (`EngineSession`, puis la fenêtre)

- `Launch` : crée le `LauncherLink`, passe son nom dans `{link}` (Godot : `--link {link}` après `--`, ajouté aux arguments par défaut).
- `paused` reçu : `State` = `Paused`, `PausedPage` renseigné. La fenêtre (launcher) : `WindowState.FullScreen` dès que `State` = `Running` (au lancement, avant que la fenêtre du jeu n'apparaisse), laissée telle quelle derrière le jeu ; en `Paused`, elle n'affiche que la page demandée (le jeu l'a déjà mise devant) ; boutons « Reprendre », « Recommencer », « Nouvelle partie », « Quitter le jeu ».
- `Resume()` / `Restart()` : `WindowFocus.BringToFront(GameWindow)`, puis envoi `resume` / `restart`. `resumed` reçu : `State` = `Running` ; la fenêtre ne change pas. `Ready` : la fenêtre reprend son état d'avant le lancement.
- `Quit()` : envoi `quit` ; sortie du processus (ou 10 s écoulées) → `Ready`, `data.Reload()`. `NewSession()` : `Quit()`, puis `Launch()` dès `Ready`, avec la requête courante.
- En pause : pages Partie et Retour de force sur `EngineSession.Options` (mention selon `Apply` : rien, « au prochain essai », « au prochain départ », « au prochain lancement ») ; page Commandes en lecture seule ; test d'effet et sortie FFB inactifs.

## Scénarios (préfixe « lien : »)

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `protocole` | 03 | aller-retour JSON de chaque message ; ligne inconnue ignorée ; version 2 → lien fermé |
| `dialogue` | 03 | `LauncherLink` et `GameLink` dans le même processus : `hello`/`welcome`, `GamePid` = pid courant, `GameWindow` et `LauncherWindow` = poignées données de chaque côté |
| `options à distance` | 03 | hôte headless lié : `state` reçu = états de `GameHost.Options` ; `Set("ffb.gain", 40)` distant → `Pending`, puis gain du profil 40 et nouvel instantané ; id inconnu → `setResult` `Rejected` ; réglage au volant dans le jeu → nouvel instantané |
| `pause` | 04 | Échap lié → `PausedInLauncher`, `paused` (`session`) reçu, couple nul ; `FfbSettings` → `ffb` ; `resume` → `resumed`, `Resuming`, puis `Running` ; 0 octet par `Tick` sans message |
| `recommencer et quitter` | 04 | `restart` → essai suivant puis reprise ; `quit` → `QuitRequested`, `ended` reçu à `Dispose` |
| `rupture` | 04 | launcher détruit en `PausedInLauncher` → `Paused` ; Échap reprend |
| `autonome` | 04 | sans lien : comportement du plan 25 inchangé (« pause : » verts, `FfbSettings` → notice) |
| `session liée` | 05 | `EngineSession` à démarreur simulé qui ouvre un `GameLink` : `paused` → `Paused` et `PausedPage` ; `Options` à distance ; `Resume()` → `resume` reçu par le jeu ; lien rompu → `Options` locales en lecture seule ; sortie → `Ready` |
