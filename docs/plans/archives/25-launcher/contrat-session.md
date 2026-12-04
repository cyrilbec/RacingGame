# Contrat — dossiers, requête de session, verrou et lancement

Lu par les prompts 01, 03, 04, 06, 15, 18. Fichiers : `src/RacingGame.Host/Session/*.cs`. Noms existants : `HostContent.UserDataDirectory` (`HostContent.cs` ~17), `DirectoryHostContent(root, userDataDirectory, engine)` (~55), `HostEngine` (~7 : `Godot`, `Unreal`, `Unity`), `HostOptions` (~53).

## Dossiers (`HostPaths`, prompt 03)

```csharp
public static class HostPaths
{   public const string UserDataVariable = "RACINGGAME_USERDATA", ContentVariable = "RACINGGAME_CONTENT";
    public static string UserDataRoot();                          // variable, sinon %APPDATA%\RacingGame
    public static string UserDataDirectory(HostEngine engine);    // <UserDataRoot>\<godot|unreal|unity> ; créé si absent, puis SeedControls
    public static string? ResolveContentRoot(string? explicitRoot);
    // explicitRoot, sinon variable, sinon <AppContext.BaseDirectory>/content s'il contient vehicles/, sinon null
}
public static class UserDataMigration
{   public static int CopyMissing(string legacyDirectory, string userDataDirectory);
    public static int SeedControls(HostEngine engine); }
```

