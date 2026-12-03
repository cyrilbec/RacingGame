# Contrat — composition native

Lu par les prompts 01 et 02. Le projet `RacingGame.Host.Native` compose l'hôte comme le client Godot (`RacingGameRoot.Prepare`, `ControlsHost._Ready`), sans Godot.

## Projet `src/RacingGame.Host.Native/RacingGame.Host.Native.csproj`

- SDK `Microsoft.NET.Sdk`, `OutputType` Library, `AllowUnsafeBlocks` vrai, `IsAotCompatible` et la chaîne `WarningsAsErrors` exacte des autres projets (copier celle de `RacingGame.Host.csproj`).
- Références : `RacingGame.Host`, `RacingGame.Audio.Fmod`, `RacingGame.Controls`, `RacingGame.Controls.DirectInput`. Aucun paquet.
- Ajouté à la solution (`dotnet sln` sur la `.sln` de `src/RacingGame.Client`, comme les autres projets), au dictionnaire `Graph` de `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (~l.15-31), référencé par `RacingGame.Physics.Headless.csproj`, et à la table « Modules » de `docs/ARCHITECTURE.md` (ligne : « Racine de composition native : DLL NativeAOT et API C pour un client non .NET (Unreal). »).
- Règle ajoutée à `docs/ARCHITECTURE.md`, section « Frontière client » : « `RacingGame.Host.Native` compose comme un client ; aucun client ne le référence. »

## `NativeHostOptions` (C#, `internal sealed record`, fichier `NativeHostOptions.cs`)

| Champ | Type | Défaut |
|---|---|---|
| `ContentRoot` | `string` | requis : dossier qui contient `vehicles/`, `stages/`, `surfaces/` |
| `UserDataDirectory` | `string?` | `null` → `Path.Combine(Environment.GetFolderPath(SpecialFolder.ApplicationData), "Godot", "app_userdata", "RacingGame")` |
| `VehicleId`, `StageId` | `string` | requis |
| `ReplayPath` | `string?` | `null` |
| `WindowHandle` | `nint` | 0 |
| `Engine` | `HostEngine` | `Unreal` |
| `Audio` | `bool` | vrai (FMOD) |
| `Focused` | `bool` | vrai |
| `IsKeyDown` | `Func<int, bool>?` | `null` → aucune touche tenue |
| `Log` | `Action<HostLogLevel, string>?` | `null` |

## `NativeHost` (C#, `internal sealed class`, `IDisposable`, fichier `NativeHost.cs`)

- `static NativeHost Create(NativeHostOptions o)` :
  1. `ControlsService controls = new(new ControlsServiceOptions { UserDataDirectory = dir, WindowHandle = o.WindowHandle, KeyboardElements = NativeKeys.Elements, DefaultKeyboard = NativeKeys.DefaultKeyboard, IsKeyDown = o.IsKeyDown ?? (_ => false), EscapeKeyCode = HostOptions.GodotEscapeKeyCode, Focused = o.Focused })` ;
  2. `GameHost.Create(new HostOptions { Content = new DirectoryHostContent(o.ContentRoot, dir, o.Engine), VehicleId, StageId, Controls = controls, AudioBackendContextFactory = o.Audio ? (c => new FmodCoreAudioBackend(c.Profile, c.Banks, c.Warn)) : null, ReplayPath, Log })`, puis `Compose()` ;
  3. en cas d'exception : `Dispose` de ce qui est créé, puis relancer.
- `GameHost Host`, `ControlsService Controls`.
- `void Start()` → `Host.Start()`.
- `void Tick(double dt, ref FrameView view)` : `Controls.Update(dt)`, puis `Host.Tick(dt, ref view)`. Aucune allocation.
- `void NotifyKey(int code)` → `Controls.NotifyKeyPress(code, Stopwatch.GetTimestamp())` ; `void SetFocused(bool f)` → `Controls.SetFocused(f)`.
- `Dispose()` : `Controls.Flush()`, `Host.Dispose()`, `Controls.Dispose()`, dans cet ordre, chacun une fois.

## `NativeKeys` (C#, `internal static`, fichier `NativeKeys.cs`)

Codes `Godot.Key` (Godot 4). `Elements` : un `InputElement` clavier par code de la table, nom = colonne « Nom » (même forme que `ControlsHost.Keys` ~l.17, à imiter). `DefaultKeyboard` : mêmes arguments, dans le même ordre, que `DefaultKeyboardKeys.Keys` (`src/RacingGame.Client/Controls/DefaultKeyboardKeys.cs` l.9-11).

| Nom | Code | Nom | Code |
|---|---|---|---|
| A … Z | 65 … 90 | 0 … 9 | 48 … 57 |
| Space | 32 | Escape | 4194305 |
| Tab | 4194306 | Backspace | 4194308 |
| Enter | 4194309 | Left | 4194319 |
| Up | 4194320 | Right | 4194321 |
| Down | 4194322 | Shift | 4194325 |
| Ctrl | 4194326 | Alt | 4194328 |
| F1 … F12 | 4194332 … 4194343 | KpSubtract | 4194435 |
| KpAdd | 4194437 | | |

Le prompt 01 vérifie chaque valeur sur la page de l'API Godot 4 « @GlobalScope », énumération `Key` (`KEY_SPECIAL` = 4194304). Une valeur fausse se corrige ici et dans le code, avec une ligne au compte rendu.