- Un dossier par moteur : Godot et Unreal tournent en même temps sans écrire le même fichier ; chaque dossier a son verrou. Rien n'est écrit à la racine, sauf `launcher/` (contrat-launcher.md).
- `CopyMissing` copie, s'ils manquent dans la cible : `controls/controls-profiles.json`, `vehicle-settings.json`, `simulation-settings.json`, `weather-settings.json`, `rubber-levels.json`, `replays/*.rgreplay`. N'écrase jamais ; rend le nombre de fichiers copiés ; source absente → 0.
- `SeedControls(engine)` : si `<dossier du moteur>/controls/controls-profiles.json` manque, le copie depuis le premier autre moteur qui l'a, dans l'ordre `Godot`, `Unreal`, `Unity` ; rend 1 ou 0 ; n'écrase jamais. Appelé par `UserDataDirectory` à la création du dossier : profils, liaisons, calibration et retour de force réglés pour Godot servent de départ aux autres moteurs, puis chaque dossier vit sa vie.
- Godot : dossier utilisateur = `HostPaths.UserDataDirectory(HostEngine.Godot)`, porté par `HostContent.UserDataDirectory` (aujourd'hui `LegacySettingsImporter.SettingsDirectory` ~32 = `user://`, lu par `GodotContentStore.cs` ~16 et `ControlsHost.cs` ~60). Au démarrage, dans l'ordre : `CopyMissing(user://, …)` ; `LegacySettingsImporter.Run` (~42-51 : `simulation.cfg`, `weather.cfg`, `rubber-levels.cfg`, chacun sauté si son JSON existe) ; import de `render_quality.cfg` vers `render-settings.json` (prompt 04). Scénario « frontend : réglages » vert.
- Racine de contenu Godot : éditeur → `ProjectSettings.GlobalizePath("res://")` ; exporté → `<dossier de l'exécutable>/content` (plan 45). Les données passent par `DirectoryHostContent(root, userDataDirectory)` ; le visuel (`.tscn`, `.glb`, `assets/`) reste en `res://`.
- `tools/verify.ps1` isole déjà `APPDATA` par essai (`Invoke-GodotTest` ~44) : le dossier d'un essai devient `$env:APPDATA\RacingGame\godot` (argument `userData` ~45 mis à jour).

## Requête (`SessionRequest`, prompt 06)

```csharp
public sealed record SessionRequest
{   public int Version { get; init; } = 1;
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    public string? ReplayPath { get; init; }
    public float? FuelLoadKg { get; init; }           // null : défaut du véhicule
    public float? DriverMassKg { get; init; }         // null : défaut du véhicule
    public float RubberLevel { get; init; }           // 0 à 1
    public IReadOnlyList<string> Opponents { get; init; } = [];   // ids de véhicules, FrameView.MaxOpponents au plus
    public required HostConditions Conditions { get; init; }
    public static SessionRequest Load(string path);   // version supérieure → InvalidDataException
    public static SessionRequest LoadLast(HostContent content);   // <UserData>/session-request.json, sinon défauts du catalogue
    public void Save(string path);                    // AtomicJsonFile, contexte JSON source-generated de Host
    public HostOptions ApplyTo(HostOptions options);  // with { VehicleId, StageId, ReplayPath, FuelLoadKg, DriverMassKg, RubberLevel, Opponents, Conditions }
    public static bool TryFromCommandLine(IReadOnlyList<string> args, out string? path); }
```

- Fichier : `<UserData>/session-request.json`, écrit par le catalogue à chaque `Set` d'une option `session.*` ou `weather.*` (les magasins météo et gomme restent écrits).
- Ligne de commande : `--session <chemin>` dans les arguments utilisateur (Godot : après `--`). Présent : le jeu démarre cette requête. Absent (F5, essai) : `SessionRequest.LoadLast(content)`. Aucun menu dans aucun cas. `--replay` reste prioritaire ; `--opponents` (`RacingGameRoot.ReadOpponentIds` ~302), s'il est donné, remplace `Opponents`.
- Valeurs de référence d'`ApplyTo` : celles que `VehicleSelectionMenu.StartStage` (~308-337) et `RacingGameRoot.Prepare` (~74-96) passent aujourd'hui (`FuelLoadKg`, `DriverMassKg`, `RubberLevel`, `Conditions` : météo, eau initiale, composé).

## Verrou (`UserDataLock`, prompt 06)

```csharp
public sealed class UserDataLock : IDisposable
{   public static UserDataLock? TryAcquire(string userDataDirectory);   // null si déjà tenu ; 5 essais espacés de 20 ms
    public static bool IsHeld(string userDataDirectory);                // fichier absent → faux, sans l'ouvrir
    public static bool IsAnyHeld(); }                                   // un verrou tenu dans un dossier de moteur
```

- `<UserData>/session.lock`, `FileShare.None`, `FileOptions.DeleteOnClose`. Le système le libère à la mort du processus.
- **Le jeu est seul écrivain tant qu'il tourne** : `HostOptions.OwnsUserData` (`bool`, défaut faux ; vrai pour Godot et, au plan 44, l'hôte natif) → `GameHost.Create` prend le verrou et le rend dans `Dispose`. Déjà tenu → `InvalidOperationException` « réglages déjà utilisés par une autre partie : <dossier> ». Faux (headless, essais) : aucun verrou.
- Le launcher ne prend jamais le verrou : son catalogue est en lecture seule tant que `IsHeld` est vrai. Aucun passage de verrou, à aucun moment.

## Réglages d'un moteur côté launcher (`HostUserData`, prompts 04, 06, 10)

```csharp
public sealed class HostUserData : IDisposable
{   public static HostUserData Open(HostContent content, nint window, Func<int, bool>? isKeyDown = null);
    public OptionCatalog Options { get; }      // contrat-options.md
    public HostControls Controls { get; }      // contrat-controles.md
    public bool IsReadOnly { get; }            // UserDataLock.IsHeld du dossier, relu par Update (toutes les 0,5 s)
    public void Update(double deltaSeconds);   // thread de l'interface, à chaque image
    public void Reload(); public void Flush(); public void Dispose(); }
```

- Un seul `ControlsService` interne (sans boucle de simulation) sert le catalogue (`controls.*`, `ffb.*`, `car.*`, `view.*` par `Cockpit`) et `HostControls` : une seule copie des profils en mémoire, un seul écrivain des magasins.
- Passage en lecture seule (un jeu vient de démarrer) : `Flush` d'abord. Retour en écriture : `Reload`.

## Lancement (`EngineLaunch`, `EngineSession`, prompt 06)

```csharp
public sealed record EngineLaunchSettings(HostEngine Engine, string ExecutablePath, string Arguments, string ContentDirectory);
public static class EngineLaunch
{   public static (string FileName, string Arguments) Build(EngineLaunchSettings s, string sessionPath);
    public static string? FindRepositoryRoot(string startDirectory); }   // remonte jusqu'à RacingGame.sln

public enum EngineSessionState : byte { Ready = 0, Running = 1 }          // le plan 43 ajoute Paused
public sealed class EngineSession : IDisposable
{   public EngineSession(HostUserData data, EngineLaunchSettings settings);
    public EngineSessionState State { get; }
    public bool CanLaunch { get; }        // Ready, exécutable présent, verrou libre
    public string? Error { get; }         // dernier échec de lancement
    public bool Launch();                 // Flush, BuildRequest().Save, EngineLaunch.Build, Process.Start (sans shell)
    public void Update(); }               // thread de l'interface : sortie du processus → Ready, data.Reload()
```

- `Arguments` porte `{session}` et `{content}`, remplacés par les valeurs entre guillemets (guillemet interne refusé : `ArgumentException`).
- Toute la séquence de lancement est dans `EngineSession` : le launcher n'appelle que `Launch` et `Update`. Constructeur interne avec un démarreur de processus simulé pour les scénarios (`InternalsVisibleTo` vers `Physics.Headless`, règle existante).
- `State` : `Running` tant que le processus lancé vit **ou** que le verrou du dossier est tenu (jeu lancé hors launcher).
- Défaut de développement Godot (dans le launcher) : `<racine>/Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, `--path "<racine>/src/RacingGame.Client" -- --session {session}`, contenu `<racine>/src/RacingGame.Client`. Unreal : plan 44. Chemins d'avant le rangement (plan 45).

## Scénarios (préfixe « options : »)

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `dossier utilisateur` | 03 | variable respectée ; dossiers Godot et Unreal distincts sous `UserDataRoot` ; `CopyMissing` copie l'absent, n'écrase pas, source absente → 0 |
| `commandes copiées` | 03 | profils présents dans `godot/` : premier `UserDataDirectory(Unreal)` → même `controls-profiles.json` ; second appel → 0 ; fichier modifié côté Unreal non écrasé ; aucun autre fichier copié |
| `contenu hors moteur` | 03 | `DirectoryHostContent` sur le dossier du client liste les mêmes véhicules et spéciales que le contenu actuel |
| `requête de session` | 06 | aller-retour JSON exact ; `ApplyTo` = valeurs de référence ; version 2 refusée ; `LoadLast` sans fichier = défauts du catalogue |
| `verrou` | 06 | `TryAcquire` puis second `TryAcquire` null, `IsHeld` vrai ; après `Dispose`, faux ; verrou Godot tenu, celui du dossier Unreal libre ; `OwnsUserData` : second `GameHost.Create` sur le même dossier refusé |
| `lecture seule` | 06 | verrou tenu par un tiers : `HostUserData.IsReadOnly` vrai après `Update`, `Options.Set` → `ReadOnly`, rien n'est écrit ; verrou rendu : `Reload`, valeur du tiers relue |
| `lancement moteur` | 06 | substitution de `{session}` et `{content}` avec espaces ; guillemet interne refusé ; racine trouvée depuis un sous-dossier ; `-session={session}` → `-session="…"` |
| `partie lancée` | 06 | `EngineSession` avec démarreur simulé : `Launch` écrit `session-request.json` puis démarre ; `Running` ; sortie du processus → `Ready` et `Reload` ; exécutable absent → `CanLaunch` faux |
